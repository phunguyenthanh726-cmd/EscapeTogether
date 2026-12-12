using System.Collections.Concurrent;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using EscapeTogether.InternetServer;
using EscapeTogether.Server.Configuration;
using EscapeTogether.Server.Game;
using EscapeTogether.Server.Logging;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Enums;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Tests;

public sealed class InternetWebSocketTests
{
    private sealed class WsTestClient : IAsyncDisposable
    {
        private readonly ClientWebSocket _ws = new();
        private readonly SemaphoreSlim _writeLock = new(1, 1);
        private readonly ConcurrentDictionary<string, TaskCompletionSource<MessageEnvelope>> _pending = new();
        private readonly ConcurrentQueue<MessageEnvelope> _events = new();
        private readonly SemaphoreSlim _eventSignal = new(0);
        private CancellationTokenSource? _cts;
        private Task? _readLoop;

        public async Task ConnectAsync(int port)
        {
            await _ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws"), CancellationToken.None);
            _cts = new CancellationTokenSource();
            _readLoop = Task.Run(() => ReadLoopAsync(_cts.Token));
        }

        public async Task<MessageEnvelope> SendRawRequestAsync<TRequest>(string type, TRequest payload, int timeoutMs = 5000)
        {
            string reqId = Guid.NewGuid().ToString("N")[..10];
            var tcs = new TaskCompletionSource<MessageEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[reqId] = tcs;

            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(MessageEnvelope.Create(type, payload, reqId), ProtocolJson.Options);
            await _writeLock.WaitAsync();
            try
            {
                await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
            }
            finally
            {
                _writeLock.Release();
            }

            using var cts = new CancellationTokenSource(timeoutMs);
            using CancellationTokenRegistration reg = cts.Token.Register(() =>
                tcs.TrySetException(new TimeoutException($"WS timeout waiting for {type}.")));

            try
            {
                return await tcs.Task;
            }
            finally
            {
                _pending.TryRemove(reqId, out _);
            }
        }

        public async Task<TResponse> SendRequestAsync<TRequest, TResponse>(string type, TRequest payload, int timeoutMs = 5000)
        {
            MessageEnvelope env = await SendRawRequestAsync(type, payload, timeoutMs);
            TResponse? parsed = env.DeserializePayload<TResponse>();
            Assert.NotNull(parsed);
            return parsed!;
        }

        public async Task<MessageEnvelope?> WaitForEventAsync(string eventType, int timeoutMs = 4000)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            var buffered = new List<MessageEnvelope>();

            try
            {
                while (DateTime.UtcNow < deadline)
                {
                    while (_events.TryDequeue(out MessageEnvelope? next))
                    {
                        if (next.Type == eventType) return next;
                        buffered.Add(next);
                    }

                    int remaining = (int)Math.Max(10, (deadline - DateTime.UtcNow).TotalMilliseconds);
                    await _eventSignal.WaitAsync(Math.Min(remaining, 150));
                }

                return null;
            }
            finally
            {
                foreach (MessageEnvelope item in buffered) _events.Enqueue(item);
            }
        }

        public void ForceAbort() => _ws.Abort();

        private async Task ReadLoopAsync(CancellationToken ct)
        {
            byte[] buf = new byte[4096];
            try
            {
                while (!ct.IsCancellationRequested && _ws.State == WebSocketState.Open)
                {
                    using var ms = new MemoryStream();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await _ws.ReceiveAsync(new ArraySegment<byte>(buf), ct);
                        if (result.MessageType == WebSocketMessageType.Close) return;
                        if (result.Count > 0) ms.Write(buf, 0, result.Count);
                    }
                    while (!result.EndOfMessage);

                    MessageEnvelope? env = JsonSerializer.Deserialize<MessageEnvelope>(ms.ToArray(), ProtocolJson.Options);
                    if (env is null) continue;

                    if (!string.IsNullOrEmpty(env.RequestId) &&
                        _pending.TryRemove(env.RequestId, out TaskCompletionSource<MessageEnvelope>? tcs))
                    {
                        tcs.TrySetResult(env);
                    }
                    else
                    {
                        _events.Enqueue(env);
                        _eventSignal.Release();
                    }
                }
            }
            catch
            {
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_cts is not null)
            {
                try { _cts.Cancel(); } catch { }
                _cts.Dispose();
            }

            try
            {
                if (_ws.State == WebSocketState.Open)
                {
                    await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None);
                }
            }
            catch { }

            _ws.Dispose();
            if (_readLoop is not null)
            {
                try { await _readLoop.WaitAsync(TimeSpan.FromSeconds(1)); } catch { }
            }
            _writeLock.Dispose();
            _eventSignal.Dispose();
        }
    }

    private static async Task<(InternetGameHost Host, string TempDir)> StartInternetHostAsync(int graceSeconds = 10)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "EscapeTogetherInternetTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        var options = new ServerOptions
        {
            BindAddress = "127.0.0.1",
            Port = 0,
            DatabasePath = Path.Combine(tempDir, "internet_test.db"),
            GameDurationSeconds = 1800,
            DisconnectGraceSeconds = graceSeconds,
            SeedDemoAccounts = false
        };

        var host = new InternetGameHost(options, new ServerLogger(quiet: true));
        await host.StartAsync();
        return (host, tempDir);
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsOkJsonForCloudPaaSProbes()
    {
        (InternetGameHost host, string tempDir) = await StartInternetHostAsync();
        try
        {
            using var http = new HttpClient();
            HttpResponseMessage resp = await http.GetAsync($"http://127.0.0.1:{host.ListeningPort}/health");
            Assert.True(resp.IsSuccessStatusCode);

            string body = await resp.Content.ReadAsStringAsync();
            Assert.Contains("\"status\":\"ok\"", body);
            Assert.Contains("Internet-WebSocket", body);
        }
        finally
        {
            await host.DisposeAsync();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task InternetWebSocket_FullAuthLobbyChatAndCrossRoomUnlock_WorksCleanly()
    {
        (InternetGameHost host, string tempDir) = await StartInternetHostAsync();
        try
        {
            await using var sci = new WsTestClient();
            await using var op = new WsTestClient();
            await sci.ConnectAsync(host.ListeningPort);
            await op.ConnectAsync(host.ListeningPort);

            // Heartbeat Ping/Pong
            MessageEnvelope pong = await sci.SendRawRequestAsync(MessageTypes.Ping, new { });
            Assert.Equal(MessageTypes.Pong, pong.Type);

            // Register & Login
            Assert.True((await sci.SendRequestAsync<RegisterRequest, RegisterResponse>(MessageTypes.RegisterRequest,
                new RegisterRequest { Username = "ws_sci", Password = "Password123" })).Success);
            LoginResponse sciLogin = await sci.SendRequestAsync<LoginRequest, LoginResponse>(MessageTypes.LoginRequest,
                new LoginRequest { Username = "ws_sci", Password = "Password123" });
            Assert.True(sciLogin.Success);
            Assert.False(string.IsNullOrWhiteSpace(sciLogin.SessionToken));

            Assert.True((await op.SendRequestAsync<RegisterRequest, RegisterResponse>(MessageTypes.RegisterRequest,
                new RegisterRequest { Username = "ws_op", Password = "Password123" })).Success);
            LoginResponse opLogin = await op.SendRequestAsync<LoginRequest, LoginResponse>(MessageTypes.LoginRequest,
                new LoginRequest { Username = "ws_op", Password = "Password123" });
            Assert.True(opLogin.Success);

            // Lobby & Start
            string code = (await sci.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(MessageTypes.CreateRoomRequest, new CreateRoomRequest())).Room!.RoomCode;
            Assert.True((await op.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(MessageTypes.JoinRoomRequest, new JoinRoomRequest { RoomCode = code })).Success);
            await sci.SendRequestAsync<SetReadyRequest, SetReadyResponse>(MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
            await op.SendRequestAsync<SetReadyRequest, SetReadyResponse>(MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
            Assert.True((await sci.SendRequestAsync<StartGameRequest, StartGameResponse>(MessageTypes.StartGameRequest, new StartGameRequest())).Success);

            Assert.NotNull(await sci.WaitForEventAsync(MessageTypes.GameStarted, 3000));
            Assert.NotNull(await op.WaitForEventAsync(MessageTypes.GameStarted, 3000));

            // Solve Puzzle 1 over WebSocket & verify cross-room unlock on Operator
            SubmitPuzzleResponse p1 = await sci.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest,
                new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle1SymbolDecoder, Answer = "4179" });
            Assert.True(p1.Success && p1.IsCorrect && p1.PuzzleCompleted);

            InteractObjectResponse opFormula = await op.SendRequestAsync<InteractObjectRequest, InteractObjectResponse>(
                MessageTypes.InteractObjectRequest,
                new InteractObjectRequest { ObjectId = LabContentCatalog.ObjOpFormulaManual });
            Assert.True(opFormula.Success);
            Assert.False(opFormula.IsLocked);
        }
        finally
        {
            await host.DisposeAsync();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task InternetWebSocket_ReconnectWithinGracePeriod_ResumesActiveMatchSeamlessly()
    {
        (InternetGameHost host, string tempDir) = await StartInternetHostAsync(graceSeconds: 15);
        try
        {
            await using var sci = new WsTestClient();
            var op1 = new WsTestClient();
            await sci.ConnectAsync(host.ListeningPort);
            await op1.ConnectAsync(host.ListeningPort);

            await sci.SendRequestAsync<RegisterRequest, RegisterResponse>(MessageTypes.RegisterRequest, new RegisterRequest { Username = "rec_sci", Password = "Password123" });
            await sci.SendRequestAsync<LoginRequest, LoginResponse>(MessageTypes.LoginRequest, new LoginRequest { Username = "rec_sci", Password = "Password123" });

            await op1.SendRequestAsync<RegisterRequest, RegisterResponse>(MessageTypes.RegisterRequest, new RegisterRequest { Username = "rec_op", Password = "Password123" });
            LoginResponse opLogin = await op1.SendRequestAsync<LoginRequest, LoginResponse>(MessageTypes.LoginRequest, new LoginRequest { Username = "rec_op", Password = "Password123" });
            string opSessionToken = opLogin.SessionToken!;

            string code = (await sci.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(MessageTypes.CreateRoomRequest, new CreateRoomRequest())).Room!.RoomCode;
            await op1.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(MessageTypes.JoinRoomRequest, new JoinRoomRequest { RoomCode = code });
            await sci.SendRequestAsync<SetReadyRequest, SetReadyResponse>(MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
            await op1.SendRequestAsync<SetReadyRequest, SetReadyResponse>(MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
            await sci.SendRequestAsync<StartGameRequest, StartGameResponse>(MessageTypes.StartGameRequest, new StartGameRequest());
            await sci.WaitForEventAsync(MessageTypes.GameStarted, 3000);
            await op1.WaitForEventAsync(MessageTypes.GameStarted, 3000);

            // Operator's Internet drops abruptly mid-match!
            op1.ForceAbort();
            await op1.DisposeAsync();

            // Scientist receives temporary disconnect notice (NOT aborted yet!)
            MessageEnvelope? discEv = await sci.WaitForEventAsync(MessageTypes.PlayerDisconnected, 3000);
            Assert.NotNull(discEv);
            PlayerDisconnectedEvent discPayload = discEv!.DeserializePayload<PlayerDisconnectedEvent>()!;
            Assert.False(discPayload.MatchAborted);
            Assert.Equal(15, discPayload.ReconnectGraceSeconds);

            // Operator reconnects on a brand-new WebSocket using SessionToken!
            await using var op2 = new WsTestClient();
            await op2.ConnectAsync(host.ListeningPort);
            ResumeSessionResponse resumed = await op2.SendRequestAsync<ResumeSessionRequest, ResumeSessionResponse>(
                MessageTypes.ResumeSessionRequest,
                new ResumeSessionRequest { SessionToken = opSessionToken });

            Assert.True(resumed.Success);
            Assert.Equal("rec_op", resumed.Username);
            Assert.NotNull(resumed.GameState);
            Assert.Equal(PlayerRole.Operator, resumed.GameState!.YourRole);

            // Operator immediately continues playing (collects fuse)!
            CollectItemResponse fuse = await op2.SendRequestAsync<CollectItemRequest, CollectItemResponse>(
                MessageTypes.CollectItemRequest,
                new CollectItemRequest { ObjectId = LabContentCatalog.ObjOpFuseDrawer });
            Assert.True(fuse.Success);
        }
        finally
        {
            await host.DisposeAsync();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task InternetWebSocket_GracePeriodExpires_AbortsMatchSafelyAndPersistsOnce()
    {
        (InternetGameHost host, string tempDir) = await StartInternetHostAsync(graceSeconds: 2);
        try
        {
            await using var sci = new WsTestClient();
            var op = new WsTestClient();
            await sci.ConnectAsync(host.ListeningPort);
            await op.ConnectAsync(host.ListeningPort);

            await sci.SendRequestAsync<RegisterRequest, RegisterResponse>(MessageTypes.RegisterRequest, new RegisterRequest { Username = "exp_sci", Password = "Password123" });
            await sci.SendRequestAsync<LoginRequest, LoginResponse>(MessageTypes.LoginRequest, new LoginRequest { Username = "exp_sci", Password = "Password123" });
            await op.SendRequestAsync<RegisterRequest, RegisterResponse>(MessageTypes.RegisterRequest, new RegisterRequest { Username = "exp_op", Password = "Password123" });
            await op.SendRequestAsync<LoginRequest, LoginResponse>(MessageTypes.LoginRequest, new LoginRequest { Username = "exp_op", Password = "Password123" });

            string code = (await sci.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(MessageTypes.CreateRoomRequest, new CreateRoomRequest())).Room!.RoomCode;
            await op.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(MessageTypes.JoinRoomRequest, new JoinRoomRequest { RoomCode = code });
            await sci.SendRequestAsync<SetReadyRequest, SetReadyResponse>(MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
            await op.SendRequestAsync<SetReadyRequest, SetReadyResponse>(MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
            await sci.SendRequestAsync<StartGameRequest, StartGameResponse>(MessageTypes.StartGameRequest, new StartGameRequest());
            await sci.WaitForEventAsync(MessageTypes.GameStarted, 3000);
            await op.WaitForEventAsync(MessageTypes.GameStarted, 3000);

            // Drop Operator and do NOT reconnect
            op.ForceAbort();
            await op.DisposeAsync();

            // Wait for grace period (2s) to expire -> Scientist receives GameEnded(Aborted)
            MessageEnvelope? ended = await sci.WaitForEventAsync(MessageTypes.GameEnded, 5000);
            Assert.NotNull(ended);
            Assert.Equal(MatchResult.Aborted, ended!.DeserializePayload<GameEndedEvent>()!.Result);

            GetMatchHistoryResponse hist = await sci.SendRequestAsync<GetMatchHistoryRequest, GetMatchHistoryResponse>(
                MessageTypes.GetMatchHistoryRequest, new GetMatchHistoryRequest());
            Assert.Single(hist.Matches);
            Assert.Equal(MatchResult.Aborted, hist.Matches[0].Result);
        }
        finally
        {
            await host.DisposeAsync();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task InternetWebSocket_OversizedFrameOver64KB_DoesNotCrashHealthyClients()
    {
        (InternetGameHost host, string tempDir) = await StartInternetHostAsync();
        try
        {
            await using var healthy = new WsTestClient();
            await healthy.ConnectAsync(host.ListeningPort);

            using (var badWs = new ClientWebSocket())
            {
                await badWs.ConnectAsync(new Uri($"ws://127.0.0.1:{host.ListeningPort}/ws"), CancellationToken.None);
                byte[] oversized = Encoding.UTF8.GetBytes(new string('X', ProtocolConstants.MaxMessageSize + 512));
                await badWs.SendAsync(new ArraySegment<byte>(oversized), WebSocketMessageType.Text, true, CancellationToken.None);
                await Task.Delay(200);
            }

            MessageEnvelope pong = await healthy.SendRawRequestAsync(MessageTypes.Ping, new { });
            Assert.Equal(MessageTypes.Pong, pong.Type);
        }
        finally
        {
            await host.DisposeAsync();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }
}

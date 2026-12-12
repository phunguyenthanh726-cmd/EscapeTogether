using EscapeTogether.Server.Configuration;
using EscapeTogether.Server.Game;
using EscapeTogether.Server.Logging;
using EscapeTogether.Server.Networking;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Protocol;
using EscapeTogether.Tests.TestHelpers;

namespace EscapeTogether.Tests;

public sealed class SecurityAndEdgeCaseTests
{
    [Fact]
    public async Task InputValidation_RejectsInvalidUsernamePasswordAndOversizedChat()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();
        await using TcpTestClient c = await host.ConnectClientAsync();

        RegisterResponse shortUser = await c.SendRequestAsync<RegisterRequest, RegisterResponse>(
            MessageTypes.RegisterRequest, new RegisterRequest { Username = "ab", Password = "Password123" });
        Assert.False(shortUser.Success);

        RegisterResponse badChars = await c.SendRequestAsync<RegisterRequest, RegisterResponse>(
            MessageTypes.RegisterRequest, new RegisterRequest { Username = "bad user!", Password = "Password123" });
        Assert.False(badChars.Success);

        RegisterResponse shortPass = await c.SendRequestAsync<RegisterRequest, RegisterResponse>(
            MessageTypes.RegisterRequest, new RegisterRequest { Username = "valid_user", Password = "123" });
        Assert.False(shortPass.Success);

        // Register valid user, create room, test oversized chat
        Assert.True((await c.SendRequestAsync<RegisterRequest, RegisterResponse>(
            MessageTypes.RegisterRequest, new RegisterRequest { Username = "valid_user", Password = "Password123" })).Success);
        Assert.True((await c.SendRequestAsync<LoginRequest, LoginResponse>(
            MessageTypes.LoginRequest, new LoginRequest { Username = "valid_user", Password = "Password123" })).Success);
        Assert.True((await c.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(
            MessageTypes.CreateRoomRequest, new CreateRoomRequest())).Success);

        string tooLong = new('A', ProtocolConstants.MaxChatMessageLength + 5);
        SendChatResponse chatRes = await c.SendRequestAsync<SendChatRequest, SendChatResponse>(
            MessageTypes.SendChatRequest, new SendChatRequest { Text = tooLong });
        Assert.False(chatRes.Success);
    }

    [Fact]
    public async Task WrongRoleSubmission_AndProgressive3LevelHints_AreEnforcedByServer()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();
        await using TcpTestClient sci = await host.ConnectClientAsync();
        await using TcpTestClient op = await host.ConnectClientAsync();

        await sci.SendRequestAsync<RegisterRequest, RegisterResponse>(MessageTypes.RegisterRequest, new RegisterRequest { Username = "role_sci", Password = "Password123" });
        await sci.SendRequestAsync<LoginRequest, LoginResponse>(MessageTypes.LoginRequest, new LoginRequest { Username = "role_sci", Password = "Password123" });
        await op.SendRequestAsync<RegisterRequest, RegisterResponse>(MessageTypes.RegisterRequest, new RegisterRequest { Username = "role_op", Password = "Password123" });
        await op.SendRequestAsync<LoginRequest, LoginResponse>(MessageTypes.LoginRequest, new LoginRequest { Username = "role_op", Password = "Password123" });

        string code = (await sci.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(MessageTypes.CreateRoomRequest, new CreateRoomRequest())).Room!.RoomCode;
        await op.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(MessageTypes.JoinRoomRequest, new JoinRoomRequest { RoomCode = code });
        await sci.SendRequestAsync<SetReadyRequest, SetReadyResponse>(MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
        await op.SendRequestAsync<SetReadyRequest, SetReadyResponse>(MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
        await sci.SendRequestAsync<StartGameRequest, StartGameResponse>(MessageTypes.StartGameRequest, new StartGameRequest());
        await sci.WaitForEventAsync(MessageTypes.GameStarted, 2000);
        await op.WaitForEventAsync(MessageTypes.GameStarted, 2000);

        // Operator attempts to solve Scientist's Puzzle 1 even with the exact answer -> MUST be rejected!
        SubmitPuzzleResponse opTriesP1 = await op.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
            MessageTypes.SubmitPuzzleRequest,
            new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle1SymbolDecoder, Answer = "4179" });
        Assert.False(opTriesP1.Success);

        // Request progressive hints 1 -> 2 -> 3 -> repeated 3
        RequestHintResponse h1 = await sci.SendRequestAsync<RequestHintRequest, RequestHintResponse>(
            MessageTypes.RequestHintRequest, new RequestHintRequest { PuzzleId = LabContentCatalog.Puzzle1SymbolDecoder });
        RequestHintResponse h2 = await sci.SendRequestAsync<RequestHintRequest, RequestHintResponse>(
            MessageTypes.RequestHintRequest, new RequestHintRequest { PuzzleId = LabContentCatalog.Puzzle1SymbolDecoder });
        RequestHintResponse h3 = await sci.SendRequestAsync<RequestHintRequest, RequestHintResponse>(
            MessageTypes.RequestHintRequest, new RequestHintRequest { PuzzleId = LabContentCatalog.Puzzle1SymbolDecoder });
        RequestHintResponse h4 = await sci.SendRequestAsync<RequestHintRequest, RequestHintResponse>(
            MessageTypes.RequestHintRequest, new RequestHintRequest { PuzzleId = LabContentCatalog.Puzzle1SymbolDecoder });

        Assert.Equal(1, h1.HintLevel);
        Assert.Equal(2, h2.HintLevel);
        Assert.Equal(3, h3.HintLevel);
        Assert.Equal(3, h4.HintLevel);
        Assert.Equal(3, h4.TotalHintsUsed); // Does not double-count once max level reached

        // Verify puzzle is STILL unsolved after hints
        GetGameStateResponse state = await sci.SendRequestAsync<GetGameStateRequest, GetGameStateResponse>(
            MessageTypes.GetGameStateRequest, new GetGameStateRequest());
        Assert.Equal(0, state.GameState!.SolvedPuzzleCount);
        Assert.Equal(3, state.GameState.HintCount);
    }

    [Fact]
    public async Task RateLimiter_RejectsExcessiveBurstWithoutCrashingServer()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "EscapeTogetherTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        var options = new ServerOptions
        {
            BindAddress = "127.0.0.1",
            Port = 0,
            DatabasePath = Path.Combine(tempDir, "rl.db"),
            RateLimitMaxMessages = 5,
            RateLimitWindowSeconds = 10,
            SeedDemoAccounts = false
        };

        await using var server = new TcpGameServer(options, new ServerLogger(quiet: true));
        await server.StartAsync();

        try
        {
            await using var client = new TcpTestClient();
            await client.ConnectAsync(server.ListeningPort);

            bool sawRateLimit = false;
            for (int i = 0; i < 8; i++)
            {
                MessageEnvelope res = await client.SendRawRequestAsync(MessageTypes.Ping, new { });
                if (res.Type == MessageTypes.Error &&
                    res.DeserializePayload<ErrorPayload>()?.Code == "RATE_LIMITED")
                {
                    sawRateLimit = true;
                }
            }

            Assert.True(sawRateLimit);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}

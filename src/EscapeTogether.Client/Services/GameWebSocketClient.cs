using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Client.Services;

/// <summary>
/// Persistent asynchronous WebSocket (wss:// / ws://) client for the Internet Edition.
/// Designed for Render, Railway, Fly.io HTTPS reverse proxies with 20s KeepAlive,
/// 64 KB frame protection, SemaphoreSlim write locking, and correlated RequestId support.
/// </summary>
public sealed class GameWebSocketClient : IGameTransportClient
{
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<MessageEnvelope>> _pendingRequests = new();

    private ClientWebSocket? _webSocket;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveLoopTask;
    private int _disconnectNotified;

    public bool IsConnected => _webSocket?.State == WebSocketState.Open;
    public string ConnectedEndpoint { get; private set; } = string.Empty;

    public event Action<MessageEnvelope>? ServerEventReceived;
    public event Action<string>? Disconnected;

    public async Task ConnectAsync(string rawUrl, int timeoutMs = 12000, CancellationToken cancellationToken = default)
    {
        await DisconnectAsync(notifyListeners: false).ConfigureAwait(false);

        Uri uri = NormalizeWebSocketUri(rawUrl);

        var ws = new ClientWebSocket();
        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeoutMs);

        try
        {
            await ws.ConnectAsync(uri, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ws.Dispose();
            throw new TimeoutException($"Kết nối tới máy chủ Internet ({uri}) quá thời gian chờ ({timeoutMs / 1000}s). Nếu máy chủ miễn phí đang ngủ (Render Free Tier), hãy đợi vài giây rồi thử lại.");
        }
        catch
        {
            ws.Dispose();
            throw;
        }

        _webSocket = ws;
        ConnectedEndpoint = uri.ToString();
        Interlocked.Exchange(ref _disconnectNotified, 0);

        _receiveCts = new CancellationTokenSource();
        _receiveLoopTask = Task.Run(() => ReceiveLoopAsync(ws, _receiveCts.Token));
    }

    public async Task<TResponse> SendRequestAsync<TRequest, TResponse>(
        string requestType,
        TRequest payload,
        int timeoutMs = 10000,
        CancellationToken cancellationToken = default)
    {
        if (!IsConnected || _webSocket is null)
        {
            throw new InvalidOperationException("Chưa kết nối tới máy chủ WebSocket.");
        }

        string requestId = Guid.NewGuid().ToString("N")[..12];
        var tcs = new TaskCompletionSource<MessageEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingRequests[requestId] = tcs;

        try
        {
            MessageEnvelope envelope = MessageEnvelope.Create(requestType, payload, requestId);
            await SendEnvelopeInternalAsync(envelope, cancellationToken).ConfigureAwait(false);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);

            using CancellationTokenRegistration reg = timeoutCts.Token.Register(() =>
                tcs.TrySetException(new TimeoutException("Máy chủ Internet không phản hồi kịp thời.")));

            MessageEnvelope responseEnvelope = await tcs.Task.ConfigureAwait(false);

            if (responseEnvelope.Type == MessageTypes.Error)
            {
                ErrorPayload? err = responseEnvelope.DeserializePayload<ErrorPayload>();
                throw new InvalidOperationException(err?.Message ?? "Máy chủ trả về lỗi không xác định.");
            }

            TResponse? parsed = responseEnvelope.DeserializePayload<TResponse>();
            if (parsed is null)
            {
                throw new MessageProtocolException($"Phản hồi '{responseEnvelope.Type}' thiếu dữ liệu payload.");
            }

            return parsed;
        }
        finally
        {
            _pendingRequests.TryRemove(requestId, out _);
        }
    }

    public async Task<int> PingAsync(int timeoutMs = 5000, CancellationToken cancellationToken = default)
    {
        if (!IsConnected || _webSocket is null)
        {
            throw new InvalidOperationException("Chưa kết nối tới máy chủ WebSocket.");
        }

        string requestId = Guid.NewGuid().ToString("N")[..12];
        var tcs = new TaskCompletionSource<MessageEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingRequests[requestId] = tcs;

        try
        {
            Stopwatch sw = Stopwatch.StartNew();
            await SendEnvelopeInternalAsync(MessageEnvelope.CreateEmpty(MessageTypes.Ping, requestId), cancellationToken)
                .ConfigureAwait(false);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);
            using CancellationTokenRegistration reg = timeoutCts.Token.Register(() =>
                tcs.TrySetException(new TimeoutException("Ping timeout.")));

            await tcs.Task.ConfigureAwait(false);
            sw.Stop();
            return (int)sw.ElapsedMilliseconds;
        }
        finally
        {
            _pendingRequests.TryRemove(requestId, out _);
        }
    }

    private async Task SendEnvelopeInternalAsync(MessageEnvelope envelope, CancellationToken ct)
    {
        byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(envelope, ProtocolJson.Options);
        if (jsonBytes.Length > ProtocolConstants.MaxMessageSize)
        {
            throw new MessageProtocolException("Thông điệp vượt quá giới hạn 64 KB.");
        }

        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_webSocket is null || _webSocket.State != WebSocketState.Open)
            {
                throw new InvalidOperationException("Kết nối WebSocket đã đóng.");
            }

            await _webSocket.SendAsync(
                new ArraySegment<byte>(jsonBytes),
                WebSocketMessageType.Text,
                endOfMessage: true,
                ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        string reason = "Mất kết nối tới máy chủ Internet.";
        byte[] chunk = new byte[4096];

        try
        {
            while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;

                do
                {
                    result = await ws.ReceiveAsync(new ArraySegment<byte>(chunk), ct).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        reason = "Máy chủ Internet đã đóng kết nối.";
                        goto DisconnectedExit;
                    }

                    if (ms.Length + result.Count > ProtocolConstants.MaxMessageSize)
                    {
                        reason = "Gói tin từ máy chủ vượt quá giới hạn 64 KB.";
                        goto DisconnectedExit;
                    }

                    if (result.Count > 0)
                    {
                        ms.Write(chunk, 0, result.Count);
                    }
                }
                while (!result.EndOfMessage);

                if (ms.Length == 0) continue;

                MessageEnvelope? envelope = JsonSerializer.Deserialize<MessageEnvelope>(ms.ToArray(), ProtocolJson.Options);
                if (envelope is null || string.IsNullOrWhiteSpace(envelope.Type))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(envelope.RequestId) &&
                    _pendingRequests.TryRemove(envelope.RequestId, out TaskCompletionSource<MessageEnvelope>? pending))
                {
                    pending.TrySetResult(envelope);
                }
                else
                {
                    ServerEventReceived?.Invoke(envelope);
                }
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (WebSocketException)
        {
            reason = "Kết nối mạng Internet bị gián đoạn.";
        }
        catch (Exception ex)
        {
            reason = $"Lỗi kết nối WebSocket: {ex.Message}";
        }

    DisconnectedExit:
        FailAllPending(new IOException(reason));
        await CleanupSocketAsync().ConfigureAwait(false);
        NotifyDisconnectedOnce(reason);
    }

    public async Task DisconnectAsync(bool notifyListeners = false)
    {
        CancellationTokenSource? cts = _receiveCts;
        _receiveCts = null;
        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
            cts.Dispose();
        }

        FailAllPending(new IOException("Đã ngắt kết nối khỏi máy chủ Internet."));
        await CleanupSocketAsync().ConfigureAwait(false);

        if (_receiveLoopTask is not null)
        {
            try { await _receiveLoopTask.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false); } catch { }
            _receiveLoopTask = null;
        }

        if (notifyListeners)
        {
            NotifyDisconnectedOnce("Đã ngắt kết nối khỏi máy chủ Internet.");
        }
    }

    private async Task CleanupSocketAsync()
    {
        ClientWebSocket? ws = _webSocket;
        _webSocket = null;
        ConnectedEndpoint = string.Empty;

        if (ws is not null)
        {
            try
            {
                if (ws.State is WebSocketState.Open or WebSocketState.CloseReceived)
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
                    await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Client disconnect", cts.Token).ConfigureAwait(false);
                }
            }
            catch { }
            try { ws.Dispose(); } catch { }
        }
    }

    private void FailAllPending(Exception ex)
    {
        foreach (KeyValuePair<string, TaskCompletionSource<MessageEnvelope>> kv in _pendingRequests)
        {
            if (_pendingRequests.TryRemove(kv.Key, out TaskCompletionSource<MessageEnvelope>? tcs))
            {
                tcs.TrySetException(ex);
            }
        }
    }

    private void NotifyDisconnectedOnce(string reason)
    {
        if (Interlocked.Exchange(ref _disconnectNotified, 1) == 0)
        {
            Disconnected?.Invoke(reason);
        }
    }

    /// <summary>
    /// Accepts friendly URLs such as "https://my-app.onrender.com", "wss://my-app.onrender.com/ws",
    /// or "ws://127.0.0.1:8080/ws" and normalizes them to a valid ws:// or wss:// /ws endpoint.
    /// </summary>
    public static Uri NormalizeWebSocketUri(string rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            throw new ArgumentException("Địa chỉ máy chủ Internet không được để trống.");
        }

        string trimmed = rawUrl.Trim();
        if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "wss://" + trimmed["https://".Length..];
        }
        else if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "ws://" + trimmed["http://".Length..];
        }
        else if (!trimmed.StartsWith("wss://", StringComparison.OrdinalIgnoreCase) &&
                 !trimmed.StartsWith("ws://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "wss://" + trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != "ws" && uri.Scheme != "wss"))
        {
            throw new ArgumentException("URL WebSocket không hợp lệ. Ví dụ: wss://ten-app.onrender.com/ws");
        }

        if (string.IsNullOrEmpty(uri.AbsolutePath) || uri.AbsolutePath == "/")
        {
            var builder = new UriBuilder(uri) { Path = "/ws" };
            uri = builder.Uri;
        }

        return uri;
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync(notifyListeners: false).ConfigureAwait(false);
        _writeLock.Dispose();
    }
}

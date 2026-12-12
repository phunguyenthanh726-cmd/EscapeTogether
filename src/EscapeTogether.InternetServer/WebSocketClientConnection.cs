using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using EscapeTogether.Server.Networking;
using EscapeTogether.Server.Security;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.InternetServer;

/// <summary>
/// WebSocket transport adapter implementing <see cref="IClientConnection"/> so the Internet Edition
/// shares 100% of the authoritative MessageRouter, RoomManager, GameSessionEngine, and SQLite layer.
/// Serializes outgoing writes with SemaphoreSlim and enforces ProtocolConstants.MaxMessageSize (64 KB).
/// </summary>
public sealed class WebSocketClientConnection : IClientConnection
{
    private readonly WebSocket _webSocket;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private int _disposed;

    public WebSocketClientConnection(WebSocket webSocket, string remoteEndPoint, RateLimiter rateLimiter)
    {
        _webSocket = webSocket;
        RemoteEndPoint = remoteEndPoint;
        RateLimiter = rateLimiter;
        ConnectionId = Guid.NewGuid().ToString("N")[..12];
    }

    public string ConnectionId { get; }
    public string RemoteEndPoint { get; }
    public RateLimiter RateLimiter { get; }

    public int? UserId { get; private set; }
    public string? Username { get; private set; }
    public string? SessionToken { get; private set; }
    public string? CurrentRoomCode { get; set; }
    public bool IsAuthenticated => UserId.HasValue && !string.IsNullOrEmpty(Username);
    public bool IsDisposed => Volatile.Read(ref _disposed) == 1 || _webSocket.State != WebSocketState.Open;

    public void SetAuthenticated(int userId, string username, string sessionToken)
    {
        UserId = userId;
        Username = username;
        SessionToken = sessionToken;
    }

    public void ClearAuthentication()
    {
        UserId = null;
        Username = null;
        SessionToken = null;
        CurrentRoomCode = null;
    }

    public async Task<bool> SendAsync(MessageEnvelope envelope, CancellationToken cancellationToken = default)
    {
        if (IsDisposed)
        {
            return false;
        }

        byte[] utf8Json = JsonSerializer.SerializeToUtf8Bytes(envelope, ProtocolJson.Options);
        if (utf8Json.Length > ProtocolConstants.MaxMessageSize)
        {
            return false;
        }

        bool acquired = false;
        try
        {
            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            acquired = true;
            if (IsDisposed)
            {
                return false;
            }

            await _webSocket.SendAsync(
                new ArraySegment<byte>(utf8Json),
                WebSocketMessageType.Text,
                endOfMessage: true,
                cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            if (acquired)
            {
                try { _writeLock.Release(); } catch (ObjectDisposedException) { }
            }
        }
    }

    /// <summary>
    /// Reads one complete WebSocket JSON message (handling multi-fragment WebSocket messages)
    /// while strictly bounding memory to ProtocolConstants.MaxMessageSize (64 KB).
    /// Returns null on clean WebSocket Close frame.
    /// </summary>
    public async Task<MessageEnvelope?> ReadEnvelopeAsync(CancellationToken cancellationToken)
    {
        byte[] chunk = new byte[4096];
        using var buffer = new MemoryStream();

        while (true)
        {
            WebSocketReceiveResult result = await _webSocket
                .ReceiveAsync(new ArraySegment<byte>(chunk), cancellationToken)
                .ConfigureAwait(false);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            if (buffer.Length + result.Count > ProtocolConstants.MaxMessageSize)
            {
                throw new MessageProtocolException(
                    $"WebSocket message exceeded maximum size of {ProtocolConstants.MaxMessageSize} bytes.");
            }

            if (result.Count > 0)
            {
                buffer.Write(chunk, 0, result.Count);
            }

            if (result.EndOfMessage)
            {
                break;
            }
        }

        if (buffer.Length == 0)
        {
            throw new MessageProtocolException("Received empty WebSocket frame.");
        }

        try
        {
            byte[] payload = buffer.ToArray();
            MessageEnvelope? envelope = JsonSerializer.Deserialize<MessageEnvelope>(payload, ProtocolJson.Options);
            if (envelope is null || string.IsNullOrWhiteSpace(envelope.Type))
            {
                throw new MessageProtocolException("Message envelope is missing required field 'type'.");
            }

            return envelope;
        }
        catch (JsonException ex)
        {
            string preview = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)Math.Min(buffer.Length, 120));
            throw new MessageProtocolException($"Malformed JSON payload over WebSocket: {preview}", ex);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        try
        {
            if (_webSocket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                await _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", cts.Token).ConfigureAwait(false);
            }
        }
        catch
        {
            // Ignore close errors on already-dropped sockets.
        }

        try { _webSocket.Dispose(); } catch { }
        try { _writeLock.Dispose(); } catch { }
    }
}

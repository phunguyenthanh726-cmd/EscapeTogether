using System.Net.Sockets;
using EscapeTogether.Server.Security;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Server.Networking;

/// <summary>
/// Represents one persistent client TCP connection and its server-authoritative session state.
/// Uses a dedicated SemaphoreSlim to serialize all outgoing writes on the NetworkStream so
/// concurrent broadcasts or timer updates never corrupt length-prefixed frames.
/// </summary>
public sealed class ClientConnection : IClientConnection
{
    private readonly TcpClient _tcpClient;
    private readonly NetworkStream _stream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private int _disposed;

    public ClientConnection(TcpClient tcpClient, RateLimiter rateLimiter)
    {
        _tcpClient = tcpClient;
        _tcpClient.NoDelay = true;
        _stream = tcpClient.GetStream();
        RateLimiter = rateLimiter;
        ConnectionId = Guid.NewGuid().ToString("N")[..12];
        RemoteEndPoint = tcpClient.Client.RemoteEndPoint?.ToString() ?? "unknown";
    }

    public string ConnectionId { get; }
    public string RemoteEndPoint { get; }
    public NetworkStream Stream => _stream;
    public RateLimiter RateLimiter { get; }

    // Server-authoritative session identity (never trusted from client payloads)
    public int? UserId { get; private set; }
    public string? Username { get; private set; }
    public string? SessionToken { get; private set; }
    public string? CurrentRoomCode { get; set; }
    public bool IsAuthenticated => UserId.HasValue && !string.IsNullOrEmpty(Username);
    public bool IsDisposed => Volatile.Read(ref _disposed) == 1;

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

        bool acquired = false;
        try
        {
            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            acquired = true;
            if (IsDisposed)
            {
                return false;
            }

            await MessageFramer.WriteEnvelopeAsync(_stream, envelope, cancellationToken).ConfigureAwait(false);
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

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return ValueTask.CompletedTask;
        }

        try { _stream.Close(); } catch { }
        try { _tcpClient.Close(); } catch { }
        try { _writeLock.Dispose(); } catch { }
        return ValueTask.CompletedTask;
    }
}

using EscapeTogether.Server.Security;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Server.Networking;

/// <summary>
/// Transport-agnostic representation of a connected client session on the server.
/// Implemented by <see cref="ClientConnection"/> (Raw TCP for LAN edition) and
/// WebSocketClientConnection (ASP.NET Core WSS/WS for Internet edition).
/// </summary>
public interface IClientConnection : IAsyncDisposable
{
    string ConnectionId { get; }
    string RemoteEndPoint { get; }
    RateLimiter RateLimiter { get; }

    int? UserId { get; }
    string? Username { get; }
    string? SessionToken { get; }
    string? CurrentRoomCode { get; set; }
    bool IsAuthenticated { get; }
    bool IsDisposed { get; }

    void SetAuthenticated(int userId, string username, string sessionToken);
    void ClearAuthentication();
    Task<bool> SendAsync(MessageEnvelope envelope, CancellationToken cancellationToken = default);
}

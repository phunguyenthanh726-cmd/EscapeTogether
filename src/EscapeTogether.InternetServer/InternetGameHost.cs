using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using EscapeTogether.Server.Configuration;
using EscapeTogether.Server.Data;
using EscapeTogether.Server.Logging;
using EscapeTogether.Server.Networking;
using EscapeTogether.Server.Rooms;
using EscapeTogether.Server.Security;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Protocol;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace EscapeTogether.InternetServer;

/// <summary>
/// Reusable ASP.NET Core WebSocket/HTTPS server host for the Internet Edition
/// (ready for Render, Railway, Fly.io, Docker, or local HTTPS/WSS testing).
/// </summary>
public sealed class InternetGameHost : IAsyncDisposable
{
    private readonly ServerOptions _options;
    private readonly ServerLogger _logger;
    private readonly AppDbContextFactory _dbFactory;
    private readonly RoomManager _roomManager;
    private readonly RoomTimerCoordinator _timerCoordinator;
    private readonly MessageRouter _router;
    private readonly ConcurrentDictionary<string, WebSocketClientConnection> _connections = new();

    private WebApplication? _app;
    private CancellationTokenSource? _shutdownCts;

    public InternetGameHost(ServerOptions options, ServerLogger? logger = null)
    {
        _options = options;
        _logger = logger ?? new ServerLogger();
        _dbFactory = new AppDbContextFactory(options.DatabasePath);
        _roomManager = new RoomManager();
        _timerCoordinator = new RoomTimerCoordinator(_options, _logger);

        var userRepo = new UserRepository(_dbFactory);
        var matchRepo = new MatchRepository(_dbFactory);
        _router = new MessageRouter(userRepo, matchRepo, _roomManager, _options, _logger,
            room => _timerCoordinator.StartRoomTimerAsync(room, _shutdownCts?.Token ?? CancellationToken.None));
        _timerCoordinator.SetTimeoutHandler(_router.HandleRoomTimeoutAsync);
    }

    public int ListeningPort { get; private set; }
    public int ActiveConnectionCount => _connections.Count;
    public int ActiveRoomCount => _roomManager.ActiveRoomCount;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await _dbFactory.InitializeAsync(_options.SeedDemoAccounts, cancellationToken).ConfigureAwait(false);
        _shutdownCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();

        IPAddress bindIp = IPAddress.TryParse(_options.BindAddress, out IPAddress? parsed)
            ? parsed
            : IPAddress.Any;

        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.Listen(bindIp, _options.Port);
        });

        _app = builder.Build();
        _app.UseWebSockets(new WebSocketOptions
        {
            // Keep-alive frames prevent Render / Railway / Fly.io reverse proxies from dropping idle sockets.
            KeepAliveInterval = TimeSpan.FromSeconds(20)
        });

        _app.MapGet("/", () => Results.Content(
            $"""
            <!DOCTYPE html>
            <html lang="vi">
            <head><meta charset="utf-8"><title>Escape Together – Internet Server</title></head>
            <body style="background:#0D1117;color:#F1F5F9;font-family:Segoe UI,sans-serif;padding:40px;">
              <h1 style="color:#00D084;">Escape Together – The Forgotten Lab (Internet Edition)</h1>
              <p>Authoritative WebSocket/HTTPS Server đang hoạt động ổn định.</p>
              <ul>
                <li>WebSocket Endpoint: <code>/ws</code> (dùng <code>wss://&lt;your-domain&gt;/ws</code> trong Client)</li>
                <li>Health Check: <a href="/health" style="color:#38BDF8;">/health</a></li>
                <li>Kết nối hiện tại: <strong>{_connections.Count}</strong> | Phòng đang mở: <strong>{_roomManager.ActiveRoomCount}</strong></li>
                <li>Reconnect Grace Period: <strong>{_options.DisconnectGraceSeconds}s</strong></li>
              </ul>
            </body>
            </html>
            """, "text/html; charset=utf-8"));

        _app.MapGet("/health", () => Results.Json(new
        {
            status = "ok",
            edition = "Internet-WebSocket",
            protocolVersion = ProtocolConstants.ProtocolVersion,
            activeConnections = _connections.Count,
            activeRooms = _roomManager.ActiveRoomCount,
            reconnectGraceSeconds = _options.DisconnectGraceSeconds,
            utcNow = DateTime.UtcNow
        }));

        _app.Map("/ws", HandleWebSocketUpgradeAsync);

        await _app.StartAsync(cancellationToken).ConfigureAwait(false);

        // Extract actual bound port (supports Port = 0 for ephemeral integration tests)
        IServerAddressesFeature? addresses = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
        string? firstAddr = addresses?.Addresses.FirstOrDefault();
        if (firstAddr is not null && Uri.TryCreate(firstAddr, UriKind.Absolute, out Uri? uri))
        {
            ListeningPort = uri.Port;
        }
        else
        {
            ListeningPort = _options.Port;
        }

        _logger.Success("WSS", $"Internet WebSocket Server listening on http://{bindIp}:{ListeningPort} (WS endpoint: /ws, Health: /health)");
    }

    private async Task HandleWebSocketUpgradeAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync("Expected WebSocket upgrade request at /ws.").ConfigureAwait(false);
            return;
        }

        if (_options.MaxConnections > 0 && _connections.Count >= _options.MaxConnections)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsync("Server reached maximum concurrent connections.").ConfigureAwait(false);
            return;
        }

        string remoteIp = context.Request.Headers["X-Forwarded-For"].FirstOrDefault()
                          ?? context.Connection.RemoteIpAddress?.ToString()
                          ?? "unknown";

        using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync().ConfigureAwait(false);
        var rateLimiter = new RateLimiter(_options.RateLimitMaxMessages, TimeSpan.FromSeconds(_options.RateLimitWindowSeconds));
        var connection = new WebSocketClientConnection(socket, remoteIp, rateLimiter);
        _connections[connection.ConnectionId] = connection;

        _logger.Info("WSS", $"Accepted WebSocket {connection.ConnectionId} from {remoteIp} (active={_connections.Count}).");

        CancellationToken ct = _shutdownCts?.Token ?? context.RequestAborted;
        try
        {
            while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                MessageEnvelope? envelope = await connection.ReadEnvelopeAsync(ct).ConfigureAwait(false);
                if (envelope is null)
                {
                    break;
                }

                await _router.HandleMessageAsync(connection, envelope, ct).ConfigureAwait(false);
            }
        }
        catch (MessageProtocolException ex)
        {
            _logger.Warn("PROTOCOL", $"Closing WebSocket {connection.ConnectionId}: {ex.Message}");
            await connection.SendAsync(MessageEnvelope.Create(MessageTypes.Error, new ErrorPayload
            {
                Code = "PROTOCOL_VIOLATION",
                Message = "Gói tin WebSocket không đúng định dạng hoặc vượt quá 64 KB."
            })).ConfigureAwait(false);
        }
        catch (WebSocketException)
        {
            _logger.Info("WSS", $"WebSocket {connection.ConnectionId} dropped unexpectedly.");
        }
        catch (OperationCanceledException)
        {
            // Server shutdown or client canceled.
        }
        catch (Exception ex)
        {
            _logger.Error("WSS", $"Unhandled WebSocket error on {connection.ConnectionId}: {ex.Message}");
        }
        finally
        {
            _connections.TryRemove(connection.ConnectionId, out _);
            try
            {
                await _router.HandleDisconnectAsync(connection).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error("DISCONNECT", $"Cleanup error for {connection.ConnectionId}: {ex.Message}");
            }

            await connection.DisposeAsync().ConfigureAwait(false);
            _logger.Info("WSS", $"Closed WebSocket {connection.ConnectionId} (active={_connections.Count}).");
        }
    }

    public async Task StopAsync()
    {
        if (_app is null)
        {
            return;
        }

        _logger.Info("WSS", "Shutting down Internet WebSocket Server...");

        MessageEnvelope shutdownNotice = MessageEnvelope.Create(MessageTypes.ServerShutdown, new SystemNotificationEvent
        {
            Severity = "Warning",
            Message = "Máy chủ Internet đang bảo trì / tạm dừng.",
            TimestampUtc = DateTime.UtcNow
        });

        foreach (WebSocketClientConnection conn in _connections.Values)
        {
            await conn.SendAsync(shutdownNotice).ConfigureAwait(false);
        }

        foreach (GameRoom room in _roomManager.GetAllRoomsSnapshot())
        {
            lock (room.SyncRoot)
            {
                room.CancelTimer();
            }
        }

        try { _shutdownCts?.Cancel(); } catch { }

        foreach (WebSocketClientConnection conn in _connections.Values)
        {
            await conn.DisposeAsync().ConfigureAwait(false);
        }

        try { await _app.StopAsync().ConfigureAwait(false); } catch { }
        await _app.DisposeAsync().ConfigureAwait(false);
        _app = null;

        _shutdownCts?.Dispose();
        _shutdownCts = null;
        _logger.Success("WSS", "Internet WebSocket Server stopped cleanly.");
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }
}

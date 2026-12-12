using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using EscapeTogether.Server.Configuration;
using EscapeTogether.Server.Data;
using EscapeTogether.Server.Logging;
using EscapeTogether.Server.Rooms;
using EscapeTogether.Server.Security;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Server.Networking;

/// <summary>
/// Asynchronous raw TCP server using TcpListener, TcpClient, and NetworkStream.
/// Manages concurrent persistent client connections, length-prefixed JSON framing,
/// room-scoped countdown timers, and clean shutdown.
/// </summary>
public sealed class TcpGameServer : IAsyncDisposable
{
    private readonly ServerOptions _options;
    private readonly ServerLogger _logger;
    private readonly AppDbContextFactory _dbFactory;
    private readonly RoomManager _roomManager;
    private readonly RoomTimerCoordinator _timerCoordinator;
    private readonly MessageRouter _router;
    private readonly ConcurrentDictionary<string, ClientConnection> _connections = new();
    private readonly ConcurrentDictionary<string, Task> _clientTasks = new();

    private TcpListener? _listener;
    private CancellationTokenSource? _serverCts;
    private Task? _acceptLoopTask;

    public TcpGameServer(ServerOptions options, ServerLogger? logger = null)
    {
        _options = options;
        _logger = logger ?? new ServerLogger();
        _dbFactory = new AppDbContextFactory(options.DatabasePath);
        _roomManager = new RoomManager();
        _timerCoordinator = new RoomTimerCoordinator(_options, _logger);

        var userRepo = new UserRepository(_dbFactory);
        var matchRepo = new MatchRepository(_dbFactory);
        _router = new MessageRouter(userRepo, matchRepo, _roomManager, _options, _logger,
            room => _timerCoordinator.StartRoomTimerAsync(room, _serverCts?.Token ?? CancellationToken.None));
        _timerCoordinator.SetTimeoutHandler(_router.HandleRoomTimeoutAsync);
    }

    public int ListeningPort { get; private set; }
    public int ActiveConnectionCount => _connections.Count;
    public int ActiveRoomCount => _roomManager.ActiveRoomCount;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await _dbFactory.InitializeAsync(_options.SeedDemoAccounts, cancellationToken).ConfigureAwait(false);

        IPAddress bindIp = IPAddress.TryParse(_options.BindAddress, out IPAddress? parsed)
            ? parsed
            : IPAddress.Any;

        _listener = new TcpListener(bindIp, _options.Port);
        _listener.Start();
        ListeningPort = ((IPEndPoint)_listener.LocalEndpoint).Port;

        _serverCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _acceptLoopTask = Task.Run(() => AcceptLoopAsync(_serverCts.Token), CancellationToken.None);

        _logger.Success("TCP", $"Server listening on {bindIp}:{ListeningPort} (DB: {Path.GetFullPath(_options.DatabasePath)})");
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener is not null)
        {
            try
            {
                TcpClient tcpClient = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                var rateLimiter = new RateLimiter(
                    _options.RateLimitMaxMessages,
                    TimeSpan.FromSeconds(_options.RateLimitWindowSeconds));

                var connection = new ClientConnection(tcpClient, rateLimiter);
                _connections[connection.ConnectionId] = connection;

                _logger.Info("TCP", $"Accepted connection {connection.ConnectionId} from {connection.RemoteEndPoint} (active={_connections.Count}).");

                Task clientTask = Task.Run(() => ClientReadLoopAsync(connection, ct), CancellationToken.None);
                _clientTasks[connection.ConnectionId] = clientTask;
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex) when (ct.IsCancellationRequested)
            {
                _logger.Info("TCP", $"Accept loop stopped: {ex.Message}");
                break;
            }
            catch (Exception ex)
            {
                _logger.Error("TCP", $"Error accepting client: {ex.Message}");
            }
        }
    }

    private async Task ClientReadLoopAsync(ClientConnection connection, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && !connection.IsDisposed)
            {
                MessageEnvelope? envelope = await MessageFramer
                    .ReadEnvelopeAsync(connection.Stream, ct)
                    .ConfigureAwait(false);

                if (envelope is null)
                {
                    // Peer closed connection cleanly on a frame boundary.
                    break;
                }

                await _router.HandleMessageAsync(connection, envelope, ct).ConfigureAwait(false);
            }
        }
        catch (MessageProtocolException ex)
        {
            _logger.Warn("PROTOCOL", $"Closing connection {connection.ConnectionId} due to protocol violation: {ex.Message}");
            await connection.SendAsync(MessageEnvelope.Create(MessageTypes.Error, new ErrorPayload
            {
                Code = "PROTOCOL_VIOLATION",
                Message = "Gói tin không đúng định dạng giao thức."
            })).ConfigureAwait(false);
        }
        catch (EndOfStreamException)
        {
            _logger.Info("TCP", $"Connection {connection.ConnectionId} disconnected mid-stream.");
        }
        catch (IOException)
        {
            _logger.Info("TCP", $"Connection {connection.ConnectionId} reset or closed by peer.");
        }
        catch (OperationCanceledException)
        {
            // Server shutting down.
        }
        catch (Exception ex)
        {
            // Isolate faulty clients so one bad connection can NEVER crash the server.
            _logger.Error("TCP", $"Unhandled error on connection {connection.ConnectionId}: {ex.Message}");
        }
        finally
        {
            _connections.TryRemove(connection.ConnectionId, out _);
            _clientTasks.TryRemove(connection.ConnectionId, out _);

            try
            {
                await _router.HandleDisconnectAsync(connection).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error("DISCONNECT", $"Cleanup error for {connection.ConnectionId}: {ex.Message}");
            }

            await connection.DisposeAsync().ConfigureAwait(false);
            _logger.Info("TCP", $"Closed connection {connection.ConnectionId} (active={_connections.Count}).");
        }
    }

    public async Task StopAsync()
    {
        if (_serverCts is null)
        {
            return;
        }

        _logger.Info("TCP", "Shutting down server...");

        MessageEnvelope shutdownNotice = MessageEnvelope.Create(MessageTypes.ServerShutdown, new SystemNotificationEvent
        {
            Severity = "Warning",
            Message = "Server đang dừng hoạt động.",
            TimestampUtc = DateTime.UtcNow
        });

        foreach (ClientConnection conn in _connections.Values)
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

        try { _serverCts.Cancel(); } catch { }
        try { _listener?.Stop(); } catch { }

        foreach (ClientConnection conn in _connections.Values)
        {
            await conn.DisposeAsync().ConfigureAwait(false);
        }

        if (_acceptLoopTask is not null)
        {
            try { await _acceptLoopTask.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false); } catch { }
        }

        Task[] activeClients = [.. _clientTasks.Values];
        if (activeClients.Length > 0)
        {
            try { await Task.WhenAll(activeClients).WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false); } catch { }
        }

        _serverCts.Dispose();
        _serverCts = null;
        _logger.Success("TCP", "Server stopped cleanly.");
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }
}

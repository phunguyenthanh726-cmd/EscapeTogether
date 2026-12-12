using EscapeTogether.Client.Models;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Client.Services;

/// <summary>
/// Common transport contract for both Local/LAN Raw TCP (<see cref="GameTcpClient"/>)
/// and Internet WebSocket/HTTPS (<see cref="GameWebSocketClient"/>).
/// </summary>
public interface IGameTransportClient : IAsyncDisposable
{
    bool IsConnected { get; }
    string ConnectedEndpoint { get; }

    event Action<MessageEnvelope>? ServerEventReceived;
    event Action<string>? Disconnected;

    Task<TResponse> SendRequestAsync<TRequest, TResponse>(
        string requestType,
        TRequest payload,
        int timeoutMs = 8000,
        CancellationToken cancellationToken = default);

    Task<int> PingAsync(int timeoutMs = 5000, CancellationToken cancellationToken = default);

    Task DisconnectAsync(bool notifyListeners = false);
}

/// <summary>
/// Facade switching cleanly between Raw TCP (LAN) and WebSocket/WSS (Internet)
/// according to the active <see cref="ClientSettings"/>.
/// </summary>
public sealed class GameTransportCoordinator : IGameTransportClient
{
    private readonly GameTcpClient _tcpClient = new();
    private readonly GameWebSocketClient _wsClient = new();
    private IGameTransportClient _active;

    public GameTransportCoordinator()
    {
        _active = _tcpClient;

        _tcpClient.ServerEventReceived += env => { if (ReferenceEquals(_active, _tcpClient)) ServerEventReceived?.Invoke(env); };
        _wsClient.ServerEventReceived += env => { if (ReferenceEquals(_active, _wsClient)) ServerEventReceived?.Invoke(env); };

        _tcpClient.Disconnected += reason => { if (ReferenceEquals(_active, _tcpClient)) Disconnected?.Invoke(reason); };
        _wsClient.Disconnected += reason => { if (ReferenceEquals(_active, _wsClient)) Disconnected?.Invoke(reason); };
    }

    public bool IsConnected => _active.IsConnected;
    public string ConnectedEndpoint => _active.ConnectedEndpoint;

    public event Action<MessageEnvelope>? ServerEventReceived;
    public event Action<string>? Disconnected;

    public async Task ConnectAsync(ClientSettings settings, CancellationToken cancellationToken = default)
    {
        await _tcpClient.DisconnectAsync(notifyListeners: false).ConfigureAwait(false);
        await _wsClient.DisconnectAsync(notifyListeners: false).ConfigureAwait(false);

        if (settings.ConnectionMode == ConnectionMode.InternetWebSocket)
        {
            _active = _wsClient;
            await _wsClient.ConnectAsync(settings.InternetServerUrl, timeoutMs: 12000, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _active = _tcpClient;
            await _tcpClient.ConnectAsync(settings.ServerHost, settings.ServerPort, timeoutMs: 5000, cancellationToken).ConfigureAwait(false);
        }
    }

    public Task<TResponse> SendRequestAsync<TRequest, TResponse>(
        string requestType,
        TRequest payload,
        int timeoutMs = 8000,
        CancellationToken cancellationToken = default)
        => _active.SendRequestAsync<TRequest, TResponse>(requestType, payload, timeoutMs, cancellationToken);

    public Task<int> PingAsync(int timeoutMs = 5000, CancellationToken cancellationToken = default)
        => _active.PingAsync(timeoutMs, cancellationToken);

    public async Task DisconnectAsync(bool notifyListeners = false)
    {
        await _tcpClient.DisconnectAsync(notifyListeners: false).ConfigureAwait(false);
        await _wsClient.DisconnectAsync(notifyListeners: false).ConfigureAwait(false);
        if (notifyListeners)
        {
            Disconnected?.Invoke("Đã ngắt kết nối khỏi máy chủ.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _tcpClient.DisposeAsync().ConfigureAwait(false);
        await _wsClient.DisposeAsync().ConfigureAwait(false);
    }
}

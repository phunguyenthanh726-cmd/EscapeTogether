using EscapeTogether.Server.Configuration;
using EscapeTogether.Server.Logging;
using EscapeTogether.Server.Rooms;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Server.Networking;

/// <summary>
/// Shared background countdown timer coordinator used by both the Raw TCP Server (LAN)
/// and the WebSocket Server (Internet) to broadcast periodic TimerSync events and trigger timeouts.
/// </summary>
public sealed class RoomTimerCoordinator
{
    private readonly ServerOptions _options;
    private readonly ServerLogger _logger;
    private Func<GameRoom, Task>? _timeoutHandler;

    public RoomTimerCoordinator(ServerOptions options, ServerLogger logger)
    {
        _options = options;
        _logger = logger;
    }

    public void SetTimeoutHandler(Func<GameRoom, Task> timeoutHandler)
    {
        _timeoutHandler = timeoutHandler;
    }

    public Task StartRoomTimerAsync(GameRoom room, CancellationToken serverToken)
    {
        CancellationTokenSource timerCts = CancellationTokenSource.CreateLinkedTokenSource(serverToken);

        lock (room.SyncRoot)
        {
            room.CancelTimer();
            room.TimerCts = timerCts;
        }

        _ = Task.Run(() => RoomTimerLoopAsync(room, timerCts.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    private async Task RoomTimerLoopAsync(GameRoom room, CancellationToken ct)
    {
        int ticksSinceSync = 0;
        int syncEvery = Math.Max(1, _options.TimerSyncIntervalSeconds);

        try
        {
            using var periodicTimer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
            while (await periodicTimer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                bool expired = false;
                TimerSyncEvent? syncPayload = null;
                List<IClientConnection> peers = [];

                lock (room.SyncRoot)
                {
                    if (room.Engine is null || !room.Engine.IsActive)
                    {
                        return;
                    }

                    int remaining = room.Engine.GetRemainingSeconds();
                    if (remaining <= 0)
                    {
                        expired = true;
                    }
                    else
                    {
                        ticksSinceSync++;
                        bool shouldSync = ticksSinceSync >= syncEvery * 2 || (remaining <= 10 && ticksSinceSync >= 2);
                        if (shouldSync)
                        {
                            ticksSinceSync = 0;
                            syncPayload = new TimerSyncEvent
                            {
                                ServerUtcNow = DateTime.UtcNow,
                                DeadlineUtc = room.Engine.DeadlineUtc,
                                RemainingSeconds = remaining
                            };
                            peers = room.Players
                                .Where(p => p.IsConnected && !p.Connection.IsDisposed)
                                .Select(p => p.Connection)
                                .ToList();
                        }
                    }
                }

                if (expired)
                {
                    if (_timeoutHandler is not null)
                    {
                        await _timeoutHandler(room).ConfigureAwait(false);
                    }
                    return;
                }

                if (syncPayload is not null && peers.Count > 0)
                {
                    MessageEnvelope msg = MessageEnvelope.Create(MessageTypes.TimerSync, syncPayload);
                    foreach (IClientConnection peer in peers)
                    {
                        await peer.SendAsync(msg, ct).ConfigureAwait(false);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal when match ends or server stops.
        }
        catch (Exception ex)
        {
            _logger.Error("TIMER", $"Timer error in room {room.RoomCode}: {ex.Message}");
        }
    }
}

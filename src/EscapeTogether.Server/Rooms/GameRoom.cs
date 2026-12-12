using EscapeTogether.Server.Game;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Enums;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Server.Rooms;

/// <summary>
/// Represents one isolated multiplayer room (maximum 2 players).
/// All state mutations on this room MUST be synchronized using <see cref="SyncRoot"/>.
/// </summary>
public sealed class GameRoom
{
    public GameRoom(string roomCode, RoomPlayer owner)
    {
        RoomCode = roomCode;
        OwnerUserId = owner.UserId;
        Players.Add(owner);
        State = RoomState.Waiting;
    }

    public string RoomCode { get; }
    public object SyncRoot { get; } = new();
    public int OwnerUserId { get; set; }
    public RoomState State { get; set; }
    public List<RoomPlayer> Players { get; } = [];
    public GameSessionEngine? Engine { get; set; }
    public bool MatchResultPersisted { get; set; }
    public CancellationTokenSource? TimerCts { get; set; }

    public RoomPlayer? FindPlayer(int userId) => Players.FirstOrDefault(p => p.UserId == userId);

    public bool CanStartGame()
    {
        return (State == RoomState.Waiting || State == RoomState.Ready) &&
               Players.Count == ProtocolConstants.MaxPlayersPerRoom &&
               Players.All(p => p.IsConnected && p.IsReady);
    }

    public void RefreshLobbyReadyState()
    {
        if (State == RoomState.Waiting || State == RoomState.Ready)
        {
            State = CanStartGame() ? RoomState.Ready : RoomState.Waiting;
        }
    }

    public RoomSnapshotDto BuildLobbySnapshot()
    {
        return new RoomSnapshotDto
        {
            RoomCode = RoomCode,
            State = State,
            OwnerUserId = OwnerUserId,
            CanStart = CanStartGame(),
            Players = Players.Select(p => p.ToDto(OwnerUserId)).ToList()
        };
    }

    public void CancelTimer()
    {
        CancellationTokenSource? cts = TimerCts;
        TimerCts = null;
        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
            cts.Dispose();
        }
    }
}

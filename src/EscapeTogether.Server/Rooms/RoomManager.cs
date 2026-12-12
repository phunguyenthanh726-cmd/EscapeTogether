using System.Security.Cryptography;
using EscapeTogether.Server.Networking;
using EscapeTogether.Shared.Enums;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Server.Rooms;

/// <summary>
/// Thread-safe registry managing multiple independent multiplayer rooms.
/// Guarantees atomic room creation, simultaneous-join safety, room isolation,
/// and automatic cleanup of abandoned rooms.
/// </summary>
public sealed class RoomManager
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // Omit ambiguous 0/O/1/I
    private readonly Dictionary<string, GameRoom> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _roomsLock = new();

    public int ActiveRoomCount
    {
        get
        {
            lock (_roomsLock)
            {
                return _rooms.Count;
            }
        }
    }

    public (bool Success, GameRoom? Room, string Error) CreateRoom(IClientConnection connection)
    {
        if (!connection.IsAuthenticated || connection.UserId is null || connection.Username is null)
        {
            return (false, null, "Bạn cần đăng nhập trước khi tạo phòng.");
        }

        lock (_roomsLock)
        {
            if (!string.IsNullOrEmpty(connection.CurrentRoomCode))
            {
                return (false, null, "Bạn đang ở trong một phòng khác. Hãy rời phòng hiện tại trước.");
            }

            string code = GenerateUniqueCodeLocked();
            var owner = new RoomPlayer
            {
                UserId = connection.UserId.Value,
                Username = connection.Username,
                Connection = connection,
                IsReady = false,
                IsConnected = true,
                Role = PlayerRole.None
            };

            var room = new GameRoom(code, owner);
            _rooms[code] = room;
            connection.CurrentRoomCode = code;
            return (true, room, string.Empty);
        }
    }

    public (bool Success, GameRoom? Room, string Error) JoinRoom(IClientConnection connection, string roomCode)
    {
        if (!connection.IsAuthenticated || connection.UserId is null || connection.Username is null)
        {
            return (false, null, "Bạn cần đăng nhập trước khi vào phòng.");
        }

        GameRoom? room;
        lock (_roomsLock)
        {
            if (!string.IsNullOrEmpty(connection.CurrentRoomCode))
            {
                return (false, null, "Bạn đang ở trong một phòng khác. Hãy rời phòng hiện tại trước.");
            }

            if (!_rooms.TryGetValue(roomCode, out room))
            {
                return (false, null, $"Không tìm thấy phòng với mã '{roomCode}'.");
            }

            // Lock the room while holding _roomsLock to keep room existence + capacity check atomic.
            lock (room.SyncRoot)
            {
                if (room.State == RoomState.Playing)
                {
                    return (false, null, "Phòng này đang trong trận đấu, không thể tham gia.");
                }

                if (room.Players.Any(p => p.UserId == connection.UserId.Value))
                {
                    return (false, null, "Bạn đã ở trong phòng này rồi.");
                }

                if (room.Players.Count >= ProtocolConstants.MaxPlayersPerRoom)
                {
                    return (false, null, "Phòng đã đủ 2 người chơi.");
                }

                room.Players.Add(new RoomPlayer
                {
                    UserId = connection.UserId.Value,
                    Username = connection.Username,
                    Connection = connection,
                    IsReady = false,
                    IsConnected = true,
                    Role = PlayerRole.None
                });

                if (room.State is RoomState.Won or RoomState.Lost or RoomState.Aborted)
                {
                    room.State = RoomState.Waiting;
                    room.Engine = null;
                    room.MatchResultPersisted = false;
                }

                room.RefreshLobbyReadyState();
                connection.CurrentRoomCode = room.RoomCode;
                return (true, room, string.Empty);
            }
        }
    }

    public GameRoom? GetRoom(string? roomCode)
    {
        if (string.IsNullOrWhiteSpace(roomCode))
        {
            return null;
        }

        lock (_roomsLock)
        {
            return _rooms.TryGetValue(roomCode, out GameRoom? room) ? room : null;
        }
    }

    public bool TryRemoveEmptyRoom(string roomCode)
    {
        lock (_roomsLock)
        {
            if (!_rooms.TryGetValue(roomCode, out GameRoom? room))
            {
                return false;
            }

            lock (room.SyncRoot)
            {
                if (room.Players.Count == 0 || room.Players.All(p => !p.IsConnected))
                {
                    room.CancelTimer();
                    _rooms.Remove(roomCode);
                    return true;
                }
            }

            return false;
        }
    }

    public List<GameRoom> GetAllRoomsSnapshot()
    {
        lock (_roomsLock)
        {
            return [.. _rooms.Values];
        }
    }

    private string GenerateUniqueCodeLocked()
    {
        Span<char> chars = stackalloc char[ProtocolConstants.RoomCodeLength];
        for (int attempt = 0; attempt < 100; attempt++)
        {
            for (int i = 0; i < chars.Length; i++)
            {
                chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
            }

            string candidate = new(chars);
            if (!_rooms.ContainsKey(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Unable to allocate a unique room code.");
    }
}

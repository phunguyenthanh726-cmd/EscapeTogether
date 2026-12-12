using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Shared.DTOs;

public sealed class RoomPlayerDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public bool IsOwner { get; set; }
    public bool IsReady { get; set; }
    public bool IsConnected { get; set; }
    public PlayerRole Role { get; set; }
}

public sealed class RoomSnapshotDto
{
    public string RoomCode { get; set; } = string.Empty;
    public RoomState State { get; set; }
    public int OwnerUserId { get; set; }
    public List<RoomPlayerDto> Players { get; set; } = [];
    public bool CanStart { get; set; }
}

public sealed class CreateRoomRequest
{
}

public sealed class CreateRoomResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public RoomSnapshotDto? Room { get; set; }
}

public sealed class JoinRoomRequest
{
    public string RoomCode { get; set; } = string.Empty;
}

public sealed class JoinRoomResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public RoomSnapshotDto? Room { get; set; }
}

public sealed class LeaveRoomRequest
{
}

public sealed class LeaveRoomResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class SetReadyRequest
{
    public bool IsReady { get; set; }
}

public sealed class SetReadyResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public RoomSnapshotDto? Room { get; set; }
}

public sealed class StartGameRequest
{
}

public sealed class StartGameResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class ReturnToLobbyRequest
{
}

public sealed class ReturnToLobbyResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public RoomSnapshotDto? Room { get; set; }
}

public sealed class SendChatRequest
{
    public string Text { get; set; } = string.Empty;
}

public sealed class SendChatResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class ChatMessageDto
{
    public string SenderUsername { get; set; } = string.Empty;
    public PlayerRole SenderRole { get; set; }
    public bool IsSystem { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
}

public sealed class PlayerDisconnectedEvent
{
    public string RoomCode { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool MatchAborted { get; set; }
    public int ReconnectGraceSeconds { get; set; }
}

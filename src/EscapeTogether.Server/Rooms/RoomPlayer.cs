using EscapeTogether.Server.Networking;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Server.Rooms;

public sealed class RoomPlayer
{
    public required int UserId { get; init; }
    public required string Username { get; init; }
    public required IClientConnection Connection { get; set; }
    public bool IsReady { get; set; }
    public bool IsConnected { get; set; } = true;
    public PlayerRole Role { get; set; } = PlayerRole.None;

    public RoomPlayerDto ToDto(int ownerUserId) => new()
    {
        UserId = UserId,
        Username = Username,
        IsOwner = UserId == ownerUserId,
        IsReady = IsReady,
        IsConnected = IsConnected,
        Role = Role
    };
}

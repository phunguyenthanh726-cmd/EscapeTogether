using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Server.Data.Entities;

public sealed class MatchParticipantEntity
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public int UserId { get; set; }
    public PlayerRole PlayerRole { get; set; }

    public MatchEntity Match { get; set; } = null!;
    public UserEntity User { get; set; } = null!;
}

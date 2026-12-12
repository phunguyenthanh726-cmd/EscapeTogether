namespace EscapeTogether.Server.Data.Entities;

public sealed class UserEntity
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string NormalizedUsername { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }

    public List<MatchParticipantEntity> MatchParticipants { get; set; } = [];
}

using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Server.Data.Entities;

public sealed class MatchEntity
{
    public int Id { get; set; }
    public string RoomCode { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime EndedAtUtc { get; set; }
    public MatchResult Result { get; set; }
    public int DurationSeconds { get; set; }
    public int SolvedPuzzleCount { get; set; }
    public int HintCount { get; set; }

    public List<MatchParticipantEntity> Participants { get; set; } = [];
}

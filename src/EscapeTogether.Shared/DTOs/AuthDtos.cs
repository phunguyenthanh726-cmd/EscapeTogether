using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Shared.DTOs;

public sealed class ErrorPayload
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public sealed class RegisterRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class RegisterResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int? UserId { get; set; }
    public string? Username { get; set; }
}

public sealed class LoginRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class LoginResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int? UserId { get; set; }
    public string? Username { get; set; }
    public string? SessionToken { get; set; }
}

public sealed class ResumeSessionRequest
{
    public string SessionToken { get; set; } = string.Empty;
}

public sealed class ResumeSessionResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int? UserId { get; set; }
    public string? Username { get; set; }
    public RoomSnapshotDto? Room { get; set; }
    public GameStateSnapshotDto? GameState { get; set; }
}

public sealed class LogoutRequest
{
}

public sealed class LogoutResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class GetMatchHistoryRequest
{
    public int Limit { get; set; } = 30;
}

public sealed class MatchHistoryEntryDto
{
    public int MatchId { get; set; }
    public string RoomCode { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime EndedAtUtc { get; set; }
    public MatchResult Result { get; set; }
    public int DurationSeconds { get; set; }
    public int SolvedPuzzleCount { get; set; }
    public int HintCount { get; set; }
    public PlayerRole YourRole { get; set; }
    public string PartnerUsername { get; set; } = string.Empty;
}

public sealed class GetMatchHistoryResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<MatchHistoryEntryDto> Matches { get; set; } = [];
}

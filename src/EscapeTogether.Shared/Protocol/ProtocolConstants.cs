namespace EscapeTogether.Shared.Protocol;

/// <summary>
/// Shared network protocol constants and validation limits.
/// Never store puzzle answers or private server logic in this assembly.
/// </summary>
public static class ProtocolConstants
{
    public const int ProtocolVersion = 1;

    /// <summary>
    /// 4-byte Big-Endian length prefix preceding every UTF-8 JSON payload.
    /// </summary>
    public const int HeaderSize = 4;

    /// <summary>
    /// Maximum allowed JSON frame size in bytes (64 KB) to prevent memory abuse.
    /// </summary>
    public const int MaxMessageSize = 65_536;

    public const string DefaultHost = "127.0.0.1";
    public const int DefaultPort = 5500;

    /// <summary>
    /// Standard match countdown duration: 30 minutes (1800 seconds).
    /// </summary>
    public const int DefaultGameDurationSeconds = 1800;

    public const int RoomCodeLength = 6;
    public const int MaxPlayersPerRoom = 2;
    public const int TotalPuzzleCount = 7;

    // Input validation bounds
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 24;
    public const int MinPasswordLength = 6;
    public const int MaxPasswordLength = 64;
    public const int MaxChatMessageLength = 300;
    public const int MaxPuzzleAnswerLength = 64;
}

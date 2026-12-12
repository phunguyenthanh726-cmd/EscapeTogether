using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Server.Configuration;

/// <summary>
/// Runtime configuration for the TCP game server.
/// Supports configurable port (including 0 for ephemeral test ports),
/// SQLite database path, countdown duration, and rate limiting.
/// </summary>
public sealed class ServerOptions
{
    public string BindAddress { get; set; } = "0.0.0.0";
    public int Port { get; set; } = ProtocolConstants.DefaultPort;
    public string DatabasePath { get; set; } = "escapetogether.db";
    public int GameDurationSeconds { get; set; } = ProtocolConstants.DefaultGameDurationSeconds;
    public int TimerSyncIntervalSeconds { get; set; } = 5;
    public int RateLimitMaxMessages { get; set; } = 120;
    public int RateLimitWindowSeconds { get; set; } = 10;
    public bool SeedDemoAccounts { get; set; } = true;

    /// <summary>
    /// Seconds to hold an unexpectedly disconnected player's active match slot before aborting.
    /// 0 = immediate safe abort (default for Local/LAN Edition); > 0 (e.g. 45s) for Internet Edition.
    /// </summary>
    public int DisconnectGraceSeconds { get; set; } = 0;

    /// <summary>
    /// Maximum simultaneous connections accepted by the server (0 = unlimited).
    /// </summary>
    public int MaxConnections { get; set; } = 200;
}

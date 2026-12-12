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
}

using EscapeTogether.Server.Configuration;
using EscapeTogether.Server.Logging;
using EscapeTogether.Server.Networking;

namespace EscapeTogether.Tests.TestHelpers;

/// <summary>
/// Starts an isolated real TcpGameServer bound to 127.0.0.1:0 with a dedicated temp SQLite database.
/// </summary>
public sealed class TestServerHost : IAsyncDisposable
{
    private readonly string _tempDir;
    public TcpGameServer Server { get; }
    public int Port => Server.ListeningPort;

    private TestServerHost(string tempDir, TcpGameServer server)
    {
        _tempDir = tempDir;
        Server = server;
    }

    public static async Task<TestServerHost> StartNewAsync(int gameDurationSeconds = 1800, int timerSyncIntervalSeconds = 2)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "EscapeTogetherTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        var options = new ServerOptions
        {
            BindAddress = "127.0.0.1",
            Port = 0, // Ephemeral port for conflict-free parallel test runs
            DatabasePath = Path.Combine(tempDir, "test.db"),
            GameDurationSeconds = gameDurationSeconds,
            TimerSyncIntervalSeconds = timerSyncIntervalSeconds,
            RateLimitMaxMessages = 500,
            RateLimitWindowSeconds = 10,
            SeedDemoAccounts = false
        };

        var server = new TcpGameServer(options, new ServerLogger(quiet: true));
        await server.StartAsync();
        return new TestServerHost(tempDir, server);
    }

    public async Task<TcpTestClient> ConnectClientAsync()
    {
        var client = new TcpTestClient();
        await client.ConnectAsync(Port);
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        await Server.DisposeAsync();
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // SQLite file handles may release asynchronously on Windows.
        }
    }
}

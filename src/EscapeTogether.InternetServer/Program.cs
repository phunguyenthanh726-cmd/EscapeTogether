using EscapeTogether.Server.Configuration;
using EscapeTogether.Server.Logging;

namespace EscapeTogether.InternetServer;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        ServerOptions options = BuildOptions(args);
        var logger = new ServerLogger();

        PrintBanner(options);

        using var shutdownCts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            logger.Warn("SYS", "Nhận tín hiệu Ctrl+C, đang dừng Internet Server an toàn...");
            shutdownCts.Cancel();
        };

        await using var host = new InternetGameHost(options, logger);

        try
        {
            await host.StartAsync(shutdownCts.Token).ConfigureAwait(false);
            Console.WriteLine($"  [Local WS]   : ws://127.0.0.1:{host.ListeningPort}/ws");
            Console.WriteLine($"  [Health URL] : http://127.0.0.1:{host.ListeningPort}/health");
            Console.WriteLine("  [Cloud PaaS] : Kết nối bằng wss://<ten-mien-cua-ban>/ws (Render / Railway / Fly.io tự cấp TLS HTTPS)");
            if (options.SeedDemoAccounts)
            {
                Console.WriteLine("  [Demo Mode]  : Đã bật tài khoản thử nghiệm (scientist_demo / operator_demo, MK: DemoLab123)");
            }
            else
            {
                Console.WriteLine("  [Security]   : Đã tắt tài khoản demo mặc định trên Internet (người chơi tự Đăng ký tài khoản mới).");
            }
            Console.WriteLine("-----------------------------------------------------------------");

            try
            {
                await Task.Delay(Timeout.Infinite, shutdownCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            await host.StopAsync().ConfigureAwait(false);
            return 0;
        }
        catch (Exception ex)
        {
            logger.Error("FATAL", $"Không thể khởi chạy Internet Server: {ex.Message}");
            return 1;
        }
    }

    private static ServerOptions BuildOptions(string[] args)
    {
        // Cloud PaaS (Render, Railway, Fly.io) injects PORT automatically.
        int defaultPort = int.TryParse(Environment.GetEnvironmentVariable("PORT"), out int envPort) && envPort > 0
            ? envPort
            : 8080;

        string defaultDb = Environment.GetEnvironmentVariable("DATABASE_PATH")
            ?? "escapetogether-internet.db";

        int defaultDuration = int.TryParse(Environment.GetEnvironmentVariable("GAME_DURATION_SECONDS"), out int envDur) && envDur > 0
            ? envDur
            : 1800;

        int defaultGrace = int.TryParse(Environment.GetEnvironmentVariable("DISCONNECT_GRACE_SECONDS"), out int envGrace) && envGrace >= 0
            ? envGrace
            : 45;

        bool defaultSeed = string.Equals(Environment.GetEnvironmentVariable("SEED_DEMO_ACCOUNTS"), "true", StringComparison.OrdinalIgnoreCase);

        int defaultMaxConn = int.TryParse(Environment.GetEnvironmentVariable("MAX_CONNECTIONS"), out int envMax) && envMax > 0
            ? envMax
            : 200;

        var options = new ServerOptions
        {
            BindAddress = "0.0.0.0",
            Port = defaultPort,
            DatabasePath = defaultDb,
            GameDurationSeconds = defaultDuration,
            DisconnectGraceSeconds = defaultGrace,
            SeedDemoAccounts = defaultSeed,
            MaxConnections = defaultMaxConn
        };

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--port" when i + 1 < args.Length && int.TryParse(args[i + 1], out int port):
                    options.Port = port;
                    i++;
                    break;
                case "--host" when i + 1 < args.Length:
                    options.BindAddress = args[++i];
                    break;
                case "--db" when i + 1 < args.Length:
                    options.DatabasePath = args[++i];
                    break;
                case "--duration" when i + 1 < args.Length && int.TryParse(args[i + 1], out int dur) && dur > 0:
                    options.GameDurationSeconds = dur;
                    i++;
                    break;
                case "--grace" when i + 1 < args.Length && int.TryParse(args[i + 1], out int grace) && grace >= 0:
                    options.DisconnectGraceSeconds = grace;
                    i++;
                    break;
                case "--seed":
                    options.SeedDemoAccounts = true;
                    break;
                case "--no-seed":
                    options.SeedDemoAccounts = false;
                    break;
            }
        }

        return options;
    }

    private static void PrintBanner(ServerOptions options)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("=================================================================");
        Console.WriteLine("   ESCAPE TOGETHER – THE FORGOTTEN LAB (INTERNET WEBSOCKET SERVER)");
        Console.WriteLine("   ASP.NET Core 10 WSS/HTTPS Ready (Render / Railway / Fly.io)");
        Console.WriteLine("=================================================================");
        Console.ResetColor();
        Console.WriteLine($"  Listen       : http://{options.BindAddress}:{options.Port} (WS: /ws)");
        Console.WriteLine($"  Database     : {Path.GetFullPath(options.DatabasePath)}");
        Console.WriteLine($"  Match Timer  : {options.GameDurationSeconds / 60} phút ({options.GameDurationSeconds}s)");
        Console.WriteLine($"  Grace Period : {options.DisconnectGraceSeconds}s (tự giữ chỗ khi rớt mạng Internet)");
        Console.WriteLine();
    }
}

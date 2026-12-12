using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using EscapeTogether.Server.Configuration;
using EscapeTogether.Server.Logging;
using EscapeTogether.Server.Networking;

namespace EscapeTogether.Server;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        ServerOptions options = ParseArguments(args);
        var logger = new ServerLogger();

        PrintBanner(options);

        using var shutdownCts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            logger.Warn("SYS", "Nhận tín hiệu Ctrl+C, đang dừng Server an toàn...");
            shutdownCts.Cancel();
        };

        await using var server = new TcpGameServer(options, logger);

        try
        {
            await server.StartAsync(shutdownCts.Token).ConfigureAwait(false);
            PrintConnectionAddresses(server.ListeningPort, options.SeedDemoAccounts);

            try
            {
                await Task.Delay(Timeout.Infinite, shutdownCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Graceful shutdown requested.
            }

            await server.StopAsync().ConfigureAwait(false);
            return 0;
        }
        catch (Exception ex)
        {
            logger.Error("FATAL", $"Không thể khởi chạy Server: {ex.Message}");
            return 1;
        }
    }

    private static ServerOptions ParseArguments(string[] args)
    {
        var options = new ServerOptions();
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
                case "--no-seed":
                    options.SeedDemoAccounts = false;
                    break;
            }
        }

        return options;
    }

    private static void PrintBanner(ServerOptions options)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("=================================================================");
        Console.WriteLine("   ESCAPE TOGETHER – THE FORGOTTEN LAB (AUTHORITATIVE TCP SERVER)");
        Console.WriteLine("   NT106 – Fundamentals of Network Programming (.NET 10 LTS)");
        Console.WriteLine("=================================================================");
        Console.ResetColor();
        Console.WriteLine($"  Bind Address : {options.BindAddress}:{options.Port}");
        Console.WriteLine($"  Database     : {Path.GetFullPath(options.DatabasePath)}");
        Console.WriteLine($"  Match Timer  : {options.GameDurationSeconds / 60} phút ({options.GameDurationSeconds}s)");
        Console.WriteLine();
    }

    private static void PrintConnectionAddresses(int port, bool demoSeeded)
    {
        Console.WriteLine($"  [Local]      : 127.0.0.1:{port}");
        foreach (string lanIp in GetLocalIPv4Addresses())
        {
            Console.WriteLine($"  [LAN]        : {lanIp}:{port}");
        }

        if (demoSeeded)
        {
            Console.WriteLine();
            Console.WriteLine("  [Tài khoản Demo cục bộ (chỉ dùng thử nghiệm/LAN)]");
            Console.WriteLine("    • scientist_demo / DemoLab123");
            Console.WriteLine("    • operator_demo  / DemoLab123");
        }

        Console.WriteLine();
        Console.WriteLine("  Nhấn Ctrl+C để dừng Server an toàn.");
        Console.WriteLine("-----------------------------------------------------------------");
    }

    private static IEnumerable<string> GetLocalIPv4Addresses()
    {
        var results = new List<string>();
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                foreach (UnicastIPAddressInformation addr in ni.GetIPProperties().UnicastAddresses)
                {
                    if (addr.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(addr.Address))
                    {
                        results.Add(addr.Address.ToString());
                    }
                }
            }
        }
        catch
        {
            // Ignore network interface enumeration errors in restricted environments.
        }

        return results;
    }
}

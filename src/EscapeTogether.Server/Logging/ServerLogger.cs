namespace EscapeTogether.Server.Logging;

/// <summary>
/// Lightweight thread-safe server logger.
/// Never pass plaintext passwords or hashes into log messages.
/// </summary>
public sealed class ServerLogger
{
    private readonly object _consoleLock = new();
    private readonly bool _quiet;

    public ServerLogger(bool quiet = false)
    {
        _quiet = quiet;
    }

    public void Info(string category, string message) => Write("INFO ", category, message, ConsoleColor.Cyan);
    public void Success(string category, string message) => Write("OK   ", category, message, ConsoleColor.Green);
    public void Warn(string category, string message) => Write("WARN ", category, message, ConsoleColor.Yellow);
    public void Error(string category, string message) => Write("ERROR", category, message, ConsoleColor.Red);

    private void Write(string level, string category, string message, ConsoleColor color)
    {
        if (_quiet)
        {
            return;
        }

        string line = $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z] [{level}] [{category}] {message}";
        lock (_consoleLock)
        {
            ConsoleColor previous = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine(line);
            Console.ForegroundColor = previous;
        }
    }
}

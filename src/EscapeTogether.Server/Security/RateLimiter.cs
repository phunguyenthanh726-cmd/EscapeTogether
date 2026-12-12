namespace EscapeTogether.Server.Security;

/// <summary>
/// Simple per-connection sliding-window rate limiter to mitigate message flooding.
/// </summary>
public sealed class RateLimiter
{
    private readonly int _maxMessages;
    private readonly TimeSpan _window;
    private readonly Queue<DateTime> _timestamps = new();
    private readonly object _lock = new();

    public RateLimiter(int maxMessages, TimeSpan window)
    {
        _maxMessages = Math.Max(1, maxMessages);
        _window = window;
    }

    public bool TryAcquire()
    {
        DateTime now = DateTime.UtcNow;
        DateTime cutoff = now - _window;

        lock (_lock)
        {
            while (_timestamps.Count > 0 && _timestamps.Peek() < cutoff)
            {
                _timestamps.Dequeue();
            }

            if (_timestamps.Count >= _maxMessages)
            {
                return false;
            }

            _timestamps.Enqueue(now);
            return true;
        }
    }
}

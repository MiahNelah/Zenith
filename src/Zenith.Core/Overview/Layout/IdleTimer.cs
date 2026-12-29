namespace Zenith.Core.Overview;

/// <summary>R-2101: tells when a window has been left alone for long enough.</summary>
public sealed class IdleTimer
{
    private const long Most = 250; // ms between two updates: the time when the game hides the window does not count

    private long? last;
    private long idle;

    public void Restart() => (last, idle) = (null, 0);

    /// <param name="used">The mouse is on it.</param>
    /// <param name="now">In milliseconds.</param>
    /// <param name="seconds">0 or less for never.</param>
    public bool Next(bool used, long now, int seconds)
    {
        var passed = last is { } before ? Math.Clamp(now - before, 0, Most) : 0;
        last = now;
        idle = used ? 0 : idle + passed;
        return seconds > 0 && idle >= seconds * 1000L;
    }
}

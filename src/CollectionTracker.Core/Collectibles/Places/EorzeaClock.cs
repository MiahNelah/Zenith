namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1001.</summary>
public static class EorzeaClock
{
    private const long Day = 70 * 60; // seconds on Earth
    private const long MinutesPerDay = 24 * 60;

    /// <summary>The minute of the Eorzean day.</summary>
    public static int Minute(DateTimeOffset now)
    {
        var into = ((now.ToUnixTimeSeconds() % Day) + Day) % Day;
        return (int)(into * MinutesPerDay / Day);
    }

    /// <summary>R-1137. <paramref name="start"/>, <paramref name="end"/>: minutes of the Eorzean day, the end not included; equal when there is no limit.</summary>
    /// <param name="notice">How long before, in minutes on Earth, it is told.</param>
    public static HoursState StateAt(int minute, int start, int end, double notice)
    {
        static int After(int from, int to) => (((to - from) % (int)MinutesPerDay) + (int)MinutesPerDay) % (int)MinutesPerDay;
        return start == end || After(start, minute) < After(start, end) ? HoursState.Open
            : After(minute, start) * (Day / 60d) / MinutesPerDay < notice ? HoursState.Soon
            : HoursState.Closed;
    }
}

public enum HoursState
{
    Closed,
    Soon,
    Open,
}

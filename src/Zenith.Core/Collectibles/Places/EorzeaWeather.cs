namespace Zenith.Core.Collectibles;

/// <summary>The weathers of a zone (WeatherRate row): the chance of each, out of 100, in the order of the sheet.</summary>
public readonly record struct WeatherChance(uint Weather, int Chance);

/// <summary>R-2131: what the game showed in a zone (TerritoryType row), 0 when unknown.</summary>
public sealed record SeenWeather(uint Zone, uint Weather, DateTimeOffset At)
{
    /// <summary>Null for another zone or another period: the forecast tells them.</summary>
    public uint? In(uint zone, DateTimeOffset now)
        => Weather != 0 && zone != 0 && zone == Zone && At.ToUnixTimeSeconds() / EorzeaWeather.Period == now.ToUnixTimeSeconds() / EorzeaWeather.Period ? Weather : null;
}

/// <summary>Spec F119, R-1212: the forecast, which only depends on the time; nothing is asked to the game.</summary>
public static class EorzeaWeather
{
    /// <summary>How long a weather lasts, in seconds on Earth: 8 hours of Eorzea.</summary>
    public const int Period = 1400;

    private const int Hour = 175;

    /// <summary>The number the game draws for this period, from 0 to 99.</summary>
    public static int Draw(DateTimeOffset now)
    {
        var seconds = now.ToUnixTimeSeconds();
        var hour = seconds / Hour;
        var increment = (uint)((hour + 8 - (hour % 8)) % 24);
        var days = (uint)(seconds / (Hour * 24));
        unchecked
        {
            var seed = (days * 100) + increment;
            var mixed = (seed << 11) ^ seed;
            return (int)(((mixed >> 8) ^ mixed) % 100);
        }
    }

    /// <summary>0 when the zone has no weather.</summary>
    public static uint At(IReadOnlyList<WeatherChance> zone, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var draw = Draw(now);
        var total = 0;
        foreach (var (weather, chance) in zone)
        {
            total += chance;
            if (draw < total)
            {
                return weather;
            }
        }

        return 0;
    }

    /// <summary>Whether one of <paramref name="wanted"/> is there now, or will be within <paramref name="notice"/> minutes.</summary>
    /// <param name="earlier">Periods to look back: 1 for the weather that must come before.</param>
    /// <param name="shown">R-2131: the weather the game shows now, null for the forecast.</param>
    public static HoursState StateAt(IReadOnlyList<WeatherChance> zone, IReadOnlyCollection<uint> wanted, DateTimeOffset now, double notice, int earlier = 0, uint? shown = null)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        bool Is(DateTimeOffset at) => wanted.Contains(At(zone, at.AddSeconds(-earlier * Period)));
        if (shown is { } seen && earlier == 0 ? wanted.Contains(seen) : Is(now))
        {
            return HoursState.Open;
        }

        var left = Period - (now.ToUnixTimeSeconds() % Period);
        for (var after = left; after < notice * 60; after += Period)
        {
            if (Is(now.AddSeconds(after)))
            {
                return HoursState.Soon;
            }
        }

        return HoursState.Closed;
    }

    /// <summary>The best of several zones.</summary>
    public static HoursState Best(IEnumerable<HoursState> states) => states.DefaultIfEmpty(HoursState.Closed).Max();
}

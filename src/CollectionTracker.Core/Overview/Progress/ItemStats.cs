namespace CollectionTracker.Core.Overview;

public enum StatFormat : byte
{
    Plain,

    /// <summary>With its sign, 0 included.</summary>
    WithSign,

    /// <summary>Thousandths of a second.</summary>
    Seconds,
}

/// <summary>R-980: a statistic, named by the game.</summary>
public sealed record ItemStat(int Id, string Name, StatFormat Format = StatFormat.Plain);

public readonly record struct StatValue(int Stat, int Value);

/// <summary>Spec F97.</summary>
public static class ItemStats
{
    /// <summary>The values of the best quality: <paramref name="better"/> adds to <paramref name="values"/>. Row 0 of the game's sheet is no statistic.</summary>
    public static IReadOnlyList<StatValue> Best(IEnumerable<StatValue> values, IEnumerable<StatValue> better)
        => [.. values.Concat(better).Where(v => v.Stat != 0 && v.Value != 0).GroupBy(v => v.Stat).Select(g => new StatValue(g.Key, g.Sum(v => v.Value))).Where(v => v.Value != 0)];

    /// <summary>Null without this statistic.</summary>
    public static int? Of(IReadOnlyList<StatValue> values, int stat)
    {
        ArgumentNullException.ThrowIfNull(values);
        foreach (var value in values)
        {
            if (value.Stat == stat)
            {
                return value.Value;
            }
        }

        return null;
    }

    public static string Text(int value, StatFormat format, IFormatProvider culture) => format switch
    {
        StatFormat.WithSign => value.ToString("+#,0;-#,0;0", culture),
        StatFormat.Seconds => (value / 1000d).ToString("0.00", culture),
        _ => value.ToString("N0", culture),
    };

    /// <summary>Room for the heading, within reason; a Japanese letter takes two.</summary>
    internal static float Width(string name) => Math.Clamp((name.Sum(c => c > '\u2E80' ? 2 : 1) * 6.5f) + 12f, 56f, 120f);
}

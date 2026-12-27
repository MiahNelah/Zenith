using System.Globalization;
using System.Text.Json;
using Zenith.Core.Localization;

namespace Zenith.Core.Collectibles;

/// <summary>F175: a level the game only tells on the spot.</summary>
public enum SideLevel
{
    Elemental,
    Resistance,
    Sanctuary,
    Knowledge,
}

/// <summary>A line of a card. <see cref="Value"/>: null when it was never seen; <see cref="Max"/>: 0 when it is not known.</summary>
public sealed record SideRank(string Label, int? Value, int Max, string Tooltip)
{
    public bool Done => Max > 0 && Value >= Max;

    public string Shown(Language language)
        => Value is not { } value ? Loc.Format(language, Text.SideUnseen, Label)
            : $"{Label}  {value.ToString(CultureInfo.InvariantCulture)}{(Max > 0 ? $" / {Max.ToString(CultureInfo.InvariantCulture)}" : string.Empty)}";
}

public sealed record SupportJob(uint Id, string Name, int Max);

/// <summary>R-1650: the last levels seen by a character.</summary>
/// <param name="Jobs">MKDSupportJob row → its level.</param>
public sealed record SideLevelsSeen(IReadOnlyDictionary<SideLevel, int> Levels, IReadOnlyDictionary<uint, int> Jobs)
{
    private const int Most = 100; // more is not a level

    public static SideLevelsSeen Empty { get; } = new(new Dictionary<SideLevel, int>(), new Dictionary<uint, int>());

    /// <summary>What was just read. Zero is what the game says before it knows; a level may go down.</summary>
    /// <returns>This one when nothing changed.</returns>
    public SideLevelsSeen With(IEnumerable<KeyValuePair<SideLevel, int>> levels, IEnumerable<KeyValuePair<uint, int>> jobs)
    {
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(jobs);
        var (newLevels, newJobs) = (Merge(Levels, levels), Merge(Jobs, jobs));
        return newLevels is null && newJobs is null ? this : new SideLevelsSeen(newLevels ?? Levels, newJobs ?? Jobs);
    }

    private static Dictionary<T, int>? Merge<T>(IReadOnlyDictionary<T, int> known, IEnumerable<KeyValuePair<T, int>> read)
        where T : notnull
    {
        var changes = read.Where(r => r.Value is > 0 and <= Most && known.GetValueOrDefault(r.Key) != r.Value).ToList();
        if (changes.Count == 0)
        {
            return null;
        }

        var merged = known.ToDictionary(k => k.Key, k => k.Value);
        foreach (var (key, value) in changes)
        {
            merged[key] = value;
        }

        return merged;
    }

    public string Serialize() => JsonSerializer.Serialize(new Saved(Levels.ToDictionary(l => l.Key.ToString(), l => l.Value), Jobs.ToDictionary(j => j.Key, j => j.Value)));

    /// <summary>Null for a text that is not one of these; an unknown level is left out.</summary>
    public static SideLevelsSeen? TryRead(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Saved>(json) is not { } saved ? null
                : Empty.With((saved.Levels ?? []).Where(l => Enum.IsDefined(typeof(SideLevel), l.Key)).Select(l => KeyValuePair.Create(Enum.Parse<SideLevel>(l.Key), l.Value)), saved.Jobs ?? []);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record Saved(Dictionary<string, int>? Levels, Dictionary<uint, int>? Jobs);
}

/// <summary>Spec F175.</summary>
public static class SideLevels
{
    private const int MostElemental = 60;
    private const int MostResistance = 25;
    private const int MostSanctuary = 20;

    /// <summary>R-1650: the level told in a zone, null for none.</summary>
    public static SideLevel? In(uint territory) => Areas.All.FirstOrDefault(a => a.Territories.Contains(territory))?.Group switch
    {
        Areas.Eureka => SideLevel.Elemental,
        Areas.Bozja => SideLevel.Resistance,
        Areas.Island => SideLevel.Sanctuary,
        Areas.Occult => SideLevel.Knowledge,
        _ => null,
    };

    /// <summary>R-1651: the lines of a card.</summary>
    public static IReadOnlyList<SideRank> Of(SideContent content, SideLevelsSeen seen, IReadOnlyList<SupportJob> jobs, Language language)
    {
        ArgumentNullException.ThrowIfNull(seen);
        ArgumentNullException.ThrowIfNull(jobs);
        string T(Text text) => Loc.Get(language, text);
        SideRank Line(Text label, SideLevel level, int max)
            => seen.Levels.TryGetValue(level, out var value) ? new(T(label), value, max, string.Empty) : new(T(label), null, max, T(Text.SideUnseenHint));
        return content switch
        {
            SideContent.Eureka => [Line(Text.SideElemental, SideLevel.Elemental, MostElemental)],
            SideContent.Bozja => [Line(Text.SideResistance, SideLevel.Resistance, MostResistance)],
            SideContent.Island => [Line(Text.SideSanctuary, SideLevel.Sanctuary, MostSanctuary)],
            SideContent.Occult => [Line(Text.SideKnowledge, SideLevel.Knowledge, 0), Jobs()],
            _ => [],
        };

        // Only those the character has are named (R-1644).
        SideRank Jobs()
        {
            var had = jobs.Where(j => seen.Jobs.ContainsKey(j.Id)).ToList();
            return had.Count == 0 ? new(T(Text.SideJobs), null, jobs.Count, T(Text.SideUnseenHint))
                : new(T(Text.SideJobs), had.Count, jobs.Count, string.Join("\n", had.Select(j => $"{j.Name}  {seen.Jobs[j.Id].ToString(CultureInfo.InvariantCulture)} / {j.Max.ToString(CultureInfo.InvariantCulture)}")));
        }
    }
}

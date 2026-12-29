namespace Zenith.Core.Sources;

/// <summary>One way to obtain a set (e.g. category "Event", label "Moonfire Faire (2025)").</summary>
public sealed record SetSource(string Category, string Label)
{
    /// <summary>R-706: where it is on the map, null when unknown.</summary>
    public Collectibles.QuestPlace? Place { get; init; }

    /// <summary>R-900: what <see cref="Label"/> says, one value at a time; null when the label is all there is.</summary>
    public SourceFacts? Facts { get; init; }

    /// <summary>R-1161: the last day of an event, null when it is not known or not over for good.</summary>
    public DateOnly? LastDay { get; init; }

    /// <summary>R-1334: the line of the event, 0 for none.</summary>
    public uint Event { get; init; }

    /// <summary>Without <see cref="Facts"/> nor <see cref="LastDay"/>, which only repeat the label.</summary>
    public bool Equals(SetSource? other) => other is not null && Category == other.Category && Label == other.Label && Place == other.Place;

    public override int GetHashCode() => HashCode.Combine(Category, Label, Place);
}

/// <summary>Spec R-900: the values behind a source's label; zero or null when it has none.</summary>
public sealed record SourceFacts
{
    public string? Place { get; init; }

    public int Level { get; init; }

    /// <summary>R-1369: the years of an event.</summary>
    public string? Years { get; init; }

    public int ItemLevel { get; init; }

    public int Stars { get; init; }

    public string? Book { get; init; }

    public string? Emote { get; init; }

    /// <summary>R-1213.</summary>
    public string? Condition { get; init; }

    public string? Hours { get; init; }

    /// <summary>R-1000: <see cref="Hours"/> in minutes of the Eorzean day, both included; null for any time.</summary>
    public (int From, int To)? Open { get; init; }

    /// <summary>R-2130: the names of the weathers it needs, null for any.</summary>
    public string? Weather { get; init; }

    /// <summary>R-2130: one of them is needed (Weather rows), none for any.</summary>
    public IReadOnlyList<uint> Weathers { get; init; } = [];

    /// <summary>R-2130: the weathers of the zone.</summary>
    public IReadOnlyList<Collectibles.WeatherChance> Sky { get; init; } = [];

    /// <summary>R-2131: this zone (TerritoryType row).</summary>
    public uint SkyZone { get; init; }

    public string? Type { get; init; }

    public string? Expansion { get; init; }
}

public static class SourceCategories
{
    public const string Premium = "Premium";
    public const string Event = "Event";

    /// <summary>Content that can no longer be obtained (legacy achievements, spec R-251).</summary>
    public const string Legacy = "Legacy";

    /// <summary>Implicit category of a set without metadata (R-73).</summary>
    public const string Unknown = "Unknown";

    public static StringComparer Comparer => StringComparer.OrdinalIgnoreCase;

    public static bool IsPremium(SetSource source) => Comparer.Equals(source.Category, Premium);

    public static bool IsEvent(SetSource source) => Comparer.Equals(source.Category, Event);
}

/// <summary>Sources of every set, keyed by set id.</summary>
public sealed class SourceMetadata
{
    public SourceMetadata(IReadOnlyDictionary<uint, IReadOnlyList<SetSource>> sets) => Sets = sets;

    public static SourceMetadata Empty { get; } = new(new Dictionary<uint, IReadOnlyList<SetSource>>());

    public IReadOnlyDictionary<uint, IReadOnlyList<SetSource>> Sets { get; }

    public IReadOnlyList<SetSource> For(uint setId) => Sets.GetValueOrDefault(setId) ?? [];

    /// <summary>Spec R-175: moves each key's sources to <paramref name="map"/>(key); null or 0 drops them.</summary>
    public SourceMetadata Remap(Func<uint, uint?> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var result = new Dictionary<uint, List<SetSource>>();
        foreach (var (key, sources) in Sets.OrderBy(kv => kv.Key))
        {
            if (key == 0 || map(key) is not { } target || target == 0)
            {
                continue;
            }

            if (!result.TryGetValue(target, out var list))
            {
                result[target] = list = [];
            }

            list.AddRange(sources.Where(s => !list.Contains(s)));
        }

        return new SourceMetadata(result.Where(kv => kv.Value.Count > 0).ToDictionary(kv => kv.Key, kv => (IReadOnlyList<SetSource>)kv.Value));
    }

    public bool ContentEquals(SourceMetadata other)
        => other is not null
           && Sets.Count == other.Sets.Count
           && Sets.All(kv => other.Sets.TryGetValue(kv.Key, out var o) && kv.Value.SequenceEqual(o));
}

public sealed record SourceParseResult(SourceMetadata Metadata, IReadOnlyList<string> Diagnostics);

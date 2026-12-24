using System.Text.Json;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>
/// R-500: a relic series; <see cref="Items"/> and <see cref="Achievements"/> (0 for none) hold <see cref="Jobs"/>
/// entries per stage, stage after stage. <see cref="Key"/> is the English name, also the filter category.
/// </summary>
public sealed record RelicSeries(string Key, int Expansion, int Jobs, IReadOnlyList<uint> Items, IReadOnlyList<uint> Achievements)
{
    public int Stages => Jobs <= 0 ? 0 : Items.Count / Jobs;
}

/// <summary>R-505: the stages of one job in one series, first to last.</summary>
public sealed record RelicLine(string Series, string Job, IReadOnlyList<uint> Stages)
{
    /// <summary>R-661: the piece's name, when a job has several lines in a series; else null.</summary>
    public string? Name { get; init; }
}

public sealed record RelicItem(string? Name, uint Icon, string? Job);

public sealed record RelicCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<RelicLine> Lines, IReadOnlyList<Facet> Facets);

/// <summary>Spec F47.</summary>
public static class Relics
{
    public const string JobFacet = FacetBuilder.JobFacet;

    private const string Resplendent = "Resplendent Tools";
    private static readonly JsonSerializerOptions Compact = new() { WriteIndented = false };

    /// <summary>R-500: FFXIV Collect type → key, in display order; the other types (replicas, GARO…) are left out.</summary>
    private static readonly (IReadOnlyList<string> Types, string Key)[] Known =
    [
        (["A Relic Reborn"], "Zodiac Weapons"),
        (["Anima Weapons"], "Anima Weapons"),
        (["Eureka Weapons"], "Eureka Weapons"),
        (["Resistance Weapons"], "Resistance Weapons"),
        (["Manderville Weapons"], "Manderville Weapons"),
        (["Phantom Weapons"], "Phantom Weapons"),
        (["Lucis Tools"], "Lucis Tools"),
        (["Skysteel Tools"], "Skysteel Tools"),
        ([Resplendent], Resplendent),
        (["Splendorous Tools"], "Splendorous Tools"),
        (["Cosmic Tools"], "Cosmic Tools"),

        // R-660, R-662: one type per stage.
        (["Eureka Job Armor", "Eureka Job Armor +1", "Eureka Job Armor +2", "Eureka Anemos Armor"], "Eureka Armor"),
        (["Elemental Armor", "Elemental Armor +1", "Elemental Armor +2"], "Elemental Armor"),
        (["Idealized Armor"], "Idealized Armor"),
        (["Bozjan Armor", "Augmented Bozjan Armor"], "Bozjan Armor"),
        (["Law's Order", "Augmented Law's Order"], "Law's Order Armor"),
        (["Blade's Armor"], "Blade's Armor"),
        (["Arcanaut's Armor", "Arcanaut's Armor +1", "Arcanaut's Armor +2"], "Arcanaut's Armor"),
        (["Phantom Vision", "Phantom Vision +1", "Phantom Vision +2", "Phantom Vision +3"], "Phantom Vision Armor"),
    ];

    public static IReadOnlyList<string> Keys { get; } = [.. Known.Select(k => k.Key)];

    /// <summary>R-510: a series of tools, not weapons.</summary>
    public static bool IsTool(string key) => key?.EndsWith(" Tools", StringComparison.Ordinal) == true;

    /// <summary>R-660: a series of armour.</summary>
    public static bool IsArmour(string key) => key?.EndsWith(" Armor", StringComparison.Ordinal) == true;

    public static Text? Label(string key) => key switch
    {
        "Zodiac Weapons" => Text.RelicZodiac,
        "Anima Weapons" => Text.RelicAnima,
        "Eureka Weapons" => Text.RelicEureka,
        "Resistance Weapons" => Text.RelicResistance,
        "Manderville Weapons" => Text.RelicManderville,
        "Phantom Weapons" => Text.RelicPhantom,
        "Lucis Tools" => Text.RelicLucis,
        "Skysteel Tools" => Text.RelicSkysteel,
        Resplendent => Text.RelicResplendent,
        "Splendorous Tools" => Text.RelicSplendorous,
        "Cosmic Tools" => Text.RelicCosmic,
        "Eureka Armor" => Text.RelicArmourEureka,
        "Elemental Armor" => Text.RelicArmourElemental,
        "Idealized Armor" => Text.RelicArmourIdealized,
        "Bozjan Armor" => Text.RelicArmourBozjan,
        "Law's Order Armor" => Text.RelicArmourLaw,
        "Blade's Armor" => Text.RelicArmourBlade,
        "Arcanaut's Armor" => Text.RelicArmourArcanaut,
        "Phantom Vision Armor" => Text.RelicArmourPhantom,
        _ => null,
    };

    /// <summary>R-502, R-503: every stage up to the furthest one proven, line by line.</summary>
    public static HashSet<uint> Obtained(IReadOnlyList<RelicSeries> series, Func<uint, bool> owned, Func<uint, bool> achieved)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(owned);
        ArgumentNullException.ThrowIfNull(achieved);
        var result = new HashSet<uint>();
        foreach (var s in series)
        {
            for (var job = 0; job < s.Jobs; job++)
            {
                for (var stage = s.Stages - 1; stage >= 0; stage--)
                {
                    var index = (stage * s.Jobs) + job;
                    // From the last stage down: the first one met with an achievement is the one it proves (R-503).
                    if (owned(s.Items[index]) || (s.Achievements[index] is var achievement and not 0 && achieved(achievement)))
                    {
                        for (var done = 0; done <= stage; done++)
                        {
                            result.Add(s.Items[(done * s.Jobs) + job]);
                        }

                        break;
                    }
                }
            }
        }

        return result;
    }

    public static RelicCatalog Build(IReadOnlyList<RelicSeries> series, Func<uint, RelicItem?> item, Language language)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(item);
        var rows = new List<RawCollectible>();
        var sources = new Dictionary<uint, IReadOnlyList<SetSource>>();
        var patches = new Dictionary<uint, string>();
        var lines = new List<RelicLine>();
        var jobs = new List<string>();
        var jobOf = new Dictionary<uint, IReadOnlyList<string>>();
        foreach (var (s, seriesIndex) in series.Select((s, i) => (s, i)))
        {
            for (var job = 0; job < s.Jobs; job++)
            {
                var stages = Enumerable.Range(0, s.Stages).Select(stage => s.Items[(stage * s.Jobs) + job]).ToList();
                var name = stages.Select(id => item(id)?.Job?.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n)) ?? "?";
                var kept = new List<uint>();
                foreach (var (id, stage) in stages.Select((id, i) => (id, i)))
                {
                    if (id == 0 || item(id) is not { } data || string.IsNullOrWhiteSpace(data.Name) || data.Icon == 0 || !jobOf.TryAdd(id, [name]))
                    {
                        continue;
                    }

                    kept.Add(id);
                    rows.Add(new RawCollectible(id, data.Name, data.Icon, (seriesIndex * 100000) + (job * 100) + stage + 1));
                    sources[id] = [new SetSource(s.Key, $"{name}, {Loc.Format(language, Text.RelicStage, stage + 1, s.Stages)}")];
                    patches[id] = Expansions.Patch(s.Expansion);
                }

                if (kept.Count > 0)
                {
                    lines.Add(new RelicLine(s.Key, name, kept));
                    if (!jobs.Contains(name, StringComparer.Ordinal))
                    {
                        jobs.Add(name);
                    }
                }
            }
        }

        return new RelicCatalog(rows, new SourceMetadata(sources), patches, lines,
            [new Facet(JobFacet, Text.FacetJob, [.. jobs.Select(j => new FacetOption(j, j))], jobOf)]);
    }

    /// <summary>R-500: from FFXIV Collect's relic list; throws when a series does not have whole stages.</summary>
    public static IReadOnlyList<RelicSeries> FromFfxivCollect(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var all = doc.RootElement.GetProperty("results").EnumerateArray().ToLookup(r => r.GetProperty("type").GetProperty("name").GetString());
        var result = new List<RelicSeries>();
        foreach (var (types, key) in Known)
        {
            var items = new List<uint>();
            var achievements = new List<uint>();
            var (width, expansion) = (0, 0);
            foreach (var type in types)
            {
                var entries = all[type].OrderBy(r => r.GetProperty("order").GetInt32()).ToList();
                if (entries.Count == 0)
                {
                    throw new FormatException($"No relic of type '{type}'.");
                }

                var info = entries[0].GetProperty("type");
                var jobs = info.GetProperty("jobs").GetInt32();
                if (jobs <= 0 || entries.Count % jobs != 0 || entries.Select((e, i) => e.GetProperty("order").GetInt32() == i + 1).Contains(false))
                {
                    throw new FormatException($"'{type}': {entries.Count} items do not make whole stages of {jobs} jobs.");
                }

                var pieces = IsArmour(key) ? entries.Count : jobs; // R-661: an armour type is one stage of each piece
                if (width != 0 && pieces != width)
                {
                    throw new FormatException($"'{type}': {pieces} pieces instead of {width}.");
                }

                (width, expansion) = (pieces, info.GetProperty("expansion").GetInt32() - 2);
                items.AddRange(entries.Select(e => e.GetProperty("id").GetUInt32()));
                achievements.AddRange(entries.Select(e => type != Resplendent && e.GetProperty("achievement_id") is { ValueKind: JsonValueKind.Number } a ? a.GetUInt32() : 0u));
            }

            result.Add(new RelicSeries(key, expansion, width, items, achievements));
        }

        return result;
    }

    public static string Serialize(IReadOnlyList<RelicSeries> series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["version"] = 1,
            ["series"] = series.Select(s => new Dictionary<string, object>
            {
                ["key"] = s.Key, ["expansion"] = s.Expansion, ["jobs"] = s.Jobs, ["items"] = s.Items, ["achievements"] = s.Achievements,
            }).ToList(),
        }, Compact);
    }

    /// <summary>Never throws: an invalid document or series is left out.</summary>
    public static IReadOnlyList<RelicSeries> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement is not { ValueKind: JsonValueKind.Object } root
                || !root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var v) || v != 1
                || !root.TryGetProperty("series", out var series) || series.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return [.. series.EnumerateArray().Select(ParseSeries).OfType<RelicSeries>()];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static RelicSeries? ParseSeries(JsonElement e)
    {
        static IReadOnlyList<uint>? Numbers(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var result = new List<uint>();
            foreach (var n in array.EnumerateArray())
            {
                if (n.ValueKind != JsonValueKind.Number || !n.TryGetUInt32(out var value))
                {
                    return null;
                }

                result.Add(value);
            }

            return result;
        }

        static int? Number(JsonElement e, string name)
            => e.TryGetProperty(name, out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetInt32(out var value) ? value : null;

        return e.ValueKind == JsonValueKind.Object
               && e.TryGetProperty("key", out var key) && key.ValueKind == JsonValueKind.String && key.GetString() is { Length: > 0 } name
               && Number(e, "expansion") is >= 0 and var expansion
               && Number(e, "jobs") is > 0 and var jobs
               && Numbers(e, "items") is { Count: > 0 } items && items.Count % jobs == 0
               && Numbers(e, "achievements") is { } achievements && achievements.Count == items.Count
            ? new RelicSeries(name, expansion, jobs, items, achievements)
            : null;
    }
}

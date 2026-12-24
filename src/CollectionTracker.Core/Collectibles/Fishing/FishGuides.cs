using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-732: how hard the line is pulled.</summary>
public enum FishBite
{
    Unknown,
    Weak,
    Strong,
    Legendary,
}

public enum FishHook
{
    Unknown,
    Precise,
    Powerful,
}

/// <summary>R-731: when an ocean fishing voyage reaches the spot.</summary>
[Flags]
public enum VoyageTimes
{
    None = 0,
    Day = 1,
    Sunset = 2,
    Night = 4,
    All = Day | Sunset | Night,
}

/// <summary>R-733. <see cref="SameNode"/>: all of them in one spot.</summary>
public sealed record FishBefore(uint Item, int Count, bool SameNode = false);

/// <summary>R-731 to R-733: how to catch a fish; items and weathers are rows of the game's sheets, 0 or empty when not known.</summary>
public sealed record FishGuide
{
    public uint Bait { get; init; }

    /// <summary>In the order they are caught.</summary>
    public IReadOnlyList<uint> Mooches { get; init; } = [];

    public FishBite Bite { get; init; }

    public FishHook Hook { get; init; }

    /// <summary>Minutes of the Eorzean day, the end is not included; null: any time.</summary>
    public (int From, int To)? Hours { get; init; }

    public IReadOnlyList<uint> Weather { get; init; } = [];

    public IReadOnlyList<uint> WeatherBefore { get; init; } = [];

    public IReadOnlyList<FishBefore> Before { get; init; } = [];

    /// <summary>Seconds of the intuition that <see cref="Before"/> gives.</summary>
    public int Intuition { get; init; }

    public VoyageTimes Voyage { get; init; }

    public bool Snagging { get; init; }

    /// <summary>The lure to use: a row of the actions.</summary>
    public uint Lure { get; init; }

    /// <summary>The fish to keep away with Surface Slap.</summary>
    public uint Slap { get; init; }

    /// <summary>Spearfishing: 1 small to 3 large.</summary>
    public int Size { get; init; }

    /// <summary>Spearfishing: 1 very slow to 5 very fast.</summary>
    public int Speed { get; init; }
}

/// <summary>Spec R-734: the guides by fish item.</summary>
public static partial class FishGuides
{
    public const uint AmbitiousLure = 37594; // Action
    public const uint ModestLure = 37595;
    private const int Version = 1;

    /// <summary>The source files of GatherBuddy's fish data, oldest first; a fish written twice keeps the last value of each condition.</summary>
    public static IReadOnlyDictionary<uint, FishGuide> FromGatherBuddy(IEnumerable<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var read = new SortedDictionary<uint, FishGuide>();
        foreach (var file in files)
        {
            foreach (Match fish in Entry().Matches(LineComment().Replace(file, string.Empty)))
            {
                var calls = Call().Matches(fish.Groups["calls"].Value).Select(c => (Name: c.Groups["name"].Value, Text: c.Groups["args"].Value)).ToList();
                if (!calls.Exists(c => c.Name == "Mission")) // not in the log
                {
                    var id = Number(fish.Groups["id"].Value);
                    read[id] = calls.Aggregate(read.GetValueOrDefault(id) ?? new FishGuide(), (guide, call) => With(guide, call.Name, call.Text));
                }
            }
        }

        return new SortedDictionary<uint, FishGuide>(read.ToDictionary(g => g.Key, g =>
        {
            var (bait, mooches) = Chain(read, g.Key, []);
            return g.Value with { Bait = bait, Mooches = [.. mooches.Where(m => m != g.Key).Distinct()] };
        }));
    }

    /// <summary>R-737: what each bait or fish catches directly.</summary>
    public static ILookup<uint, uint> BaitOf(IReadOnlyDictionary<uint, FishGuide> guides)
    {
        ArgumentNullException.ThrowIfNull(guides);
        return guides.Select(g => (Fish: g.Key, Bait: g.Value.Mooches.Count > 0 ? g.Value.Mooches[^1] : g.Value.Bait))
            .Where(g => g.Bait != 0 && g.Bait != g.Fish)
            .ToLookup(g => g.Bait, g => g.Fish);
    }

    public static string Serialize(IReadOnlyDictionary<uint, FishGuide> guides)
    {
        ArgumentNullException.ThrowIfNull(guides);
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            void One(string name, long value)
            {
                if (value != 0)
                {
                    json.WriteNumber(name, value);
                }
            }

            void Many(string name, IEnumerable<long> values)
            {
                var all = values.ToList();
                if (all.Count > 0)
                {
                    json.WriteStartArray(name);
                    all.ForEach(json.WriteNumberValue);
                    json.WriteEndArray();
                }
            }

            json.WriteStartObject();
            json.WriteNumber("version", Version);
            json.WriteStartObject("fish");
            foreach (var (id, fish) in guides.OrderBy(g => g.Key))
            {
                json.WriteStartObject(id.ToString(CultureInfo.InvariantCulture));
                One("bait", fish.Bait);
                Many("mooch", fish.Mooches.Select(m => (long)m));
                One("bite", (int)fish.Bite);
                One("hook", (int)fish.Hook);
                Many("hours", fish.Hours is { } hours ? [hours.From, hours.To] : []);
                Many("weather", fish.Weather.Select(w => (long)w));
                Many("previous", fish.WeatherBefore.Select(w => (long)w));
                Many("before", fish.Before.SelectMany(b => new long[] { b.Item, b.Count, b.SameNode ? 1 : 0 }));
                One("intuition", fish.Intuition);
                One("voyage", (int)fish.Voyage);
                One("snag", fish.Snagging ? 1 : 0);
                One("lure", fish.Lure);
                One("slap", fish.Slap);
                One("size", fish.Size);
                One("speed", fish.Speed);
                json.WriteEndObject();
            }

            json.WriteEndObject();
            json.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Empty when the file cannot be read.</summary>
    public static IReadOnlyDictionary<uint, FishGuide> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<uint, FishGuide>();
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("version").GetInt32() != Version
                ? new Dictionary<uint, FishGuide>()
                : doc.RootElement.GetProperty("fish").EnumerateObject().ToDictionary(f => Number(f.Name), f => Read(f.Value));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or ArgumentException)
        {
            return new Dictionary<uint, FishGuide>();
        }
    }

    private static FishGuide Read(JsonElement fish)
    {
        int One(string name) => fish.TryGetProperty(name, out var value) ? value.GetInt32() : 0;
        List<int> Many(string name) => fish.TryGetProperty(name, out var values) ? [.. values.EnumerateArray().Select(v => v.GetInt32())] : [];
        var hours = Many("hours");
        if (hours.Count is not (0 or 2))
        {
            throw new FormatException("hours");
        }

        return new FishGuide
        {
            Bait = (uint)One("bait"),
            Mooches = [.. Many("mooch").Select(m => (uint)m)],
            Bite = (FishBite)One("bite"),
            Hook = (FishHook)One("hook"),
            Hours = hours.Count == 0 ? null : (hours[0], hours[1]),
            Weather = [.. Many("weather").Select(w => (uint)w)],
            WeatherBefore = [.. Many("previous").Select(w => (uint)w)],
            Before = [.. Many("before").Chunk(3).Select(b => b.Length == 3 ? new FishBefore((uint)b[0], b[1], b[2] != 0) : throw new FormatException("before"))],
            Intuition = One("intuition"),
            Voyage = (VoyageTimes)One("voyage"),
            Snagging = One("snag") != 0,
            Lure = (uint)One("lure"),
            Slap = (uint)One("slap"),
            Size = One("size"),
            Speed = One("speed"),
        };
    }

    /// <summary>What to use first, then each fish to put back in the water.</summary>
    private static (uint Bait, IReadOnlyList<uint> Mooches) Chain(SortedDictionary<uint, FishGuide> all, uint id, HashSet<uint> seen)
    {
        if (!seen.Add(id) || !all.TryGetValue(id, out var fish))
        {
            return (0, []);
        }

        var (bait, mooches) = fish.Mooches.Count == 0 && all.ContainsKey(fish.Bait) ? (0u, [fish.Bait]) : (fish.Bait, fish.Mooches);
        if (bait != 0 || mooches.Count == 0)
        {
            return (bait, mooches);
        }

        var before = Chain(all, mooches[^1], seen);
        return before.Bait == 0 ? (0, mooches) : (before.Bait, [.. before.Mooches, mooches[^1]]);
    }

    private static FishGuide With(FishGuide fish, string call, string text)
    {
        var numbers = Digits().Matches(text).Select(m => Number(m.Value)).ToList();
        bool Has(string word) => text.EndsWith(word, StringComparison.Ordinal);
        switch (call)
        {
            case "Bait" when numbers.Count == 1:
                return fish with { Bait = numbers[0] };
            case "Mooch" when numbers.Count == 1:
                return fish with { Mooches = numbers };
            case "Mooch" when numbers.Count > 1:
                return fish with { Bait = numbers[0], Mooches = [.. numbers.Skip(1)] };
            case "Bite":
                var hook = text.Contains("HookSet.Precise", StringComparison.Ordinal) ? FishHook.Precise : text.Contains("HookSet.Powerful", StringComparison.Ordinal) ? FishHook.Powerful : fish.Hook;
                return fish with { Hook = hook, Bite = Has("BiteType.Weak") ? FishBite.Weak : Has("BiteType.Strong") ? FishBite.Strong : Has("BiteType.Legendary") ? FishBite.Legendary : fish.Bite };
            case "Time" when numbers.Count == 2:
                return fish with { Hours = ((int)numbers[0], (int)numbers[1]) };
            case "Weather":
                return fish with { Weather = numbers };
            case "Transition":
                return fish with { WeatherBefore = numbers };
            case "Predators" when numbers.Count > 2:
                return fish with { Intuition = (int)numbers[0], Before = [.. numbers.Skip(1).Chunk(2).Where(p => p.Length == 2 && p[1] > 0).Select(p => new FishBefore(p[0], (int)p[1]))] };
            case "Comment" when Has(" in one node.\""): // "Catch 2 A and 3 B in one node."
                return fish with { Before = [.. fish.Before.Select(b => b with { SameNode = numbers.Contains((uint)b.Count) })] };
            case "Ocean":
                return fish with
                {
                    Voyage = text.Contains("OceanTime.Always", StringComparison.Ordinal) ? VoyageTimes.All
                        : (text.Contains("OceanTime.Day", StringComparison.Ordinal) ? VoyageTimes.Day : VoyageTimes.None)
                          | (text.Contains("OceanTime.Sunset", StringComparison.Ordinal) ? VoyageTimes.Sunset : VoyageTimes.None)
                          | (text.Contains("OceanTime.Night", StringComparison.Ordinal) ? VoyageTimes.Night : VoyageTimes.None),
                };
            case "Snag":
                return fish with { Snagging = Has("Snagging.Required") };
            case "Lure":
                return fish with { Lure = Has("Lure.Ambitious") ? AmbitiousLure : Has("Lure.Modest") ? ModestLure : 0 };
            case "Slap" when numbers.Count == 1:
                return fish with { Slap = numbers[0] };
            case "Spear":
                return fish with
                {
                    Size = text.Contains("SpearfishSize.Small", StringComparison.Ordinal) ? 1 : text.Contains("SpearfishSize.Average", StringComparison.Ordinal) ? 2 : text.Contains("SpearfishSize.Large", StringComparison.Ordinal) ? 3 : 0,
                    Speed = Pace().Match(text).Groups[1].Value switch
                    {
                        "SuperSlow" or "ExtremelySlow" or "VerySlow" => 1,
                        "Slow" => 2,
                        "Average" => 3,
                        "Fast" => 4,
                        "VeryFast" or "ExtremelyFast" or "SuperFast" or "HyperFast" or "LynFast" => 5,
                        _ => 0,
                    },
                };
            default:
                return fish;
        }
    }

    private static uint Number(string text) => uint.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);

    [GeneratedRegex("//[^\\r\\n]*", RegexOptions.CultureInvariant)]
    private static partial Regex LineComment();

    [GeneratedRegex(@"\bdata\.Apply\s*\(\s*(?<id>[0-9]+)\s*,[^)]*\)(?<calls>[^;]*);", RegexOptions.CultureInvariant)]
    private static partial Regex Entry();

    [GeneratedRegex(@"\.(?<name>[A-Z][A-Za-z]*)\s*\((?<args>(?:[^()]|\([^()]*\))*)\)", RegexOptions.CultureInvariant)]
    private static partial Regex Call();

    [GeneratedRegex(@"\b[0-9]+\b", RegexOptions.CultureInvariant)]
    private static partial Regex Digits();

    [GeneratedRegex(@"SpearfishSpeed\.([A-Za-z]+)", RegexOptions.CultureInvariant)]
    private static partial Regex Pace();
}

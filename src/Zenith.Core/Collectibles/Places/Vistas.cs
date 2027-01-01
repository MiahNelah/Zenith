using System.Globalization;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

/// <summary>R-465: a sightseeing log entry (Adventure row), in sheet order.</summary>
public sealed record VistaRow(uint Id, string? Name, uint Icon, string? Place, string? Region, string? Emote, int MinTime, int MaxTime, int? Expansion)
{
    /// <summary>R-1880: the loading screen of its zone, 0 for none.</summary>
    public uint Picture { get; init; }

    /// <summary>R-2130: one of these is needed (Weather rows), none for any.</summary>
    public IReadOnlyList<uint> Weathers { get; init; } = [];

    /// <summary>R-2130: their names, null for any.</summary>
    public string? Weather { get; init; }

    /// <summary>R-2130: the weathers of its zone.</summary>
    public IReadOnlyList<WeatherChance> Sky { get; init; } = [];

    /// <summary>R-2131: this zone (TerritoryType row).</summary>
    public uint SkyZone { get; init; }

    /// <summary>R-1883: what it gives once, 0 for nothing.</summary>
    public int Experience { get; init; }
}

/// <summary>R-1880: the vistas of one place, in sheet order. <see cref="Id"/>: that of the first one.</summary>
public sealed record VistaZone(uint Id, string? Name, string? Region, int? Expansion, uint Picture, IReadOnlyList<VistaRow> Vistas);

/// <summary>R-465: rows, sources and expansions (as patches) of the sightseeing log tab.</summary>
public sealed record VistaCatalog(IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches)
{
    /// <summary>R-531: by region (the filter by source already covers it).</summary>
    public IReadOnlyList<Facet> Facets { get; init; } = [];

    /// <summary>R-1880: by expansion, then in the order of the sheet.</summary>
    public IReadOnlyList<VistaZone> Zones { get; init; } = [];

    /// <summary>R-2490: the vistas of A Realm Reborn that open its other ones, in sheet order.</summary>
    public IReadOnlyList<uint> First { get; init; } = [];

    /// <summary>R-2490: the other ones.</summary>
    public IReadOnlySet<uint> Second { get; init; } = new HashSet<uint>();

    /// <summary>R-2490: null for a vista that waits for no other.</summary>
    /// <param name="part">What the game opened (<see cref="Vistas.SecondPart"/>), null when it is not read.</param>
    /// <param name="seen">By vista, null when nothing is known.</param>
    public VistaGate? GateOf(uint vista, int? part, Func<uint, bool>? seen)
        => !Second.Contains(vista) ? null
            : seen is null ? new VistaGate(null, 0, First.Count)
            : new VistaGate(part >= Vistas.SecondPart || Second.Any(seen) ? true : part is null ? null : false, First.Count(seen), First.Count);
}

/// <summary>R-2490: what opens the second part of A Realm Reborn. <see cref="Open"/>: null when it is not known.</summary>
/// <param name="Done">How many of the first vistas are seen.</param>
public sealed record VistaGate(bool? Open, int Done, int Total)
{
    public bool Locked => Open == false;

    /// <summary>R-2491: only the person who opens it is left.</summary>
    public bool Ready => Locked && Done >= Total;

    /// <param name="person">Who opens it.</param>
    public string Told(string person, Language language)
        => Ready ? Loc.Format(language, Text.VistaTalk, person)
            : Open is null ? Loc.Format(language, Text.VistaFirst, Total)
            : $"{Loc.Format(language, Text.VistaFirst, Total)}, {Done} / {Total}";
}

/// <summary>Spec F43, sightseeing log.</summary>
public static class Vistas
{
    private const int PerExpansion = 1000;

    private const int FirstOnes = 20; // R-2490: of A Realm Reborn

    /// <summary>R-2490: the state of the log in the game: 0 without it, 1 for the first vistas of A Realm Reborn, 2 for all of them.</summary>
    public const int SecondPart = 2;

    /// <summary>R-465: the order is expansion × 1000 + rank; rows keep the sheet order within an expansion.</summary>
    public static VistaCatalog Build(IEnumerable<VistaRow> rows, Language language)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var result = new List<RawCollectible>();
        var sources = new Dictionary<uint, IReadOnlyList<SetSource>>();
        var patches = new Dictionary<uint, string>();
        var kept = new List<VistaRow>();
        var ranks = new Dictionary<int, int>();
        foreach (var vista in rows)
        {
            if (vista.Id == 0 || sources.ContainsKey(vista.Id))
            {
                continue;
            }

            kept.Add(vista);
            var expansion = Math.Max(0, vista.Expansion ?? 0);
            var rank = ranks[expansion] = ranks.GetValueOrDefault(expansion) + 1;
            result.Add(new RawCollectible(vista.Id, vista.Name, vista.Icon, (expansion * PerExpansion) + rank));
            var region = string.IsNullOrWhiteSpace(vista.Region) ? SourceCategories.Unknown : vista.Region.Trim();
            var parts = new[] { vista.Place, vista.Emote, TimeWindow(vista.MinTime, vista.MaxTime), vista.Weather }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim());
            sources[vista.Id] = [new SetSource(region, string.Join(", ", parts)) { Facts = new SourceFacts { Place = vista.Place?.Trim(), Emote = vista.Emote?.Trim(), Hours = TimeWindow(vista.MinTime, vista.MaxTime), Open = Minutes(vista.MinTime, vista.MaxTime), Weather = vista.Weather, Weathers = vista.Weathers, Sky = vista.Sky, SkyZone = vista.SkyZone } }];
            if (vista.Expansion is { } known && known >= 0)
            {
                patches[vista.Id] = $"{(known + 2).ToString(CultureInfo.InvariantCulture)}.0";
            }
        }

        _ = language;
        var oldest = kept.Where(v => v.Expansion == 0).Select(v => v.Id).ToList();
        return new VistaCatalog(result, new SourceMetadata(sources), patches)
        {
            First = [.. oldest.Take(FirstOnes)],
            Second = oldest.Skip(FirstOnes).ToHashSet(),
            Facets = [FacetBuilder.Region([.. kept.Select(v => (v.Id, v.Region, v.Expansion))]) with { GroupOnly = true }],
            Zones =
            [
                .. kept.Where(v => !string.IsNullOrWhiteSpace(v.Name) && v.Icon != 0).GroupBy(v => (Expansion: Math.Max(0, v.Expansion ?? 0), Place: v.Place?.Trim() ?? string.Empty)).OrderBy(z => z.Key.Expansion)
                    .Select(z => new VistaZone(z.First().Id, z.Key.Place.Length > 0 ? z.Key.Place : z.First().Region?.Trim(), z.First().Region?.Trim(), z.First().Expansion, z.First().Picture, [.. z])),
            ],
        };
    }

    /// <summary>R-1883: from the ParamGrow row of its lowest level. The share is not in the game's files: it gives the five amounts that the community noted.</summary>
    public static int Experience(int level, int scaledQuest, int questModifier) => level <= 0 ? 0 : scaledQuest * questModifier * 3 / 4;

    /// <summary>R-465: the rank within the expansion, on three digits.</summary>
    public static string Number(int order) => (order % PerExpansion).ToString("000", CultureInfo.InvariantCulture);

    private static (int From, int To)? Minutes(int min, int max) => TimeWindow(min, max) is null ? null : (((min / 100) * 60) + (min % 100), ((max / 100) * 60) + (max % 100));

    /// <summary>R-2130: "AdventureId,Weathers", the Weather rows with a space between them.</summary>
    public static IReadOnlyDictionary<uint, IReadOnlyList<uint>> ParseWeathers(string csv)
    {
        ArgumentNullException.ThrowIfNull(csv);
        var read = new Dictionary<uint, IReadOnlyList<uint>>();
        foreach (var line in csv.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Split(',') is [var id, var weathers] && uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var vista))
            {
                read[vista] = [.. weathers.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => uint.Parse(w, NumberStyles.None, CultureInfo.InvariantCulture))];
            }
        }

        return read;
    }

    /// <summary>R-2130: the hours and the weather together.</summary>
    /// <param name="seen">R-2131: what the game shows, before the forecast.</param>
    public static bool IsOpen(IReadOnlyList<SetSource> sources, DateTimeOffset now, SeenWeather? seen = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return sources.Any(s => IsOpen([s], EorzeaClock.Minute(now)) && (s.Facts!.Weathers.Count == 0 || s.Facts.Weathers.Contains(seen?.In(s.Facts.SkyZone, now) ?? EorzeaWeather.At(s.Facts.Sky, now))));
    }

    /// <summary>R-2130: soon when both will be there at the same time.</summary>
    /// <param name="notice">In minutes on Earth.</param>
    /// <param name="seen">See <see cref="IsOpen(IReadOnlyList{SetSource}, DateTimeOffset, SeenWeather)"/>.</param>
    public static HoursState StateOf(IReadOnlyList<SetSource> sources, DateTimeOffset now, double notice, SeenWeather? seen = null)
    {
        const int Step = 30; // seconds
        if (IsOpen(sources, now, seen))
        {
            return HoursState.Open;
        }

        for (var after = Step; after < notice * 60; after += Step)
        {
            if (IsOpen(sources, now.AddSeconds(after), seen))
            {
                return HoursState.Soon;
            }
        }

        return HoursState.Closed;
    }

    /// <summary>R-2130: the weather alone.</summary>
    public static HoursState WeatherOf(IReadOnlyList<SetSource> sources, DateTimeOffset now, double notice, SeenWeather? seen = null)
        => EorzeaWeather.Best(sources.Select(s => s.Facts is { Weathers.Count: > 0 } facts ? EorzeaWeather.StateAt(facts.Sky, facts.Weathers, now, notice, shown: seen?.In(facts.SkyZone, now)) : HoursState.Closed));

    /// <summary>R-2132: the hours, the weather, or both, that are not there yet; null when all is.</summary>
    public static string? Awaited(IReadOnlyList<SetSource> sources, DateTimeOffset now, SeenWeather? seen = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.FirstOrDefault(s => s.Facts is not null)?.Facts is not { } facts)
        {
            return null;
        }

        var hours = facts.Open is null || IsOpen(sources, EorzeaClock.Minute(now)) ? null : facts.Hours;
        var weather = facts.Weathers.Count == 0 || WeatherOf(sources, now, 0, seen) == HoursState.Open ? null : facts.Weather;
        return (hours, weather) is (null, null) ? null : string.Join(", ", new[] { hours, weather }.OfType<string>());
    }

    /// <summary>R-1211: the hours alone, the end is included.</summary>
    public static HoursState StateOf(IReadOnlyList<SetSource> sources, int minute, double notice)
        => IsOpen(sources, minute) ? HoursState.Open
            : EorzeaWeather.Best(sources.Select(s => s.Facts?.Open is var (from, to) ? EorzeaClock.StateAt(minute, from, to + 1, notice) : HoursState.Closed));

    /// <summary>R-1000: an end before the start is on the next day.</summary>
    public static bool IsOpen(IReadOnlyList<SetSource> sources, int minute)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return sources.Any(s => s.Facts?.Open is var (from, to) && (from <= to ? minute >= from && minute <= to : minute >= from || minute <= to));
    }

    /// <summary>R-465: Eorzea hours "8:00–11:59"; null for 0–0 or an invalid hour.</summary>
    public static string? TimeWindow(int min, int max)
    {
        static bool Valid(int t) => t >= 0 && t / 100 < 24 && t % 100 < 60;
        static string Hour(int t) => $"{(t / 100).ToString(CultureInfo.InvariantCulture)}:{(t % 100).ToString("00", CultureInfo.InvariantCulture)}";
        return (min == 0 && max == 0) || !Valid(min) || !Valid(max) ? null : $"{Hour(min)}–{Hour(max)}";
    }
}

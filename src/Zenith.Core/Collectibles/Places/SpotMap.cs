using Zenith.Core.Localization;

namespace Zenith.Core.Collectibles;

/// <summary>R-1230: something to show on a map. <see cref="Icon"/>: 0 for the coffer of a treasure map.</summary>
public sealed record MapSpot(QuestPlace? Place, string Name, uint Icon = 0)
{
    /// <summary>Its page: what is hidden there is hidden here.</summary>
    public InfoTarget? Inside { get; init; }

    public uint Quest { get; init; }
}

/// <summary>R-2340: an aetheryte of a map.</summary>
public sealed record MapAetheryte(uint Id, string Name, QuestPlace Place);

/// <summary>R-2350: a circle around <see cref="Place"/>, only to be seen. <see cref="Icon"/>: that of its marks.</summary>
public sealed record SpotArea(QuestPlace Place, uint Icon);

/// <summary>A mark: one spot, or several that are close.</summary>
public sealed record SpotMark(QuestPlace Place, IReadOnlyList<string> Names, uint Icon)
{
    /// <summary>R-2370: those of its spots, each once.</summary>
    public IReadOnlyList<SpotPage> Pages { get; init; } = [];
}

/// <summary>R-2370: where a spot leads: to a quest, 0 for none, else to a page.</summary>
public sealed record SpotPage(string Name, InfoTarget? Inside, uint Quest);

/// <summary>Spec F121: the maps of the pages.</summary>
public static class SpotMap
{
    public const uint Monster = 60401;
    public const uint Merchant = 60412;
    public const uint Person = 60403; // R-1422

    /// <summary>R-1422: a place that is neither someone nor something known: the flag of the game.</summary>
    public const uint Spot = 60561;
    public const uint Fishing = 60465;
    public const uint Fate = 60501;
    public const uint Quest = 71221;
    public const uint Current = 60033;

    public const uint Aetheryte = 60453; // R-2340

    /// <summary>R-1406: what is there is obtained.</summary>
    public const uint Done = 60081;

    /// <summary>R-1233: the marks of a zone at most.</summary>
    public const int Most = 40;

    private const int MostNames = 8;

    /// <summary>R-1230: a line each, with its name and its coordinates.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(string title, IEnumerable<MapSpot> spots, Language language)
    {
        ArgumentNullException.ThrowIfNull(spots);
        return
        [
            new QuestInfoRow(title) { IsHeader = true },
            .. spots.Where(s => s.Place is { Map: not 0 }).Select(s => new QuestInfoRow(s.Name.Trim(), TreasureMaps.Coordinates(s.Place!, language)) { Place = s.Place, Icon = s.Icon, Inside = s.Inside, Quest = s.Quest }),
        ];
    }

    /// <summary>R-1191, R-1233: the zones of the lines of a page; one whose place is hidden is not there.</summary>
    public static IReadOnlyList<SpotZone> Zones(IEnumerable<QuestInfoRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return
        [
            .. rows.Where(r => !r.IsHeader && r.Place is { Map: not 0 }).GroupBy(r => r.Place!.Map)
                .Select(g => (g.First().Place!.Zone, Map: g.Key, All: Together([.. g.Select(r => new SpotMark(r.Place!, r.Label.Trim() is { Length: > 0 } name ? [name] : [], r.Icon) { Pages = r.Quest != 0 || r.Inside is not null ? [new SpotPage(r.Label.Trim(), r.Inside, r.Quest)] : [] })], 0)))
                .Select(z => new SpotZone(z.Zone?.Trim() ?? string.Empty, z.Map, Marks(z.All)) { All = z.All }),
        ];
    }

    /// <summary>R-1252: the marks of a part of the map: from closer, those that were together come apart.</summary>
    public static IReadOnlyList<SpotMark> Seen(SpotZone zone, MapView view)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(view);
        return view.Zoom <= 1 ? zone.Spots : Marks([.. zone.All.Where(s => view.Shows(s.Place))]);
    }

    /// <summary>R-2351 to R-2353: the extent of the fishing holes and of the FATEs, and where a monster has several spots close to each other.</summary>
    public static IReadOnlyList<SpotArea> Areas(SpotZone zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        return
        [
            .. zone.All.Where(s => s.Place.Radius > 0).Select(s => new SpotArea(s.Place, s.Icon)),
            .. zone.All.Where(s => s.Icon == Monster && s.Place.Radius <= 0).GroupBy(s => string.Join('\n', s.Names), StringComparer.Ordinal).SelectMany(g => Packs([.. g.Select(s => s.Place)])).Select(p => new SpotArea(p, Monster)),
        ];
    }

    /// <summary>R-2353: the spots that follow each other from close enough, in one circle; a lone spot has no known extent.</summary>
    private static IEnumerable<QuestPlace> Packs(List<QuestPlace> left)
    {
        const float Near = 60f; // of the next one
        const float Margin = 15f;
        static float Far(QuestPlace a, float x, float z) => MathF.Sqrt(((a.X - x) * (a.X - x)) + ((a.Z - z) * (a.Z - z)));
        while (left.Count > 0)
        {
            List<QuestPlace> pack = [left[^1]];
            left.RemoveAt(left.Count - 1);
            for (var i = 0; i < pack.Count; i++)
            {
                var from = pack[i];
                pack.AddRange(left.Where(p => Far(p, from.X, from.Z) <= Near));
                left.RemoveAll(p => Far(p, from.X, from.Z) <= Near);
            }

            if (pack.Count > 1)
            {
                var (x, z) = ((pack.Min(p => p.X) + pack.Max(p => p.X)) / 2f, (pack.Min(p => p.Z) + pack.Max(p => p.Z)) / 2f);
                yield return pack[0] with { X = x, Z = z, Radius = pack.Max(p => Far(p, x, z)) + Margin };
            }
        }
    }

    /// <summary>R-1233: the closest ones together, no more than needed.</summary>
    private static List<SpotMark> Marks(IReadOnlyList<SpotMark> spots)
    {
        const double Step = 0.005; // of the side of the map
        var marks = Together(spots, 0);
        for (var near = Step; marks.Count > Most && near < 0.5; near += Step)
        {
            marks = Together(marks, near);
        }

        return marks.Count > Most ? marks[..Most] : marks;
    }

    private static List<SpotMark> Together(IReadOnlyList<SpotMark> spots, double near)
    {
        var kept = new List<SpotMark>();
        foreach (var spot in spots)
        {
            var (x, y) = spot.Place.Share;
            var same = kept.FindIndex(k => k.Icon == spot.Icon && k.Place.Share is var (a, b) && Math.Abs(a - x) <= near && Math.Abs(b - y) <= near);
            if (same < 0)
            {
                kept.Add(spot);
            }
            else
            {
                if (spot.Names.Except(kept[same].Names, StringComparer.Ordinal).Any())
                {
                    kept[same] = kept[same] with { Names = [.. kept[same].Names.Union(spot.Names, StringComparer.Ordinal)] };
                }

                if (spot.Pages.Count > 0)
                {
                    kept[same] = kept[same] with { Pages = [.. kept[same].Pages.Concat(spot.Pages).DistinctBy(p => (p.Quest, p.Quest != 0 ? null : p.Inside))] };
                }
            }
        }

        return kept;
    }

    /// <summary>R-2341, R-2342: what an aetheryte says.</summary>
    /// <param name="fare">null when the player cannot go there.</param>
    public static string Describe(MapAetheryte aetheryte, uint? fare, Language language)
    {
        ArgumentNullException.ThrowIfNull(aetheryte);
        var way = fare switch
        {
            null => Loc.Get(language, Text.AetheryteClosed),
            0 => Loc.Get(language, Text.AetheryteFree),
            { } gil => string.Format(System.Globalization.CultureInfo.InvariantCulture, Loc.Get(language, Text.AetheryteClick), QuestInfo.Number((int)gil, language)),
        };
        return $"{aetheryte.Name}\n{way}\n{Loc.Get(language, Text.SpotShare)}";
    }

    /// <summary>What the mark says: its names, then where it is.</summary>
    public static string Describe(SpotMark mark, Language language)
    {
        ArgumentNullException.ThrowIfNull(mark);
        return string.Join('\n', [.. mark.Names.Take(MostNames), .. mark.Names.Count > MostNames ? new[] { $"… (+{mark.Names.Count - MostNames})" } : [], TreasureMaps.Coordinates(mark.Place, language)]);
    }
}

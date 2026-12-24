using System.Globalization;
using System.Text.Json;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-692: where a monster is found: a TerritoryType row and map coordinates.</summary>
public sealed record MonsterPlace(uint Territory, double X, double Y);

/// <summary>
/// Spec R-690: what the game's sheets do not say about items, from LuminaSupplemental.
/// <see cref="Containers"/>, <see cref="Garden"/>: item → what it gives; <see cref="Drops"/>: item → monsters (BNpcName rows);
/// <see cref="Monsters"/>: their places; <see cref="Fates"/>: FATE → items; <see cref="Store"/>: sold online; <see cref="Retired"/>: no longer obtainable.
/// </summary>
public sealed record Supplement
{
    private static readonly IReadOnlyDictionary<uint, IReadOnlyList<uint>> Nothing = new Dictionary<uint, IReadOnlyList<uint>>();

    public static readonly Supplement Empty = new();

    public IReadOnlyDictionary<uint, IReadOnlyList<uint>> Containers { get; init; } = Nothing;

    /// <summary>R-1232: where a monster is seen in a zone, when it is in several places; the first is that of <see cref="Monsters"/>.</summary>
    public IReadOnlyDictionary<(uint Monster, uint Territory), IReadOnlyList<(double X, double Y)>> Spawns { get; init; } = new Dictionary<(uint, uint), IReadOnlyList<(double, double)>>();

    public IReadOnlyDictionary<uint, IReadOnlyList<uint>> Garden { get; init; } = Nothing;

    public IReadOnlyDictionary<uint, IReadOnlyList<uint>> Drops { get; init; } = Nothing;

    public IReadOnlyDictionary<uint, IReadOnlyList<MonsterPlace>> Monsters { get; init; } = new Dictionary<uint, IReadOnlyList<MonsterPlace>>();

    public IReadOnlyDictionary<uint, IReadOnlyList<uint>> Fates { get; init; } = Nothing;

    /// <summary>R-1080: a person → the shops that no sheet gives.</summary>
    public IReadOnlyDictionary<uint, IReadOnlyList<uint>> Shops { get; init; } = Nothing;

    public IReadOnlySet<uint> Store { get; init; } = new HashSet<uint>();

    public IReadOnlySet<uint> Retired { get; init; } = new HashSet<uint>();

    /// <summary>The CSV files of LuminaSupplemental.</summary>
    public static Supplement FromCsv(string itemSupplement, string mobDrop, string mobSpawn, string fateItem, string storeItem, string unobtainable, string? npcShop = null)
    {
        const uint GardenKind = 4;
        const uint FirstContainer = 6; // card packs, coffers, deep dungeons, field operations…
        const uint LastKind = 100;
        var given = SupplementalCsv.Read(itemSupplement, "SourceItemId", "ItemId", "ItemSupplementSource");
        var drops = SupplementalCsv.Read(mobDrop, "ItemId", "BNpcNameId");
        return new Supplement
        {
            Containers = Group(given.Where(g => g[2] is 3 or (>= FirstContainer and < LastKind))),
            Garden = Group(given.Where(g => g[2] == GardenKind)),
            Drops = Group(drops),
            Monsters = SupplementalCsv.Cells(mobSpawn, "BNpcNameId", "TerritoryTypeId", "Position")
                .Select(PlaceOf).Where(p => p.Name != 0 && p.Territory != 0) // R-803
                .GroupBy(p => p.Name).OrderBy(g => g.Key)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<MonsterPlace>)[.. g.GroupBy(p => p.Territory).OrderByDescending(t => t.Count()).ThenBy(t => t.Key).Select(t => Middle(t.Key, [.. t.Select(p => (p.X, p.Y))]))]),
            Spawns = SupplementalCsv.Cells(mobSpawn, "BNpcNameId", "TerritoryTypeId", "Position").Select(PlaceOf).Where(p => p.Name != 0 && p.Territory != 0)
                .GroupBy(p => (p.Name, p.Territory)).Select(g => (g.Key, Spots: Spread(Middle(g.Key.Territory, [.. g.Select(p => (p.X, p.Y))]), g.Select(p => (Math.Round(p.X, 1), Math.Round(p.Y, 1))))))
                .Where(g => g.Spots.Count > 1).ToDictionary(g => g.Key, g => (IReadOnlyList<(double, double)>)g.Spots),
            Fates = Group(SupplementalCsv.Read(fateItem, "FateId", "ItemId")),
            Shops = npcShop is null ? Nothing : Group(SupplementalCsv.Read(npcShop, "ENpcResidentId", "ShopId")),
            Store = SupplementalCsv.Read(storeItem, "ItemId").Select(r => r[0]).Where(i => i != 0).ToHashSet(),
            Retired = SupplementalCsv.Read(unobtainable, "ItemId").Select(r => r[0]).Where(i => i != 0).ToHashSet(),
        };
    }

    /// <summary>R-1155: more containers, in the format of ItemSupplement.csv; null or another format changes nothing.</summary>
    public Supplement Adding(string? itemSupplement)
    {
        try
        {
            var more = SupplementalCsv.Cells(itemSupplement ?? string.Empty, "SourceItemId", "ItemId")
                .Select(c => c.Select(t => uint.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0).ToArray());
            return this with { Containers = Group(Containers.SelectMany(c => c.Value.Select(i => new[] { c.Key, i })).Concat(more)) };
        }
        catch (FormatException)
        {
            return this;
        }
    }

    private static Dictionary<uint, IReadOnlyList<uint>> Group(IEnumerable<uint[]> pairs)
        => pairs.Where(p => p[0] != 0 && p[1] != 0).GroupBy(p => p[0]).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => (IReadOnlyList<uint>)[.. g.Select(p => p[1]).Distinct().Order()]);

    private static (uint Name, uint Territory, double X, double Y) PlaceOf(string[] cells)
    {
        var at = cells[2].Split(';');
        return uint.TryParse(cells[0], NumberStyles.None, CultureInfo.InvariantCulture, out var name)
               && uint.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out var territory)
               && at.Length >= 2
               && double.TryParse(at[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
               && double.TryParse(at[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
               && double.IsFinite(x) && double.IsFinite(y)
            ? (name, territory, x, y)
            : default;
    }

    /// <summary>A real spawn, the nearest to the middle: the middle itself may be in a wall.</summary>
    private static MonsterPlace Middle(uint territory, List<(double X, double Y)> spawns)
    {
        var (x, y) = (spawns.Average(s => s.X), spawns.Average(s => s.Y));
        var best = spawns.MinBy(s => ((s.X - x) * (s.X - x)) + ((s.Y - y) * (s.Y - y)));
        return new MonsterPlace(territory, Math.Round(best.X, 1), Math.Round(best.Y, 1));
    }

    /// <summary>R-1232: the spawns that are far enough from one another, <see cref="MostSpawns"/> at most.</summary>
    private static List<(double X, double Y)> Spread(MonsterPlace middle, IEnumerable<(double X, double Y)> spawns)
    {
        var all = spawns.Prepend((middle.X, middle.Y)).Distinct().ToList();
        for (var near = 1d; ; near += 0.5) // in coordinates
        {
            var kept = new List<(double X, double Y)>();
            foreach (var spot in all)
            {
                if (!kept.Exists(k => Math.Abs(k.X - spot.Item1) < near && Math.Abs(k.Y - spot.Item2) < near))
                {
                    kept.Add(spot);
                }
            }

            if (kept.Count <= MostSpawns)
            {
                return kept;
            }
        }
    }

    private const int MostSpawns = 24;

    public string Serialize()
    {
        static SortedDictionary<uint, IReadOnlyList<uint>> Sorted(IReadOnlyDictionary<uint, IReadOnlyList<uint>> map) => new(map.ToDictionary(m => m.Key, m => m.Value));
        return JsonSerializer.Serialize(new
        {
            version = 1,
            containers = Sorted(Containers),
            garden = Sorted(Garden),
            drops = Sorted(Drops),
            monsters = new SortedDictionary<uint, IEnumerable<double[]>>(Monsters.ToDictionary(m => m.Key, m => m.Value.Select(p => (double[])[p.Territory, p.X, p.Y, .. Spawns.GetValueOrDefault((m.Key, p.Territory))?.Skip(1).SelectMany(s => new[] { s.X, s.Y }) ?? []]))),
            fates = Sorted(Fates),
            store = Store.Order(),
            retired = Retired.Order(),
            shops = Sorted(Shops),
        });
    }

    /// <summary>Never throws: an invalid document gives nothing.</summary>
    public static Supplement Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        static uint Key(JsonProperty p) => uint.Parse(p.Name, NumberStyles.None, CultureInfo.InvariantCulture);
        static IReadOnlyList<uint> Numbers(JsonElement e) => [.. e.EnumerateArray().Select(n => n.GetUInt32())];
        static Dictionary<uint, IReadOnlyList<uint>> Map(JsonElement e) => e.EnumerateObject().ToDictionary(Key, p => Numbers(p.Value));
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return root.GetProperty("version").GetInt32() != 1 ? Empty : new Supplement
            {
                Containers = Map(root.GetProperty("containers")),
                Garden = Map(root.GetProperty("garden")),
                Drops = Map(root.GetProperty("drops")),
                Monsters = root.GetProperty("monsters").EnumerateObject()
                    .ToDictionary(Key, p => (IReadOnlyList<MonsterPlace>)[.. p.Value.EnumerateArray().Select(m => new MonsterPlace(m[0].GetUInt32(), m[1].GetDouble(), m[2].GetDouble()))]),
                Spawns = root.GetProperty("monsters").EnumerateObject().SelectMany(p => p.Value.EnumerateArray().Where(m => m.GetArrayLength() > 4).Select(m => (Monster: Key(p), At: m)))
                    .DistinctBy(m => (m.Monster, m.At[0].GetUInt32()))
                    .ToDictionary(m => (m.Monster, m.At[0].GetUInt32()), m => (IReadOnlyList<(double, double)>)[.. Enumerable.Range(0, (m.At.GetArrayLength() - 1) / 2).Select(i => (m.At[(2 * i) + 1].GetDouble(), m.At[(2 * i) + 2].GetDouble()))]),
                Fates = Map(root.GetProperty("fates")),
                Shops = root.TryGetProperty("shops", out var shops) ? Map(shops) : Nothing,
                Store = Numbers(root.GetProperty("store")).ToHashSet(),
                Retired = Numbers(root.GetProperty("retired")).ToHashSet(),
            };
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or IndexOutOfRangeException or ArgumentException)
        {
            return Empty;
        }
    }
}

/// <summary>R-682, R-690: the CSV files of LuminaSupplemental, which have no quotes.</summary>
internal static class SupplementalCsv
{
    /// <summary>The asked columns; a missing column is an error, a row without them is left out.</summary>
    public static List<string[]> Cells(string csv, params string[] columns)
    {
        var lines = csv.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var header = lines.Length == 0 ? [] : lines[0].TrimStart('\uFEFF').Split(',');
        var at = columns.Select(c => Array.IndexOf(header, c)).ToArray();
        return at.Contains(-1)
            ? throw new FormatException($"Missing column among {string.Join(", ", columns)}.")
            : [.. lines.Skip(1).Select(l => l.Split(',')).Where(c => at.All(i => i < c.Length)).Select(c => at.Select(i => c[i]).ToArray())];
    }

    /// <summary>Numbers, 0 when empty; a row that is not made of numbers is left out.</summary>
    public static List<uint[]> Read(string csv, params string[] columns)
    {
        var rows = new List<uint[]>();
        foreach (var cells in Cells(csv, columns))
        {
            var row = new uint[cells.Length];
            if (cells.Select((c, i) => uint.TryParse(c.Length == 0 ? "0" : c, NumberStyles.None, CultureInfo.InvariantCulture, out row[i])).All(ok => ok))
            {
                rows.Add(row);
            }
        }

        return rows;
    }
}

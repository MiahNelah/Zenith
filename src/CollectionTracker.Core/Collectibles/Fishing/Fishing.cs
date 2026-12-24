using System.Globalization;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-461: a fish of the log (rod: FishParameter row; spear: SpearfishingItem row) with its item.</summary>
public sealed record FishRow(uint Id, uint ItemId, string? Name, uint Icon, string? Place, int Level, int? Expansion, string? Region = null);

/// <summary>R-461 to R-463: rows, sources, expansions (as patches) and items of the fish tab.</summary>
public sealed record FishCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyDictionary<uint, uint> Items)
{
    /// <summary>R-531: by region and by level.</summary>
    public IReadOnlyList<Facet> Facets { get; init; } = [];
}

/// <summary>Spec F43, fish.</summary>
public static class Fishing
{
    public const uint SpearfishBase = 20000;
    public const uint SpearfishEnd = 30000;
    public const string RodCategory = "Fishing";
    public const string SpearCategory = "Spearfishing";

    /// <summary>R-461: spear fish ids start at 20000, rod fish ids are below.</summary>
    public static bool IsSpearfish(uint id) => id >= SpearfishBase;

    /// <summary>R-755: the other seafood: this plus the item.</summary>
    public const uint OtherBase = 1_000_000;

    public const string OtherCategory = "Other Catch";

    public static bool IsLogged(uint id) => id < OtherBase;

    /// <summary>R-755: the seafood of no log, after the fish.</summary>
    public static FishCatalog WithOthers(FishCatalog fish, IEnumerable<MiscRow> items, Func<uint, IEnumerable<OriginKind>> kindsOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(fish);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(kindsOf);
        var logged = fish.Items.Values.ToHashSet();
        var others = items.Where(i => i.Id != 0 && i.Icon != 0 && !string.IsNullOrWhiteSpace(i.Name) && !logged.Contains(i.Id)).DistinctBy(i => i.Id).OrderBy(i => i.ItemLevel).ThenBy(i => i.Id).ToList();
        var sources = fish.Sources.Sets.ToDictionary(s => s.Key, s => s.Value);
        var rows = fish.Rows.ToList();
        var known = fish.Items.ToDictionary(i => i.Key, i => i.Value);
        foreach (var item in others)
        {
            var id = OtherBase + item.Id;
            rows.Add(new RawCollectible(id, item.Name, item.Icon, (int)OtherBase + rows.Count));
            known[id] = item.Id;
            sources[id] = [new SetSource(OtherCategory, Origins.Ways(kindsOf(item.Id), language))];
        }

        return fish with { Rows = rows, Sources = new SourceMetadata(sources), Items = known };
    }

    /// <summary>R-463: 50 and below is A Realm Reborn, then one expansion per ten levels.</summary>
    public static int ExpansionOfLevel(int level) => Math.Max(0, ((level - 1) / 10) - 4);

    public static FishCatalog Build(IEnumerable<FishRow> rod, IEnumerable<FishRow> spear, Language language)
    {
        ArgumentNullException.ThrowIfNull(rod);
        ArgumentNullException.ThrowIfNull(spear);
        var rows = new List<RawCollectible>();
        var sources = new Dictionary<uint, IReadOnlyList<SetSource>>();
        var patches = new Dictionary<uint, string>();
        var items = new Dictionary<uint, uint>();
        var kept = new List<FishRow>();
        void Add(FishRow fish, string category)
        {
            if (fish.ItemId == 0 || items.ContainsKey(fish.Id))
            {
                return;
            }

            items[fish.Id] = fish.ItemId;
            kept.Add(fish);
            rows.Add(new RawCollectible(fish.Id, fish.Name, fish.Icon, (int)fish.Id));
            sources[fish.Id] = [new SetSource(category, Label(fish, language)) { Facts = new SourceFacts { Place = fish.Place?.Trim(), Level = fish.Level } }];
            var expansion = fish.Expansion ?? ExpansionOfLevel(fish.Level);
            patches[fish.Id] = $"{(expansion + 2).ToString(CultureInfo.InvariantCulture)}.0";
        }

        foreach (var fish in rod.Where(f => f.Id is > 0 and < SpearfishBase))
        {
            Add(fish, RodCategory);
        }

        foreach (var fish in spear.Where(f => f.Id is >= SpearfishBase and < SpearfishEnd))
        {
            Add(fish, SpearCategory);
        }

        return new FishCatalog(rows, new SourceMetadata(sources), patches, items)
        {
            Facets = [FacetBuilder.Region([.. kept.Select(f => (f.Id, f.Region, f.Expansion))]), Weapons.LevelFacetOf([.. kept.Select(f => (f.Id, f.Level))])],
        };
    }

    /// <summary>R-462: "place, Lv. n", either part alone when the other is missing.</summary>
    private static string Label(FishRow fish, Language language)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(fish.Place))
        {
            parts.Add(fish.Place.Trim());
        }

        if (fish.Level > 0)
        {
            parts.Add(Loc.Format(language, Text.FishLevel, fish.Level));
        }

        return string.Join(", ", parts);
    }
}

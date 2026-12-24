using System.Globalization;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-696: a FATE; <see cref="Zone"/> null when its place is unknown, <see cref="X"/> and <see cref="Y"/> map coordinates.</summary>
public sealed record FateRow(uint Id, string? Name, uint Icon, int Level, string? Zone, string? Region, int? Expansion, double X, double Y, IReadOnlyList<(uint Id, string Name)> Items)
{
    /// <summary>R-699.</summary>
    public QuestPlace? Place { get; init; }
}

public sealed record FateCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets, IReadOnlyDictionary<uint, FateRow> Details);

/// <summary>Spec F65: the FATEs, for their loot only.</summary>
public static class Fates
{
    public const string Fate = "Fate";
    public const string LootFacet = "loot";

    /// <summary>R-697, R-721: the game tells nothing about a FATE once done; an item of no collection has nothing to obtain.</summary>
    public static bool HasState(CollectibleKind kind) => kind is not (CollectibleKind.KeyItem or CollectibleKind.Voyage or CollectibleKind.Event or CollectibleKind.Fate or CollectibleKind.Monster or CollectibleKind.Npc or CollectibleKind.FieldOperation or CollectibleKind.SoulCrystal or CollectibleKind.Diadem or CollectibleKind.Firmament or CollectibleKind.IslandSanctuary) && !Areas.Kinds.Contains(kind) && !MiscItems.Kinds.Contains(kind);

    public static FateCatalog Build(IEnumerable<FateRow> fates, Language language)
    {
        ArgumentNullException.ThrowIfNull(fates);
        var all = fates.Where(f => f.Id != 0 && !string.IsNullOrWhiteSpace(f.Name) && f.Items.Count > 0).DistinctBy(f => f.Id)
            .OrderBy(f => f.Expansion ?? int.MaxValue).ThenBy(f => f.Zone is null).ThenBy(f => f.Zone, StringComparer.Ordinal).ThenBy(f => f.Level).ThenBy(f => f.Id).ToList();
        return new FateCatalog(
            [.. all.Select((f, i) => new RawCollectible(f.Id, f.Name, f.Icon, i + 1))],
            new SourceMetadata(all.ToDictionary(f => f.Id, f => (IReadOnlyList<SetSource>)[new SetSource(Fate, Detail(f, language)) { Facts = new SourceFacts { Level = f.Level, Place = f.Zone?.Trim() } }])),
            all.Where(f => f.Expansion is >= 0).ToDictionary(f => f.Id, f => Expansions.Patch(f.Expansion!.Value)),
            [
                FacetBuilder.Region([.. all.Select(f => (f.Id, f.Region, f.Expansion))]),
                Weapons.LevelFacetOf([.. all.Select(f => (f.Id, f.Level))]),
                new Facet(LootFacet, Text.LootTitle,
                    [.. all.SelectMany(f => f.Items).DistinctBy(i => i.Id).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).Select(i => new FacetOption(Key(i.Id), i.Name))],
                    all.ToDictionary(f => f.Id, f => (IReadOnlyList<string>)[.. f.Items.Select(i => Key(i.Id)).Distinct()])) { FilterOnly = true },
            ],
            all.ToDictionary(f => f.Id));
    }

    /// <summary>R-697: the details of a FATE: its level, its place, its loot.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(FateRow fate, IReadOnlyList<LootItem> items, Language language)
    {
        ArgumentNullException.ThrowIfNull(fate);
        ArgumentNullException.ThrowIfNull(items);
        var rows = new List<QuestInfoRow> { new(Names.Capitalize(fate.Name) ?? string.Empty) { IsHeader = true } };
        if (fate.Level > 0)
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.InfoLevel), fate.Level.ToString(CultureInfo.InvariantCulture)) { Compact = true }); // R-842
        }

        if (!string.IsNullOrWhiteSpace(fate.Zone))
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.InfoPlace), fate.Zone.Trim()) { Place = fate.Place, Compact = true });
        }

        if (items.Count > 0)
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.LootTitle)) { IsHeader = true });
            rows.AddRange(items.Select(Loot.Line));
        }

        return rows;
    }

    /// <summary>"Niv. 5, Zone".</summary>
    public static string Detail(FateRow fate, Language language)
    {
        ArgumentNullException.ThrowIfNull(fate);
        var level = fate.Level > 0 ? Loc.Format(language, Text.FishLevel, fate.Level) : string.Empty;
        var place = string.IsNullOrWhiteSpace(fate.Zone) ? string.Empty : fate.Zone.Trim();
        return string.Join(", ", new[] { level, place }.Where(t => t.Length > 0));
    }

    private static string Key(uint item) => item.ToString(CultureInfo.InvariantCulture);
}

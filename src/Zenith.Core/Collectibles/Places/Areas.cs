using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

/// <summary>R-1183: the category buttons of a zone.</summary>
public enum AreaPage
{
    Collections,
    Goods,
    Prizes,
    Gathering,
    Quests,
    People,

    /// <summary>R-1234.</summary>
    Spots,
}

/// <summary>R-1180: a zone of a content. <see cref="Territories"/>: TerritoryType rows, the current one first.</summary>
/// <param name="Group">The content, a category of the sources (<see cref="SetSource.Category"/>) but for the Diadem.</param>
/// <param name="Content">ContentFinderCondition row, 0 for none.</param>
/// <param name="Quest">The quest that opens it, when the content does not say it.</param>
/// <param name="Type">ContentType row, for the icon.</param>
public sealed record AreaSource(CollectibleKind Tab, string Group, IReadOnlyList<uint> Territories, uint Content, uint Quest, uint Type);

public sealed record AreaRow(uint Id, string? Name, string Group)
{
    public uint Icon { get; init; }

    /// <summary>R-1642: its picture, that of its duty or of the quest that opens it; 0 for none.</summary>
    public uint Image { get; init; }

    public int Level { get; init; }

    public int? Expansion { get; init; }

    public string? Region { get; init; }

    /// <summary>0 when unknown.</summary>
    public uint Quest { get; init; }

    public string? QuestName { get; init; }

    public IReadOnlyList<uint> Territories { get; init; } = [Id];
}

/// <summary><see cref="Duties"/>: the quest that opens each line, in the form the tabs read.</summary>
public sealed record AreaCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets,
    IReadOnlyDictionary<uint, AreaRow> Details, IReadOnlyDictionary<uint, DutyRow> Duties);

/// <summary>Spec F116: the field operations and the other contents that have their own zones.</summary>
public static class Areas
{
    public const string Diadem = "Diadem";
    public const string Eureka = "Eureka";
    public const string Bozja = "Bozja";
    public const string Occult = "Occult Crescent";
    public const string Firmament = "Skybuilders";
    public const string Cosmic = "Cosmic Exploration";
    public const string Island = "Island Sanctuary";

    private const uint Harvest = 16;
    private const uint Crafts = 17;
    private const int Shortest = 4;

    public static IReadOnlyList<CollectibleKind> Kinds { get; } = [CollectibleKind.SideContent, CollectibleKind.Eureka, CollectibleKind.Bozja, CollectibleKind.OccultCrescent, CollectibleKind.CosmicExploration]; // R-1250

    /// <summary>The content of a tab, null for another tab and for the one that has several.</summary>
    public static string? GroupOf(CollectibleKind kind) => kind != CollectibleKind.SideContent && Kinds.Contains(kind) ? All.First(a => a.Tab == kind).Group : null;

    private static CollectibleKind TabOf(string group) => group switch
    {
        Eureka => CollectibleKind.Eureka,
        Bozja => CollectibleKind.Bozja,
        Occult => CollectibleKind.OccultCrescent,
        Cosmic => CollectibleKind.CosmicExploration,
        _ => CollectibleKind.SideContent, // those of a single zone
    };

    /// <summary>R-1180: in the order of the tab.</summary>
    public static IReadOnlyList<AreaSource> All { get; } =
    [
        Field(Diadem, [939, 929, 901], 722, 0, Harvest),
        Field(Eureka, [732], 283, 0, 26),
        Field(Eureka, [763], 581, 0, 26),
        Field(Eureka, [795], 598, 0, 26),
        Field(Eureka, [827], 639, 0, 26),
        Field(Bozja, [915], 0, 69372, 29),
        Field(Bozja, [920], 735, 69477, 29),
        Field(Bozja, [975], 778, 69620, 29),
        Field(Occult, [1278, 1269], 0, 70845, 38),
        Field(Occult, [1252], 1018, 0, 38),
        Field(Occult, [1346], 1093, 0, 38),
        Side(Firmament, 886, 69208, Crafts),
        Side(Island, 1055, 70179, 36),
        Side(Cosmic, 1237, 70789, Crafts),
        Side(Cosmic, 1291, 70945, Crafts),
        Side(Cosmic, 1310, 70984, Crafts),
        Side(Cosmic, 1319, 71019, Crafts),
    ];

    /// <summary>R-1950: the field operation of a TerritoryType row, null for any other place, their camps included.</summary>
    public static AreaSource? Operation(uint territory)
        => All.FirstOrDefault(a => a is { Content: not 0, Group: Eureka or Bozja or Occult } && a.Territories.Contains(territory));

    private static AreaSource Field(string group, IReadOnlyList<uint> territories, uint content, uint quest, uint type) => new(TabOf(group), group, territories, content, quest, type);

    private static AreaSource Side(string group, uint territory, uint quest, uint type) => new(TabOf(group), group, [territory], 0, quest, type);

    /// <param name="labelOf">The name of a group.</param>
    public static AreaCatalog Build(IEnumerable<AreaRow> areas, Func<string, string> labelOf)
    {
        ArgumentNullException.ThrowIfNull(areas);
        ArgumentNullException.ThrowIfNull(labelOf);
        var all = areas.Where(a => a.Id != 0 && !string.IsNullOrWhiteSpace(a.Name)).DistinctBy(a => a.Id).ToList();
        return new AreaCatalog(
            [.. all.Select((a, i) => new RawCollectible(a.Id, a.Name!.Trim(), a.Icon, i + 1))],
            new SourceMetadata(all.ToDictionary(a => a.Id, a => (IReadOnlyList<SetSource>)
                [new SetSource(a.Group, a.QuestName?.Trim() ?? string.Empty) { Facts = new SourceFacts { Level = a.Level, Type = a.QuestName?.Trim() } }])),
            all.Where(a => a.Expansion is >= 0).ToDictionary(a => a.Id, a => Expansions.Patch(a.Expansion!.Value)),
            all.Select(a => a.Group).Distinct(StringComparer.Ordinal).Count() < 2 ? [] : [new Facet(FacetBuilder.TypeFacet, Text.FacetType, [.. all.Select(a => a.Group).Distinct(StringComparer.Ordinal).Select(g => new FacetOption(g, labelOf(g)))],
                all.ToDictionary(a => a.Id, a => (IReadOnlyList<string>)[a.Group])) { GroupOnly = true }],
            all.ToDictionary(a => a.Id),
            all.ToDictionary(a => a.Id, a => new DutyRow(a.Id, 0, a.Name, a.Icon, a.Level, 0, null, 0, a.Expansion) { UnlockedBy = a.Quest }));
    }

    /// <summary>R-1184: a source of the content belongs to the zones it names, to all of them when it names none.</summary>
    /// <param name="all">The zones of every content.</param>
    public static bool Has(AreaRow area, SetSource source, IReadOnlyCollection<AreaRow> all)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(all);
        if (!SourceCategories.Comparer.Equals(area.Group, source.Category))
        {
            return false;
        }

        var group = all.Where(a => a.Group == area.Group).ToList();
        bool Named(AreaRow zone) => Own(zone, group).Any(w => source.Label.Contains(w, StringComparison.OrdinalIgnoreCase));
        return Named(area) || !group.Exists(Named);
    }

    /// <summary>The words of its name that the other zones of the content do not have.</summary>
    private static IEnumerable<string> Own(AreaRow zone, IReadOnlyCollection<AreaRow> group)
        => Words(zone.Name).Except(group.Where(a => a.Id != zone.Id).SelectMany(a => Words(a.Name)), StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> Words(string? name)
        => new string([.. (name ?? string.Empty).Select(c => char.IsLetter(c) ? c : ' ')]).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= Shortest);

    /// <summary>R-1182: what stays above the buttons.</summary>
    /// <param name="raids">The raids of the zone, which stay in their tab.</param>
    public static IReadOnlyList<QuestInfoRow> Fixed(AreaRow area, string group, QuestState? quest, IReadOnlyList<(uint Id, string Name, QuestState? State)> raids, Language language)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(raids);
        QuestInfoRow[] Line(Text label, string? value) => string.IsNullOrWhiteSpace(value) ? [] : [new QuestInfoRow(Loc.Get(language, label), value.Trim()) { Compact = true }];
        return
        [
            .. Line(Text.FacetType, group),
            .. Line(Text.InfoLevel, area.Level > 0 ? QuestInfo.Number(area.Level, language) : null),
            .. Line(Text.FacetRegion, area.Region?.Any(char.IsLetter) == true ? area.Region : null),
            .. Line(Text.AreaUnlock, area.Quest == 0 ? null : area.QuestName).Select(r => r with { Quest = area.Quest, Status = quest?.Status, StatusText = quest?.Text }),
            .. raids.Select((r, i) => new QuestInfoRow(i == 0 ? Loc.Get(language, Text.TabRaids) : " ", r.Name)
            {
                Compact = true, Inside = new InfoTarget(InfoKind.Duty, r.Id, CollectibleKind.Raid), Status = r.State?.Status, StatusText = r.State?.Text,
            }),
        ];
    }

    /// <summary>R-1183: the goods of everyone there; two people with the same shop share its lines.</summary>
    public static IReadOnlyList<Shelf> Shelves(IEnumerable<(string Person, IReadOnlyList<Shelf> Shelves)> people)
    {
        ArgumentNullException.ThrowIfNull(people);
        var shops = new Dictionary<string, (List<string> People, Shelf Shelf)>(StringComparer.Ordinal);
        foreach (var (person, shelves) in people)
        {
            foreach (var shelf in shelves.Where(s => s.Goods.Count > 0))
            {
                var key = $"{shelf.Name.Trim()}|{string.Join(',', shelf.Goods.Select(g => $"{g.Item.Id}:{g.Price.Text}"))}";
                if (!shops.TryGetValue(key, out var shop))
                {
                    shops[key] = shop = ([], shelf);
                }

                if (!shop.People.Contains(person, StringComparer.Ordinal))
                {
                    shop.People.Add(person);
                }
            }
        }

        return [.. shops.Values.Select(s => s.Shelf with { Name = string.IsNullOrWhiteSpace(s.Shelf.Name) ? string.Join(", ", s.People) : $"{string.Join(", ", s.People)} - {s.Shelf.Name.Trim()}" })];
    }

    /// <summary>R-1183: lines under titles, the empty ones left out; no title for the lines that need none.</summary>
    public static IReadOnlyList<QuestInfoRow> Sections(string name, IEnumerable<(string Title, IReadOnlyList<QuestInfoRow> Rows)> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        return [new QuestInfoRow(name) { IsHeader = true }, .. sections.Where(s => s.Rows.Count > 0).SelectMany(s => s.Title.Length == 0 ? s.Rows : s.Rows.Prepend(new QuestInfoRow(s.Title) { IsHeader = true }))];
    }

    public static Text LabelOf(AreaPage page, string? group = null) => page switch
    {
        AreaPage.Collections => Text.AreaCollections,
        AreaPage.Goods => Text.PageGoods,
        AreaPage.Prizes => group is Eureka or Bozja ? Text.TabFates : Text.PagePrizes, // R-1421
        AreaPage.Gathering => Text.OriginGathering,
        AreaPage.Quests => Text.TabQuests,
        AreaPage.Spots => Text.PageSpots,
        _ => Text.TabNpcs,
    };
}

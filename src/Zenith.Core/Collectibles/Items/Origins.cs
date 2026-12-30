using System.Globalization;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>R-693: a page of the details window. <see cref="Tab"/>: the tab of a duty.</summary>
public sealed record InfoTarget(InfoKind Kind, uint Id, CollectibleKind Tab = default)
{
    /// <summary>R-751: a part of the loot of a duty, <see cref="LootGroup.Fight"/>; null for the whole.</summary>
    public int? Part { get; init; }
}

public enum InfoKind
{
    Duty,
    Fate,

    /// <summary>What an item contains.</summary>
    Container,

    /// <summary>Where an item comes from.</summary>
    Item,

    Recipe,

    /// <summary>R-700.</summary>
    Leve,

    /// <summary>R-726: what an item is for.</summary>
    Use,

    /// <summary>R-706: the sources of a line, each with its place.</summary>
    Sources,

    /// <summary>R-730: the item of a fish of the log.</summary>
    Fish,

    /// <summary>R-740.</summary>
    Desynthesis,
    Reduction,

    /// <summary>R-763.</summary>
    Monster,

    /// <summary>R-780: a project of the company workshop.</summary>
    Workshop,

    /// <summary>R-1030, R-1102: a person, merchant or not.</summary>
    Merchant,

    /// <summary>F113: the prizes of a game of chance.</summary>
    Prizes,

    /// <summary>F116: a zone, a line of its tab.</summary>
    Area,

    /// <summary>F117: where the coffer of a treasure map may be.</summary>
    Spots,

    /// <summary>R-1242.</summary>
    Hunt,

    /// <summary>F130.</summary>
    Voyage,

    /// <summary>F131.</summary>
    Event,

    /// <summary>F147.</summary>
    AetherCurrent,

    /// <summary>F149.</summary>
    HuntingLog,

    /// <summary>F164: ranks to earn.</summary>
    Standing,

    /// <summary>F166.</summary>
    Job,

    /// <summary>R-1901: a route of a variant dungeon.</summary>
    Route,

    /// <summary>F156.</summary>
    Outfit,

    /// <summary>R-2454: a gathering point (GatheringPoint row).</summary>
    Node,
}

/// <summary>R-691: in the order of the filter.</summary>
public enum OriginKind
{
    Duty,
    Coffer,
    Fate,
    Craft,

    /// <summary>R-780.</summary>
    Workshop,
    Gathering,
    Fishing,
    Monster,
    Desynthesis,
    Reduction,

    /// <summary>R-821: materia made from worn gear.</summary>
    Extraction,
    Garden,
    Shop,
    Exchange,
    Company,
    Quest,
    Leve,

    /// <summary>R-1150.</summary>
    Prize,

    /// <summary>R-1330.</summary>
    Voyage,
    Store,
}

/// <summary>R-691: one way to get an item.</summary>
public sealed record Origin(OriginKind Kind, string Text)
{
    /// <summary>R-1170: the currencies and the items to give, none for gil.</summary>
    public IReadOnlyList<PriceTag> Paid { get; init; } = [];

    /// <summary>R-851: the other columns.</summary>
    public string? Second { get; init; }

    public string? Third { get; init; }

    public uint Icon { get; init; }

    /// <summary>The page to open for more, null for none.</summary>
    public InfoTarget? Inside { get; init; }

    /// <summary>R-1031: the page of who sells it, null when unknown.</summary>
    public InfoTarget? Seller { get; init; }

    public uint Quest { get; init; }

    /// <summary>R-1321: <see cref="Second"/> is who has it there.</summary>
    public bool Creature { get; init; }

    /// <summary>R-1081: the price is that of this coffer, which holds the item; 0 for none.</summary>
    public uint Coffer { get; init; }

    /// <summary>R-994: the price, one currency at a time; without name, the icon tells it.</summary>
    public IReadOnlyList<(string Name, uint Count)> Costs { get; init; } = [];

    /// <summary>R-708: a price whose seller is not known.</summary>
    public bool SellerUnknown { get; init; }

    /// <summary>R-699: where to find it, null when unknown.</summary>
    public QuestPlace? Place { get; init; }
}

/// <summary>Spec F64.</summary>
public static class Origins
{
    public const string OriginFacet = "origin";
    public const string Unknown = "none";

    private const int MaxLines = 15;

    public static Text Label(OriginKind kind) => kind switch
    {
        OriginKind.Duty => Text.OriginDuty,
        OriginKind.Coffer => Text.OriginCoffer,
        OriginKind.Fate => Text.OriginFate,
        OriginKind.Craft => Text.TabCraft,
        OriginKind.Workshop => Text.UseWorkshop,
        OriginKind.Gathering => Text.OriginGathering,
        OriginKind.Fishing => Text.OriginFishing,
        OriginKind.Monster => Text.OriginMonster,
        OriginKind.Desynthesis => Text.OriginDesynthesis,
        OriginKind.Reduction => Text.OriginReduction,
        OriginKind.Extraction => Text.OriginExtraction,
        OriginKind.Garden => Text.OriginGarden,
        OriginKind.Shop => Text.OriginShop,
        OriginKind.Exchange => Text.OriginExchange,
        OriginKind.Company => Text.OriginCompany,
        OriginKind.Quest => Text.OriginQuest,
        OriginKind.Leve => Text.OriginLeve,
        OriginKind.Prize => Text.OriginPrize,
        OriginKind.Voyage => Text.TabVoyages,
        _ => Text.OriginStore,
    };

    /// <summary>R-721: the kinds of origin of an item, in words.</summary>
    public static string Ways(IEnumerable<OriginKind> kinds, Language language)
        => string.Join(", ", kinds.Distinct().Order().Select(k => Loc.Get(language, Label(k))));

    /// <summary>R-691: the filter by origin; a piece may have several.</summary>
    public static Facet Facet(IEnumerable<uint> items, Func<uint, IEnumerable<OriginKind>> kindsOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(kindsOf);
        IReadOnlyList<string> unknown = [Unknown];
        var values = items.Distinct().ToDictionary(i => i, i => kindsOf(i).Distinct().Order().Select(k => k.ToString()).ToList() is { Count: > 0 } keys ? keys : unknown);
        var used = values.Values.SelectMany(v => v).ToHashSet(StringComparer.Ordinal);
        return new Facet(OriginFacet, Text.FacetOrigin,
            [
                .. Enum.GetValues<OriginKind>().Where(k => used.Contains(k.ToString())).Select(k => new FacetOption(k.ToString(), Loc.Get(language, Label(k)))),
                .. used.Contains(Unknown) ? (FacetOption[])[new FacetOption(Unknown, Loc.Get(language, Text.OriginUnknown))] : [],
            ],
            values) { FilterOnly = true };
    }

    /// <summary>R-694: an item and every way to get it.</summary>
    /// <param name="stateOf">The state of a duty, null for the others.</param>
    public static IReadOnlyList<QuestInfoRow> Rows(LootItem item, IReadOnlyList<Origin> origins, Func<Origin, QuestState?> stateOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(origins);
        ArgumentNullException.ThrowIfNull(stateOf);
        var rows = new List<QuestInfoRow> { new(item.Name) { IsHeader = true } }; // R-738
        foreach (var group in Distinct(origins, language).GroupBy(o => o.Kind).OrderBy(g => g.Key))
        {
            var lines = group.ToList();
            var shown = lines.Count > MaxLines + 1 ? MaxLines : lines.Count; // never "1 more"
            rows.AddRange(Table(Loc.Get(language, Label(group.Key)), group.Key, [.. lines.Take(shown).Select(o => (o, Line(o) with { Status = stateOf(o)?.Status, StatusText = stateOf(o)?.Text }))], language));
            if (lines.Count > shown)
            {
                rows.Add(new QuestInfoRow(string.Empty, Loc.Format(language, Text.OriginMore, lines.Count - shown)));
            }
        }

        return rows;
    }

    /// <summary>What is told, each way once.</summary>
    internal static IEnumerable<Origin> Distinct(IReadOnlyList<Origin> origins, Language language)
        => Told(origins, language).GroupBy(o => (o.Kind, o.Text, o.Second, o.Third, o.Inside)).Select(g => g.FirstOrDefault(o => o.Place is not null) ?? g.First());

    /// <summary>R-830: a price says from whom.</summary>
    private static IEnumerable<Origin> Told(IReadOnlyList<Origin> origins, Language language)
    {
        var named = origins.Where(o => !string.IsNullOrWhiteSpace(o.Text)).ToList();
        var known = named.Where(o => !o.SellerUnknown).ToList();
        var placed = known.Exists(o => o.Kind == OriginKind.Shop && o.Place is not null); // an item has one price in every shop
        return named
            .Where(o => o.SellerUnknown ? !known.Exists(k => o.Kind == OriginKind.Shop || k.Kind == o.Kind) : o.Kind != OriginKind.Shop || o.Place is not null || !placed)
            .Select(o => o.SellerUnknown ? o with { Second = Loc.Get(language, Text.OriginNoSeller) } : o);
    }

    /// <summary>R-851.</summary>
    internal static IReadOnlyList<QuestInfoRow> Table(string title, OriginKind kind, IReadOnlyList<(Origin Origin, QuestInfoRow Row)> lines, Language language)
        => InfoTable.Section(title, Columns(kind, lines.Any(l => l.Origin.Creature)), [.. lines.Select(l => (l.Row, (IReadOnlyList<InfoCell>)[new InfoCell(l.Origin.Text, l.Origin.Icon), new InfoCell(l.Origin.Second ?? string.Empty), new InfoCell(l.Origin.Third ?? string.Empty)]))], language);

    private static InfoColumn[] Columns(OriginKind kind, bool creature)
    {
        static InfoColumn[] Three(Text first, Text second, float at, Text third, float last) => [new(first, 0f, true), new(second, at), new(third, last)];
        return kind switch
        {
            OriginKind.Shop or OriginKind.Company => Three(Text.ColumnPrice, Text.OriginShop, 0.2f, Text.InfoPlace, 0.58f),
            OriginKind.Exchange => [new(Text.ColumnPrice, 0f, true), new(Text.OriginShop, 0.55f), new(Text.InfoPlace, 0.9f) { Hidden = true }],
            OriginKind.Gathering or OriginKind.Fishing => Three(Text.ColumnZone, Text.InfoPlace, 0.4f, Text.InfoLevel, 0.82f),
            OriginKind.Craft => Three(Text.ColumnClass, Text.InfoLevel, 0.82f, Text.ColumnName, 0.9f), // R-881
            OriginKind.Quest => Three(Text.OriginQuest, Text.InfoLevel, 0.82f, Text.ColumnName, 0.9f),
            OriginKind.Leve => Three(Text.OriginLeve, Text.InfoLevel, 0.82f, Text.ColumnName, 0.9f),
            OriginKind.Monster when creature => Three(Text.OriginMonster, Text.ColumnZone, 0.45f, Text.InfoLevel, 0.82f),
            OriginKind.Duty when creature => Three(Text.OriginDuty, Text.OriginMonster, 0.45f, Text.InfoLevel, 0.8f),
            OriginKind.Fate when creature => Three(Text.OriginFate, Text.OriginMonster, 0.45f, Text.InfoLevel, 0.82f),
            OriginKind.Monster => Three(Text.OriginMonster, Text.ColumnZone, 0.5f, Text.ColumnName, 0.8f),
            OriginKind.Fate => Three(Text.OriginFate, Text.ColumnZone, 0.55f, Text.ColumnName, 0.8f),
            OriginKind.Duty => Three(Text.OriginDuty, Text.ColumnCoffer, 0.45f, Text.ColumnName, 0.8f),
            OriginKind.Voyage => Three(Text.VoyageSector, Text.VoyageSea, 0.5f, Text.VoyageRank, 0.86f),
            OriginKind.Prize => Three(Text.OriginPrize, Text.ColumnCategory, 0.6f, Text.ColumnName, 0.9f),
            OriginKind.Desynthesis or OriginKind.Reduction => Three(Text.InfoItem, Text.ColumnChance, 0.82f, Text.ColumnName, 0.92f),
            _ => Three(Text.ColumnName, Text.InfoPlace, 0.5f, Text.InfoLevel, 0.82f),
        };
    }

    private static QuestInfoRow Line(Origin origin) => new(string.Empty, origin.Text) { Icon = origin.Icon, Inside = origin.Seller ?? origin.Inside, Quest = origin.Quest, Place = origin.Place };
}

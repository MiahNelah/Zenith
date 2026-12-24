using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Collectibles;

/// <summary>What a merchant sells. <see cref="Price"/>: the way to get the item from him.</summary>
public sealed record Good(LootItem Item, Origin Price);

/// <summary>One of his shops. <see cref="Name"/>: empty when the game has none.</summary>
public sealed record Shelf(string Name, IReadOnlyList<Good> Goods);

/// <summary>R-1030: the category buttons.</summary>
public enum MerchantPage
{
    Goods,

    /// <summary>R-1102.</summary>
    Quests,
    Cards,

    /// <summary>R-1153: only for who keeps a game of chance.</summary>
    Prizes,

    /// <summary>R-1230.</summary>
    Spots,
}

/// <summary>Spec F102: the page of a merchant.</summary>
public static class Merchants
{
    /// <summary>What stays above the buttons.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(string? zone, QuestPlace? place, Language language)
        => string.IsNullOrWhiteSpace(zone) ? [] : [new QuestInfoRow(Loc.Get(language, Text.InfoPlace), zone.Trim()) { Place = place, Compact = true }];

    public static IReadOnlyList<QuestInfoRow> Rows(string name, IReadOnlyList<Shelf> shelves, Language language)
    {
        ArgumentNullException.ThrowIfNull(shelves);
        return [new QuestInfoRow(name) { IsHeader = true }, .. Goods(shelves, language)];
    }

    private static IEnumerable<QuestInfoRow> Goods(IReadOnlyList<Shelf> shelves, Language language)
        => shelves.Where(s => s.Goods.Count > 0).GroupBy(s => s.Name.Trim(), StringComparer.Ordinal).SelectMany(same => InfoTable.Section(
            same.Key.Length == 0 ? Loc.Get(language, Text.PageGoods) : same.Key,
            [new InfoColumn(Text.InfoItem, 0f, true), new InfoColumn(Text.ColumnPrice, 0.55f) { End = true }],
            [.. same.SelectMany(s => s.Goods).DistinctBy(g => (g.Item.Id, g.Price.Text)).Select(g => (Line(g.Item), (IReadOnlyList<InfoCell>)[new InfoCell(g.Item.Name, g.Item.Icon), g.Price.Paid.Count > 0 ? new InfoCell(string.Empty) { Tags = g.Price.Paid } : new InfoCell(g.Price.Text, g.Price.Icon)]))],
            language));

    /// <summary>Leads to the page of the item, with its state.</summary>
    public static QuestInfoRow Line(LootItem item)
        => Loot.Line(item) with { Inside = new InfoTarget(InfoKind.Item, item.Id), State = null, Status = item.State?.Status, StatusText = item.State?.Text };
}

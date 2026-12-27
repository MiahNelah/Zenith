using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Overview;

/// <summary>What the optional columns of a tab read of a line; null for nothing.</summary>
public sealed record OptionalFacts(IReadOnlyList<Facet> Facets, Func<uint, string?> Expansion, Func<uint, string?> Patch, Func<uint, ItemProperties?> Item, IFormatProvider Culture)
{
    /// <summary>R-980: in the order of the columns, and the values of a line.</summary>
    public IReadOnlyList<ItemStat> Stats { get; init; } = [];

    public Func<uint, IReadOnlyList<StatValue>> StatsOf { get; init; } = _ => [];
}

/// <summary>Spec F90: the columns a tab shows.</summary>
public static class ColumnChoices
{
    /// <summary>R-912: <paramref name="saved"/> only has what differs from the default.</summary>
    public static bool Shown(ListColumn column, IReadOnlyDictionary<string, bool>? saved)
    {
        ArgumentNullException.ThrowIfNull(column);
        return saved is not null && saved.TryGetValue(column.Id, out var shown) ? shown : !column.Optional;
    }

    public static void Set(IDictionary<string, bool> saved, ListColumn column, bool shown)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(column);
        if (shown == !column.Optional)
        {
            saved.Remove(column.Id);
        }
        else
        {
            saved[column.Id] = shown;
        }
    }

    /// <summary>R-1051: the tabs that tell where a piece can be stored.</summary>
    public static bool Gear(CollectibleKind kind) => kind is CollectibleKind.Weapon or CollectibleKind.Tool or CollectibleKind.Armour;

    /// <summary>R-1136: the tabs where some of these columns are shown at first.</summary>
    public static bool Preset(CollectibleKind kind) => Gear(kind) || kind is CollectibleKind.Npc or CollectibleKind.TripleTriadCard or CollectibleKind.Beast or CollectibleKind.Gardening; // R-1363

    /// <summary>R-1379: the tabs whose type column is hidden at first.</summary>
    public static bool HidesType(CollectibleKind kind) => kind == CollectibleKind.Gardening;

    private static Text? StoredIn(string facet) => facet == ItemFilters.IdOf(ItemTraits.Armoire) ? Text.PieceInArmoire : facet == ItemFilters.IdOf(ItemTraits.Glamour) ? Text.PieceShortDresser : null;

    /// <summary>R-911: collections whose patches are known; elsewhere only the expansion is.</summary>
    private static readonly HashSet<CollectibleKind> Dated =
    [
        CollectibleKind.Minion, CollectibleKind.Mount, CollectibleKind.TripleTriadCard, CollectibleKind.Emote, CollectibleKind.Hairstyle, CollectibleKind.Orchestrion, CollectibleKind.FashionAccessory,
        CollectibleKind.Facewear, CollectibleKind.BlueMagic, CollectibleKind.Beast, CollectibleKind.Achievement, CollectibleKind.Title, CollectibleKind.Barding,
    ];

    private static readonly HashSet<string> NoColumn = new(StringComparer.Ordinal) { Weapons.LevelFacet, Fates.LootFacet, ItemFilters.ItemLevel };

    /// <summary>R-911: not offered when <paramref name="own"/> already has it, or when no line of <paramref name="ids"/> has a value.</summary>
    /// <param name="type">The grouping the type column repeats, null without that column.</param>
    public static IReadOnlyList<ListCell> Optional(CollectibleKind kind, IReadOnlyList<ListCell> own, OptionalFacts facts, IReadOnlyCollection<uint> ids, string? type = null)
        => Optional(Dated.Contains(kind), Gear(kind), own, facts, ids, type);

    /// <summary>R-1660: the same for the outfits, which are no kind.</summary>
    public static IReadOnlyList<ListCell> Optional(bool dated, bool gear, IReadOnlyList<ListCell> own, OptionalFacts facts, IReadOnlyCollection<uint> ids, string? type = null)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(ids);
        ListCell Cell(Text heading, float width, float share, Func<uint, string?> value, bool right = false, string? group = null, string? facet = null, Func<uint, double?>? order = null)
            => new(new ListColumn(ListColumnKind.Cell, heading, width, share, right) { Optional = true, Group = group, Facet = facet }, f => value(f.Id)?.Trim() ?? string.Empty) { Order = order is null ? null : f => order(f.Id) };
        string? Number(int? value) => value is > 0 and var number ? number.ToString("N0", facts.Culture) : null;
        IEnumerable<ListCell> all =
        [
            Cell(Text.NativeExpansion, 100f, 1f, facts.Expansion, group: Groupings.Expansion),
            .. dated ? (ListCell[])[Cell(Text.ColumnPatch, 50f, 0f, facts.Patch, order: id => Version(facts.Patch(id)))] : [],
            Cell(Text.ColumnItemLevel, 72f, 0f, id => Number(facts.Item(id)?.Level), true, order: id => RowSorts.Positive(facts.Item(id)?.Level)),
            Cell(Text.ColumnSellPrice, 84f, 0f, id => Number(facts.Item(id)?.Price), true, order: id => RowSorts.Positive(facts.Item(id)?.Price)),
            .. facts.Facets.Where(f => !NoColumn.Contains(f.Id) && f.Id != type).Select(f =>
            {
                if (Npcs.Columns.Contains(f.Id)) // R-1132: what he has not is left blank
                {
                    var has = Cell(f.Label, 84f, 0f, id => f.Of(id) is [ItemFilters.Yes, ..] ? ItemFilters.Yes : null, group: f.Id, facet: f.Id, order: id => f.Of(id) is [ItemFilters.Yes, ..] ? 0 : null);
                    return has with { Column = has.Column with { Answer = true, Optional = false } };
                }

                if (f.YesNo || f.Id == Armours.OutfitFacet) // R-915
                {
                    var answer = Cell(f.Label, 84f, 0f, id => f.Of(id) is [var key, ..] ? key is ItemFilters.Yes or Armours.InOutfit ? ItemFilters.Yes : ItemFilters.No : null, group: f.Id, facet: f.Id,
                        order: id => f.Of(id) is [var key, ..] ? key is ItemFilters.Yes or Armours.InOutfit ? 0 : 1 : null);
                    return answer with { Column = gear && StoredIn(f.Id) is { } place ? answer.Column with { Answer = true, Optional = false, Heading = place } : answer.Column with { Answer = true } }; // R-1051
                }

                var labels = f.Options.Where(o => o.Key != f.NotGroup).DistinctBy(o => o.Key).ToDictionary(o => o.Key, o => o.Label, StringComparer.Ordinal);
                var ranks = labels.Keys.Index().ToDictionary(k => k.Item, k => k.Index, StringComparer.Ordinal); // R-951
                var told = Cell(f.Id == Quests.JournalFacet ? Text.ColumnCategory : f.Label, f.Narrow ? 62f : f.Pictures is null ? 96f : 116f, f.Narrow ? 0f : 1f, id => string.Join(", ", f.Of(id).Select(labels.GetValueOrDefault).OfType<string>()), group: f.Id, facet: f.Id,
                    order: id => f.Of(id).Min(k => ranks.TryGetValue(k, out var rank) ? rank : (double?)null));
                return told with { Column = told.Column with { Optional = !f.Shown, Pictures = f.Pictures } }; // R-1345, R-1352
            }),
        ];
        var present = facts.Stats.Count == 0 ? [] : ids.SelectMany(facts.StatsOf).Select(v => v.Stat).ToHashSet();
        var stats = facts.Stats.Where(s => present.Contains(s.Id)).Select(s => new ListCell( // R-981
            new ListColumn(ListColumnKind.Cell, Text.StatsTitle, ItemStats.Width(s.Name), Right: true) { Optional = true, Name = s.Name, Stat = s.Id },
            f => ItemStats.Of(facts.StatsOf(f.Id), s.Id) is { } value ? ItemStats.Text(value, s.Format, facts.Culture) : string.Empty) { Order = f => ItemStats.Of(facts.StatsOf(f.Id), s.Id) });
        return [.. all.Where(c => !own.Any(o => o.Column.Id == c.Column.Id || (o.Column.Group is { } group && group == c.Column.Group))
                                  && ids.Any(id => c.Value(new RowFacts([], null, x => x, s => s.Label) { Id = id }).Length > 0)), .. stats];
    }

    private static double? Version(string? patch) => double.TryParse(patch, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var version) ? version : null;

    /// <summary>R-914: the shown ones, in order, each with its own cell.</summary>
    public static IReadOnlyList<ListCell> Chosen(IReadOnlyList<ListCell> cells, IReadOnlyDictionary<string, bool>? saved)
        => [.. cells.Where(c => Shown(c.Column, saved)).Select((c, i) => c with { Column = c.Column with { Cell = i } })];
}

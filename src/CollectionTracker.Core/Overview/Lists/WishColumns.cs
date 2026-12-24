using System.Globalization;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Search;

namespace CollectionTracker.Core.Overview;

/// <summary>R-1090: a wish with what its columns tell. <see cref="Tab"/>: the title of its tab.</summary>
public sealed record WishLine(ItemRow Row, string Tab)
{
    public string? Outfit { get; init; }

    public int? Expansion { get; init; }

    public string? ExpansionName { get; init; }

    public string? Patch { get; init; }

    /// <summary>Null without item.</summary>
    public ItemProperties? Item { get; init; }

    /// <summary>The kinds of source, then each source in words.</summary>
    public IReadOnlyList<string> Categories { get; init; } = [];

    public IReadOnlyList<string> Details { get; init; } = [];
}

/// <summary>R-1090: a column and the values of a line, each of them a group and a filter.</summary>
public sealed record WishColumn(ListColumn Column, Func<WishLine, IReadOnlyList<string>> Keys)
{
    /// <summary>What sorts it, null for nothing; without it the text does.</summary>
    public Func<WishLine, double?>? Order { get; init; }

    /// <summary>R-1092: a filter by a list of choices.</summary>
    public bool Listed { get; init; }

    public string Separator { get; init; } = ", ";

    public string Text(WishLine line) => string.Join(Separator, Keys(line));
}

/// <summary>Spec F107: the wishlist with the columns, groups and filters of the other tabs.</summary>
public static class WishColumns
{
    private static readonly IReadOnlyList<string> Nothing = [];

    /// <summary>R-1090: every column but the name, those shown at first being the first ones.</summary>
    public static IReadOnlyList<WishColumn> All(IFormatProvider culture)
    {
        static IReadOnlyList<string> One(string? text) => string.IsNullOrWhiteSpace(text) ? Nothing : [text.Trim()];
        static IReadOnlyList<string> Many(IEnumerable<string> texts) => [.. texts.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct(StringComparer.Ordinal)];
        static ListColumn Column(Text heading, float width, float share, bool optional = true, bool right = false) => new(ListColumnKind.Cell, heading, width, share, right) { Optional = optional };
        WishColumn Number(Text heading, float width, Func<ItemProperties, int> value) => new(
            Column(heading, width, 0f, right: true), l => l.Item is { } item && value(item) > 0 ? [value(item).ToString("N0", culture)] : Nothing) { Order = l => l.Item is { } item ? RowSorts.Positive(value(item)) : null };
        return
        [
            new(Column(Localization.Text.ColumnTab, 110f, 1f, false), l => One(l.Tab)) { Listed = true },
            new(Column(Localization.Text.ColumnSource, 90f, 1f, false), l => Many(l.Categories)) { Listed = true },
            new(Column(Localization.Text.ColumnDetail, 150f, 6f, false), l => Many(l.Details)) { Separator = "; " },
            new(Column(Localization.Text.ColumnOutfit, 110f, 1f), l => One(l.Outfit)),
            new(Column(Localization.Text.NativeExpansion, 100f, 1f), l => One(l.ExpansionName)) { Listed = true, Order = l => string.IsNullOrWhiteSpace(l.ExpansionName) ? null : l.Expansion ?? int.MaxValue },
            new(Column(Localization.Text.ColumnPatch, 50f, 0f), l => One(l.Patch)) { Order = l => double.TryParse(l.Patch, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var version) ? version : null },
            Number(Localization.Text.ColumnItemLevel, 72f, i => i.Level),
            Number(Localization.Text.ColumnSellPrice, 84f, i => i.Price),
            .. ItemFilters.Traits.Select(t => new WishColumn(
                Column(t.Label, 84f, 0f) with { Answer = true, Facet = ItemFilters.IdOf(t.Trait) },
                l => l.Item is { } item ? [item.Traits.HasFlag(t.Trait) ? ItemFilters.Yes : ItemFilters.No] : Nothing) { Order = l => l.Item is { } item ? item.Traits.HasFlag(t.Trait) ? 0 : 1 : null }),
        ];
    }

    /// <summary>R-1090: those shown at first, and those that tell something of a wish.</summary>
    public static IReadOnlyList<WishColumn> Offered(IReadOnlyList<WishColumn> all, IReadOnlyList<WishLine> lines)
        => [.. all.Where(c => !c.Column.Optional || lines.Any(l => c.Keys(l).Count > 0))];

    /// <summary>R-1091, R-1092: the values of a column, in its order.</summary>
    public static IReadOnlyList<string> Values(WishColumn column, IReadOnlyList<WishLine> lines)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(lines);
        return [.. lines.SelectMany(l => column.Keys(l).Select(k => (Key: k, Rank: column.Order?.Invoke(l) ?? double.MaxValue))).GroupBy(v => v.Key, StringComparer.Ordinal)
            .OrderBy(g => g.Min(v => v.Rank)).ThenBy(g => g.Key, TextSearch.NameComparer).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key)];
    }

    /// <summary>The name of a value: what a figure or an answer is about is told with it.</summary>
    public static string Label(WishColumn column, string key, Language language)
    {
        ArgumentNullException.ThrowIfNull(column);
        var text = !column.Column.Answer ? key : Loc.Get(language, key == ItemFilters.Yes ? Localization.Text.AnswerYes : Localization.Text.AnswerNo);
        return column.Column.Answer || column.Column.Right || column.Column.Heading == Localization.Text.ColumnPatch ? $"{column.Column.Title(language)} : {text}" : text;
    }

    /// <summary>R-1092. <paramref name="chosen"/>: a value by column, <see cref="ListColumn.Id"/>; a column that is not offered filters nothing.</summary>
    public static IReadOnlyList<WishLine> Filter(IReadOnlyList<WishLine> lines, IReadOnlyList<WishColumn> offered, IReadOnlyDictionary<string, string> chosen, string search, OtherNames? others = null)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(offered);
        ArgumentNullException.ThrowIfNull(chosen);
        var asked = offered.Where(c => chosen.ContainsKey(c.Column.Id)).Select(c => (Column: c, Key: chosen[c.Column.Id])).ToList();
        var text = TextSearch.Clean(search);
        return [.. lines.Where(l => asked.All(a => a.Column.Keys(l).Contains(a.Key, StringComparer.Ordinal))
                                    && (text.Length == 0 || TextSearch.Contains(l.Row.Name, text) || others?.Has(l.Row.Section, l.Row.Id, text) == true || others?.HasItem(l.Row.ItemId, text) == true || l.Categories.Concat(l.Details).Append(l.Outfit ?? string.Empty).Any(t => TextSearch.Contains(t, text))))];
    }

    /// <summary>R-1090, R-1091: the lines with the cells of <paramref name="shown"/>, under the values of <paramref name="by"/>.</summary>
    /// <param name="by">Null without grouping.</param>
    /// <param name="sort">R-1024: moves the sections too.</param>
    public static IReadOnlyList<ItemRow> Rows(IReadOnlyList<WishLine> lines, IReadOnlyList<WishColumn> shown, WishColumn? by, HeadingSort sort, Language language)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(sort);
        var sorted = Sorted(lines, shown, sort).Select((l, rank) => (Line: l, Rank: rank, Row: l.Row with { Cells = [.. shown.Select(c => c.Text(l))] })).ToList();
        if (by is null)
        {
            return [.. sorted.Select(s => s.Row)];
        }

        var groups = Values(by, lines).Select(k => (Label: Label(by, k, language), Items: sorted.Where(s => by.Keys(s.Line).Contains(k, StringComparer.Ordinal)).ToList())).ToList();
        if (sorted.Where(s => by.Keys(s.Line).Count == 0).ToList() is { Count: > 0 } others)
        {
            groups.Add((Loc.Get(language, by.Column.Heading is Localization.Text.ColumnSource or Localization.Text.ColumnDetail ? Localization.Text.UnknownSource : Localization.Text.GroupOther), others));
        }

        var ordered = IsSorted(shown, sort) ? groups.OrderBy(g => g.Items[0].Rank).ToList() : groups;
        return [.. ordered.SelectMany(g => g.Items.Select(i => i.Row).Prepend(Groupings.Header(Groupings.Counted(g.Label, g.Items.Count))))];
    }

    private static bool IsSorted(IReadOnlyList<WishColumn> shown, HeadingSort sort) => sort.Column == nameof(Localization.Text.ColumnName) || shown.Any(c => c.Column.Id == sort.Column);

    /// <summary>R-1022: what has no value last in both directions.</summary>
    private static IEnumerable<WishLine> Sorted(IReadOnlyList<WishLine> lines, IReadOnlyList<WishColumn> shown, HeadingSort sort)
    {
        if (!IsSorted(shown, sort))
        {
            return lines;
        }

        if (shown.FirstOrDefault(c => c.Column.Id == sort.Column) is { Order: { } order })
        {
            var numbers = lines.Select(l => (Line: l, Key: order(l))).OrderBy(l => l.Key is null);
            return (sort.Descending ? numbers.ThenByDescending(l => l.Key) : numbers.ThenBy(l => l.Key)).Select(l => l.Line);
        }

        var column = shown.FirstOrDefault(c => c.Column.Id == sort.Column);
        var texts = lines.Select(l => (Line: l, Key: column is null ? l.Row.Name : column.Text(l))).OrderBy(l => string.IsNullOrWhiteSpace(l.Key));
        return (sort.Descending ? texts.ThenByDescending(l => l.Key, TextSearch.NameComparer) : texts.ThenBy(l => l.Key, TextSearch.NameComparer)).Select(l => l.Line);
    }
}

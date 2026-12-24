using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Search;

namespace CollectionTracker.Core.Overview;

/// <summary>R-950: the columns of a tab that are not cells. <see cref="TypeOf"/>: null without type column.</summary>
public sealed record SortColumns(Func<uint, int?> ExpansionOf, Func<uint, string?>? TypeOf = null, Text Type = Text.FacetType, bool Points = false, bool Restoration = false);

/// <summary>Spec F94: the lists sorted by any column.</summary>
public static class RowSorts
{
    /// <summary>R-950: <paramref name="cells"/> is every column of the tab, shown or not.</summary>
    /// <param name="followed">R-921: without it, neither state nor progress.</param>
    public static IReadOnlyList<ListCell> Choices(IReadOnlyList<ListCell> cells, SortColumns common, bool followed)
    {
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(common);
        static ListCell By(ListColumnKind kind, Text heading, Func<RowFacts, double?> order) => new(new ListColumn(kind, heading, 0f), _ => string.Empty) { Order = order };
        return
        [
            .. common.TypeOf is { } typeOf ? [new ListCell(new ListColumn(ListColumnKind.Section, common.Type, 0f), f => typeOf(f.Id) ?? string.Empty)] : (ListCell[])[],
            .. common.Points ? [By(ListColumnKind.Points, Text.ColumnPoints, f => Positive(f.Points))] : (ListCell[])[],
            .. followed ? [By(ListColumnKind.Status, Text.ColumnStatus, StatusOrder)] : (ListCell[])[],
            .. followed && common.Restoration
                ? [By(ListColumnKind.Restoration, Text.ColumnFadedCopy, f => f.Restoration switch { RestorationState.Complete => 0, RestorationState.Partial => 1, _ => null })] : (ListCell[])[],
            .. cells.Where(c => followed || c.Column.Heading != Text.ColumnProgress)
                .Select(c => c.Column.Group == Groupings.Expansion ? c with { Order = f => common.ExpansionOf(f.Id) } : c),
        ];
    }

    private static double? StatusOrder(RowFacts facts) => facts.Status switch { RowStatus.Owned => 0, RowStatus.Available => 1, RowStatus.Missing => 2, _ => null };

    /// <summary>R-951: nothing for 0.</summary>
    public static double? Positive(int? value) => value > 0 ? value : null;

    /// <summary>R-951, R-952: what has no value last in both directions; the order given breaks the ties.</summary>
    public static IReadOnlyList<T> Apply<T>(IEnumerable<T> rows, ListCell by, bool descending, Func<T, RowFacts> factsOf)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(by);
        ArgumentNullException.ThrowIfNull(factsOf);
        if (by.Order is { } order)
        {
            var numbers = rows.Select(r => (Row: r, Key: order(factsOf(r)))).OrderBy(r => r.Key is null);
            return [.. (descending ? numbers.ThenByDescending(r => r.Key) : numbers.ThenBy(r => r.Key)).Select(r => r.Row)];
        }

        var texts = rows.Select(r => (Row: r, Key: by.Value(factsOf(r)))).OrderBy(r => string.IsNullOrWhiteSpace(r.Key));
        return [.. (descending ? texts.ThenByDescending(r => r.Key, TextSearch.NameComparer) : texts.ThenBy(r => r.Key, TextSearch.NameComparer)).Select(r => r.Row)];
    }
}

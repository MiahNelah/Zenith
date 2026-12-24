using System.Text.RegularExpressions;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Search;

namespace CollectionTracker.Core.Overview;

/// <summary>Spec F101: the lists that have no sort of their own, sorted by what they show. Without sort, the rows as they came.</summary>
public static partial class RowOrder
{
    /// <summary>R-1020, R-1024: every line stays under its title, the sections follow their first line.</summary>
    public static IReadOnlyList<ItemRow> Items(IReadOnlyList<ItemRow> rows, IReadOnlyList<ListColumn> columns, HeadingSort sort)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(sort);
        if (Find(columns, sort) is not { } column)
        {
            return rows;
        }

        var ranks = Sorted(rows.Index().Where(r => !r.Item.IsHeader), r => KeyOf(r.Item, column), sort.Descending).Select((r, rank) => (r.Index, rank)).ToDictionary(r => r.Index, r => r.rank);
        return Moved(rows, r => r.IsHeader, ranks.GetValueOrDefault);
    }

    /// <summary>The lines by rank in each section, the sections by their best one; what has no title stays on top.</summary>
    private static List<T> Moved<T>(IReadOnlyList<T> rows, Func<T, bool> isHeader, Func<int, int> rankAt)
    {
        var blocks = new List<(T? Head, List<(T Row, int Rank)> Lines)> { (default, []) };
        foreach (var (index, row) in rows.Index())
        {
            if (isHeader(row))
            {
                blocks.Add((row, []));
            }
            else
            {
                blocks[^1].Lines.Add((row, rankAt(index)));
            }
        }

        static IEnumerable<T> Lines((T? Head, List<(T Row, int Rank)> Lines) block) => block.Lines.OrderBy(l => l.Rank).Select(l => l.Row);
        return [.. Lines(blocks[0]), .. blocks.Skip(1).OrderBy(b => b.Lines.Select(l => l.Rank).DefaultIfEmpty(int.MaxValue).Min()).SelectMany(b => Lines(b).Prepend(b.Head!))];
    }

    /// <summary>R-1024: the sections in the order of a list sorted before it was grouped.</summary>
    public static IReadOnlyList<T> Sections<T>(IReadOnlyList<T> grouped, Func<T, bool> isHeader, IReadOnlyList<T> sorted, Func<T, uint> idOf)
    {
        ArgumentNullException.ThrowIfNull(grouped);
        ArgumentNullException.ThrowIfNull(isHeader);
        ArgumentNullException.ThrowIfNull(sorted);
        ArgumentNullException.ThrowIfNull(idOf);
        var ranks = new Dictionary<uint, int>();
        foreach (var row in sorted.Where(r => !isHeader(r)))
        {
            ranks.TryAdd(idOf(row), ranks.Count);
        }

        return Moved(grouped, isHeader, i => ranks.TryGetValue(idOf(grouped[i]), out var rank) ? rank : int.MaxValue);
    }

    /// <summary>R-1023: the steps under their expansion. <paramref name="dated"/>: the names are in the order of the game.</summary>
    public static IReadOnlyList<ProgressRow> Progress(IReadOnlyList<ProgressRow> rows, IReadOnlyList<ListColumn> columns, HeadingSort sort, bool dated)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(sort);
        if (Find(columns, sort) is not { } column)
        {
            return rows;
        }

        var blocks = new List<(Ranked Head, List<Ranked> Steps)>();
        foreach (var (rank, row) in rows.Index())
        {
            if (row.Step && blocks.Count > 0)
            {
                blocks[^1].Steps.Add(new Ranked(row, rank));
            }
            else
            {
                blocks.Add((new Ranked(row, rank), []));
            }
        }

        Key Of(Ranked r) => column.Kind == ListColumnKind.Name ? dated ? new Key(r.Rank) : new Key(r.Row.Label)
            : r.Row.Percent == DisplayRows.Hidden ? default
            : column.Heading == Text.ColumnProgress ? new Key(r.Row.Ratio) : new Key(r.Row.Count);
        return [.. Sorted(blocks, b => Of(b.Head), sort.Descending).SelectMany(b => Sorted(b.Steps, Of, sort.Descending).Prepend(b.Head)).Select(r => r.Row)];
    }

    public static IReadOnlyList<PieceRow> Pieces(IReadOnlyList<PieceRow> rows, IReadOnlyList<ListColumn> columns, HeadingSort sort)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(sort);
        return Find(columns, sort) is { } column
            ? [.. Sorted(rows, r => column.Kind switch { ListColumnKind.Name => new Key(r.Name), ListColumnKind.Status => new Key((double)r.State), _ => new Key((double)r.Slot) }, sort.Descending)]
            : rows;
    }

    private sealed record Ranked(ProgressRow Row, int Rank);

    /// <summary>A number, or else a text; neither when there is nothing to compare.</summary>
    private readonly record struct Key(double? Number, string? Text = null)
    {
        public Key(string? text)
            : this(null, string.IsNullOrWhiteSpace(text) ? null : text)
        {
        }

        public bool Empty => Number is null && Text is null;
    }

    private static ListColumn? Find(IReadOnlyList<ListColumn> columns, HeadingSort sort) => columns.FirstOrDefault(c => c.Id == sort.Column);

    private static Key KeyOf(ItemRow row, ListColumn column) => row.Masked ? default : column.Kind switch // R-1022
    {
        ListColumnKind.Name => new Key(row.Name),
        ListColumnKind.Number => new Key(row.Number),
        ListColumnKind.Section => new Key(row.SectionLabel),
        ListColumnKind.Points => new Key(row.Points),
        ListColumnKind.Status => row.Status switch { RowStatus.Owned => new Key(0d), RowStatus.Available => new Key(1d), RowStatus.Missing => new Key(2d), _ => default },
        ListColumnKind.Restoration => row.Restoration switch { RestorationState.Complete => new Key(0d), RestorationState.Partial => new Key(1d), _ => default },
        ListColumnKind.Steps => row.Steps.Count == 0 ? default : row.Status == RowStatus.Unknown ? new Key((double)row.Steps.Count) : new Key((double)row.Steps.Count(s => s) / row.Steps.Count),
        _ => new Key(row.Cells.ElementAtOrDefault(column.Cell)),
    };

    /// <summary>R-1022: what has no value last in both directions; the order of the game breaks the ties.</summary>
    private static IEnumerable<T> Sorted<T>(IEnumerable<T> rows, Func<T, Key> keyOf, bool descending)
    {
        var keyed = rows.Select(r => (Row: r, Key: keyOf(r))).OrderBy(r => r.Key.Empty);
        var numbered = descending ? keyed.ThenByDescending(r => r.Key.Number) : keyed.ThenBy(r => r.Key.Number);
        return (descending ? numbered.ThenByDescending(r => r.Key.Text, Natural) : numbered.ThenBy(r => r.Key.Text, Natural)).Select(r => r.Row);
    }

    [GeneratedRegex(@"(?<=[0-9])[\s,.](?=[0-9]{3}(?![0-9]))", RegexOptions.CultureInvariant)]
    private static partial Regex Thousands { get; }

    [GeneratedRegex("[0-9]+|[^0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex Chunks { get; }

    /// <summary>R-1021: a number inside a text counts as a number: "9/10" before "10/10".</summary>
    private static readonly Comparer<string?> Natural = Comparer<string?>.Create((a, b) =>
    {
        var left = Chunks.Matches(Thousands.Replace(a ?? string.Empty, string.Empty));
        var right = Chunks.Matches(Thousands.Replace(b ?? string.Empty, string.Empty));
        for (var i = 0; i < Math.Min(left.Count, right.Count); i++)
        {
            var (x, y) = (left[i].Value, right[i].Value);
            var (digits, others) = (char.IsAsciiDigit(x[0]), char.IsAsciiDigit(y[0]));
            var order = digits != others ? (digits ? -1 : 1) : digits ? Numbers(x.TrimStart('0'), y.TrimStart('0')) : TextSearch.NameComparer.Compare(x, y);
            if (order != 0)
            {
                return order;
            }
        }

        return left.Count.CompareTo(right.Count);
    });

    private static int Numbers(string a, string b) => a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);
}

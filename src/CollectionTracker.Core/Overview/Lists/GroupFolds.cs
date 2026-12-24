using System.Globalization;

namespace CollectionTracker.Core.Overview;

/// <summary>Spec R-568: groups that open and close on a click.</summary>
public static class GroupFolds
{
    private const string Open = "- ";
    private const string Closed = "+ ";

    /// <summary>The group of a header, whatever its count and whether it is open.</summary>
    public static string Key(ItemRow header)
    {
        ArgumentNullException.ThrowIfNull(header);
        if (header.FoldKey is { } masked)
        {
            return masked; // R-933
        }

        var name = header.Expandable ? header.Name[Open.Length..] : header.Name;
        var count = name.LastIndexOf(" (", StringComparison.Ordinal);
        return count < 0 ? name : name[..count];
    }

    /// <summary>R-584. <paramref name="counted"/>: null for all.</summary>
    public static RowStatus State(IReadOnlyList<ItemRow> lines, Func<uint, bool>? counted) => StateOf([.. lines.Where(r => !r.Untracked)], counted); // R-1121

    private static RowStatus StateOf(IReadOnlyList<ItemRow> lines, Func<uint, bool>? counted)
        => lines.Count == 0 || lines.Any(r => r.Status == RowStatus.Unknown) ? RowStatus.Unknown
            : Counting(lines, counted).All(r => r.Status == RowStatus.Owned) ? RowStatus.Owned
            : lines.Any(r => r.Status == RowStatus.Available) ? RowStatus.Available
            : RowStatus.Missing;

    /// <summary>All the lines when none counts.</summary>
    private static List<ItemRow> Counting(IReadOnlyList<ItemRow> lines, Func<uint, bool>? counted)
    {
        var followed = lines.Where(r => !r.Untracked).ToList(); // R-1121
        return counted is null || followed.Where(r => counted(r.Id)).ToList() is not { Count: > 0 } some ? followed : some;
    }

    private static IEnumerable<(ItemRow? Header, List<ItemRow> Lines)> Split(IReadOnlyList<ItemRow> rows)
    {
        ItemRow? header = null;
        var lines = new List<ItemRow>();
        foreach (var row in rows)
        {
            if (row.IsHeader)
            {
                yield return (header, lines);
                (header, lines) = (row, []);
            }
            else
            {
                lines.Add(row);
            }
        }

        yield return (header, lines);
    }

    /// <summary>R-584: the state of each group.</summary>
    public static IReadOnlyDictionary<string, RowStatus> States(IReadOnlyList<ItemRow> rows, Func<uint, bool>? counted)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return Split(rows).Where(g => g.Header is not null).GroupBy(g => Key(g.Header!), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => State([.. g.SelectMany(x => x.Lines)], counted), StringComparer.Ordinal);
    }

    /// <summary>What a click on a title does to the set of the open, or closed, groups.</summary>
    public static void Switch(ISet<string> groups, ItemRow header)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var key = Key(header);
        if (!groups.Remove(key))
        {
            groups.Add(key);
        }
    }

    /// <summary>R-610: every group is open but the <paramref name="closed"/> ones.</summary>
    public static IReadOnlyList<ItemRow> Fold(IReadOnlyList<ItemRow> rows, IReadOnlySet<string> closed, bool all)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(closed);
        return Apply(rows, rows.Where(r => r.IsHeader).Select(Key).Where(k => !closed.Contains(k)).ToHashSet(StringComparer.Ordinal), all, false);
    }

    /// <param name="progress">Headers count what is done ("done / all") instead of the lines.</param>
    public static IReadOnlyList<ItemRow> Apply(IReadOnlyList<ItemRow> rows, IReadOnlySet<string> open, bool all, bool progress, Func<uint, bool>? counted = null, IReadOnlyDictionary<string, RowStatus>? states = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(open);
        var result = new List<ItemRow>();
        foreach (var (header, lines) in Split(rows))
        {
            if (header is null)
            {
                result.AddRange(lines); // before any header
                continue;
            }

            var key = Key(header);
            var shown = all || open.Contains(key);
            var followed = progress ? Counting(lines, counted) : lines;
            var told = progress && followed.Count > 0; // R-1121: nothing followed, only how many there are
            var counting = told ? followed : lines;
            var total = counting.Count.ToString(CultureInfo.InvariantCulture);
            var count = told ? $"{counting.Count(r => r.Status == RowStatus.Owned).ToString(CultureInfo.InvariantCulture)} / {total}" : total;
            result.Add(header with
            {
                Name = $"{(shown ? Open : Closed)}{(header.FoldKey is null ? key : header.Name)} ({count})", Expandable = true, Status = states?.GetValueOrDefault(key, RowStatus.Unknown) ?? header.Status,
            });
            if (shown)
            {
                result.AddRange(lines);
            }
        }

        return result;
    }
}

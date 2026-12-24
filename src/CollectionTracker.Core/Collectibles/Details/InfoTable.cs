using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-851: a column. <see cref="At"/>: where it starts, from 0 to 1; <see cref="Plain"/>: a line without table shows it as well.</summary>
public sealed record InfoColumn(Text Heading, float At, bool Plain = false)
{
    /// <summary>R-862: only said under the cursor.</summary>
    public bool Hidden { get; init; }

    /// <summary>R-1134: the last column, against the right side.</summary>
    public bool End { get; init; }
}

/// <summary>Spec F83: a section made of columns.</summary>
public static class InfoTable
{
    private const float IconRoom = 28f;
    private const float StatusRoom = 94f;
    private const float Space = 8f; // between two columns
    private const float Slack = 6f; // R-883: a heading that ends at the right of its room

    /// <summary>The title with the headings of the columns, then the lines; without anything more than a plain line says, no table.</summary>
    public static IReadOnlyList<QuestInfoRow> Section(string title, IReadOnlyList<InfoColumn> columns, IReadOnlyList<(QuestInfoRow Row, IReadOnlyList<InfoCell> Cells)> lines, Language language)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(lines);
        var head = new QuestInfoRow(title) { IsHeader = true };
        var used = Enumerable.Range(0, columns.Count).Where(i => !columns[i].Hidden && lines.Any(l => !string.IsNullOrWhiteSpace(l.Cells[i].Text) || l.Cells[i].Icon != 0 || l.Cells[i].Tags.Count > 0)).ToList();
        if (used.All(i => columns[i].Plain))
        {
            return [head, .. lines.Select(l => l.Row)];
        }

        InfoCell At(InfoCell cell, int rank) => cell with { Text = cell.Text.Trim(), At = rank == 0 ? 0f : columns[used[rank]].At, Number = columns[used[rank]].Heading == Text.ColumnQuantity || columns[used[rank]].End, End = columns[used[rank]].End };
        return
        [
            head with { Cells = [.. used.Select((u, i) => At(new InfoCell(Loc.Get(language, columns[u].Heading)), i))] },
            .. lines.Select(l =>
            {
                InfoCell[] cells = [.. used.Select((u, i) => At(l.Cells[u], i))];
                return l.Row with
                {
                    Cells = cells,
                    Tooltip = l.Row.Tooltip ?? ((l.Row.ItemId | l.Row.ActionId) == 0 && columns.Zip(l.Cells).Any(c => c.First.Hidden && !string.IsNullOrWhiteSpace(c.Second.Text))
                        ? string.Join("\n", columns.Zip(l.Cells).Where(c => !string.IsNullOrWhiteSpace(c.Second.Text)).Select(c => $"{Loc.Get(language, c.First.Heading)} : {c.Second.Text.Trim()}"))
                        : null),
                };
            }),
        ];
    }

    /// <summary>R-866, R-867: the cells of a page this wide, from what its texts measure.</summary>
    public static IReadOnlyList<QuestInfoRow> Fit(IReadOnlyList<QuestInfoRow> rows, Func<string, float> measure, float width)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(measure);
        var fitted = rows.Any(r => r.Wraps) ? [.. rows.SelectMany(r => r.Wraps ? Wrap(r.Value, measure, width).Select(l => new QuestInfoRow(string.Empty, l) { Compact = true }) : [r])] : rows.ToArray();
        for (var first = 0; first < fitted.Length; first++)
        {
            if (fitted[first].Cells is not { } headings) // R-871: mostly a title
            {
                continue;
            }

            var after = first + 1;
            while (after < fitted.Length && fitted[after] is { IsHeader: false } line && (line.Cells is null || line.Cells.Count == headings.Count))
            {
                after++;
            }

            var table = Enumerable.Range(first, after - first).Where(i => fitted[i].Cells is not null).ToList();
            var needs = headings.Select((_, c) => table.Max(i => WidthOf(fitted[i].Cells![c], measure)) + Space).ToArray();
            var right = Math.Max(0f, table.Min(i => Right(fitted[i], width)));
            float[] usual = [.. headings.Select(h => h.At * width)];
            var state = 0f;
            float[] starts;
            if (headings[^1].End) // R-1134: the others, the state, then the last one
            {
                state = table.Exists(i => HasState(fitted[i])) ? StatusRoom : 0f;
                var last = table.Exists(i => fitted[i].Cells![^1].Tags.Count > 0) ? Math.Min(needs[^1] - Space, right - state) // R-1170: never cut
                    : Math.Min(needs[^1] - Space, Math.Max(right - state - needs[..^1].Sum(), (right - state) / 2f));
                starts = [.. Starts(usual[..^1], needs[..^1], Math.Max(0f, right - last - state - Space)), Math.Max(0f, right - last)];
            }
            else
            {
                starts = Starts(usual, needs, right);
            }

            foreach (var i in table)
            {
                fitted[i] = Placed(fitted[i], headings, starts, needs, right, state, measure);
            }

            first = after - 1;
        }

        return fitted;
    }

    /// <summary>R-1300: cut between two words, or inside one that is wider than the page (Japanese has no spaces).</summary>
    public static IReadOnlyList<string> Wrap(string text, Func<string, float> measure, float width)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(measure);
        var lines = new List<string>();
        foreach (var paragraph in text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var line = string.Empty;
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var longer = line.Length == 0 ? word : $"{line} {word}";
                if (measure(longer) <= width)
                {
                    line = longer;
                    continue;
                }

                if (line.Length > 0)
                {
                    lines.Add(line);
                }

                line = word;
                while (line.Length > 1 && measure(line) > width)
                {
                    var end = 1;
                    while (end + 1 < line.Length && measure(line[..(end + 1)]) <= width)
                    {
                        end++;
                    }

                    end += char.IsHighSurrogate(line[end - 1]) ? 1 : 0;
                    lines.Add(line[..end]);
                    line = line[end..];
                }
            }

            if (line.Length > 0)
            {
                lines.Add(line);
            }
        }

        return lines;
    }

    private const float TagSpace = 10f; // R-1170: between two parts of a price

    private static float WidthOf(InfoCell cell, Func<string, float> measure)
        => cell.Tags.Count > 0 ? cell.Tags.Sum(t => TagWidth(t, measure) + TagSpace) - TagSpace
            : MathF.Ceiling(measure(cell.Text)) + (cell.Icon == 0 ? 0f : IconRoom) + (cell.Number ? Slack : 0f);

    private static float TagWidth(PriceTag tag, Func<string, float> measure) => IconRoom + MathF.Ceiling(measure(tag.Count));

    /// <summary>R-1170, R-1362: one after the other.</summary>
    public static IReadOnlyList<PriceTag> Aligned(IReadOnlyList<PriceTag> tags, Func<string, float> measure, float start = 0f)
    {
        ArgumentNullException.ThrowIfNull(tags);
        ArgumentNullException.ThrowIfNull(measure);
        var placed = new List<PriceTag>();
        var left = start;
        foreach (var tag in tags)
        {
            var width = TagWidth(tag, measure);
            placed.Add(tag with { Left = left, Width = width });
            left += width + TagSpace;
        }

        return placed;
    }

    /// <summary>R-866: a text that fits in its room, ended by "…" when it was cut.</summary>
    public static string Shorten(string text, float room, Func<string, float> measure)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(measure);
        if (text.Length == 0 || measure(text) <= room)
        {
            return text;
        }

        string Cut(int length) => text[..(length > 0 && char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)].TrimEnd() + "…";
        var (fits, over) = (-1, text.Length); // the longest start that fits
        while (over - fits > 1)
        {
            var middle = (fits + over) / 2;
            (fits, over) = measure(Cut(middle)) <= room ? (middle, over) : (fits, middle);
        }

        return fits < 0 ? string.Empty : Cut(fits);
    }

    private static QuestInfoRow Placed(QuestInfoRow row, IReadOnlyList<InfoCell> headings, float[] starts, float[] needs, float right, float state, Func<string, float> measure)
    {
        var cells = row.Cells!.Select((c, i) =>
        {
            var room = Math.Max(0f, (i + 1 < starts.Length ? starts[i + 1] : right) - starts[i] - (i + 1 < starts.Length ? Space : 0f) - (i + 2 == starts.Length ? state : 0f));
            room = c.Number ? Math.Min(room, needs[i] - Space) : room; // R-867: as wide as the longest one
            return c with { Left = starts[i], Room = room, Text = Shorten(c.Text, room - (c.Icon == 0 ? 0f : IconRoom), measure), Tags = c.Tags.Count == 0 ? c.Tags : Aligned(c.Tags, measure) };
        }).ToArray();
        var cut = !row.IsHeader && row.Tooltip is null && (row.ItemId | row.ActionId) == 0 && cells.Zip(row.Cells!).Any(c => c.First.Text != c.Second.Text);
        return row with
        {
            Cells = cells,
            Tooltip = cut ? string.Join("\n", headings.Zip(row.Cells!).Where(c => c.Second.Text.Length > 0).Select(c => $"{c.First.Text} : {c.Second.Text}")) : row.Tooltip,
        };
    }

    private static bool HasState(QuestInfoRow row) => row.Status is not (null or RowStatus.Unknown);

    /// <summary>R-1134: the state is before a column that ends the line.</summary>
    private static float Right(QuestInfoRow row, float width) => width - (row.Place is null ? 0f : IconRoom) - (HasState(row) && row.Cells is not [.., { End: true }] ? StatusRoom : 0f);

    /// <summary>The usual places when every text fits, else the short columns keep what they need and the long ones share the rest.</summary>
    private static float[] Starts(float[] usual, float[] needs, float right)
    {
        if (!needs.Where((n, i) => i + 1 < needs.Length ? usual[i] + n > Math.Min(right, usual[i + 1]) : usual[i] + n - Space > right).Any())
        {
            return usual;
        }

        var widths = new float[needs.Length];
        var room = right;
        var left = needs.Length;
        foreach (var i in Enumerable.Range(0, needs.Length).OrderBy(i => needs[i]))
        {
            widths[i] = Math.Min(needs[i], room / left--);
            room -= widths[i];
        }

        var starts = new float[needs.Length];
        for (var i = 1; i < starts.Length; i++)
        {
            starts[i] = starts[i - 1] + widths[i - 1] + (Math.Max(0f, room) / starts.Length); // what is left goes between them
        }

        return starts;
    }
}

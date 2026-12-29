namespace Zenith.Core.Collectibles;

/// <summary>R-811: where each row of a page is, from the top of the page.</summary>
public sealed record InfoPlan(IReadOnlyList<float> Tops, IReadOnlyList<float> Heights, float Total, IReadOnlyList<bool> Titles);

/// <summary>Spec F79: rows of several heights.</summary>
public static class InfoHeights
{
    public const float Row = 26f;
    public const float Compact = 18f;
    public const float Gap = 8f;

    /// <summary>R-1931: a line of icons.</summary>
    public const float Slots = 38f;

    /// <summary>R-2113.</summary>
    public const float Reminder = 36f;

    /// <summary>R-851: the headings of the columns, under a title.</summary>
    public const float Headings = 18f;

    /// <summary>R-1671: the lines of a description in sight, the others are scrolled to: fewer where the page has more to show.</summary>
    public static int TextLines(InfoKind page) => page switch
    {
        InfoKind.Fish => 3,
        InfoKind.Route => 14, // R-1901: nothing else is on its page
        InfoKind.Item or InfoKind.Recipe or InfoKind.Workshop => 4,
        _ => 6, // R-1344
    };

    public static InfoPlan Plan(IReadOnlyList<QuestInfoRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var tops = new float[rows.Count];
        var heights = new float[rows.Count];
        var y = 0f;
        for (var i = 0; i < rows.Count; i++)
        {
            y += i > 0 && rows[i].IsHeader && !rows[i - 1].IsHeader ? Gap : 0f;
            tops[i] = y;
            heights[i] = rows[i].IsHeader ? (rows[i].Cells is null ? Row : rows[i].Label.Length == 0 ? Headings : Row + Headings) : rows[i].Slots is not null ? Slots : rows[i].Reminder is not null ? Reminder : rows[i].Compact ? Compact : Row;
            y += heights[i];
        }

        return new InfoPlan(tops, heights, y, [.. rows.Select(r => r.IsHeader)]);
    }

    /// <summary>R-812: the rows shown at a scroll position: only whole ones, at least one, and no title without its content (R-850).</summary>
    public static (int First, int Count) Window(InfoPlan plan, float scroll, float height)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var rows = plan.Tops.Count;
        if (rows == 0)
        {
            return (0, 0);
        }

        var (first, after) = (0, rows - 1); // the first row that starts at the position or under it, else the last
        while (first < after)
        {
            var middle = (first + after) / 2;
            if (plan.Tops[middle] >= scroll)
            {
                after = middle;
            }
            else
            {
                first = middle + 1;
            }
        }

        var count = 1;
        while (first + count < rows && plan.Tops[first + count] + plan.Heights[first + count] - plan.Tops[first] <= height)
        {
            count++;
        }

        while (count > 1 && first + count < rows && plan.Titles[first + count - 1])
        {
            count--;
        }

        return (first, count);
    }
}

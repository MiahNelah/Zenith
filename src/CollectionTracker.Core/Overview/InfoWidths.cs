using CollectionTracker.Core.Collectibles;

namespace CollectionTracker.Core.Overview;

/// <summary>R-1335: how wide the details window is.</summary>
public static class InfoWidths
{
    public const float Whole = 560f;
    public const float Slight = 440f;

    private const float Room = Slight - 50f; // the borders, the margins and the bar
    private const float Letter = 6.8f; // of the lines' text, on average
    private const float IconRoom = 28f;
    private const float StateRoom = 94f;
    private const float Space = 8f;
    private const float LabelRoom = 110f;
    private const int MaxLines = 8;

    /// <param name="buttons">The page has categories.</param>
    /// <param name="top">What stays.</param>
    /// <param name="rows">Title included.</param>
    public static float Of(bool buttons, IReadOnlyList<QuestInfoRow> top, IReadOnlyList<QuestInfoRow> rows)
    {
        ArgumentNullException.ThrowIfNull(top);
        ArgumentNullException.ThrowIfNull(rows);
        var lines = rows.Skip(1).Where(r => !r.Wraps).ToList();
        return buttons || lines.Count(r => !r.IsHeader) > MaxLines || top.Any(r => LabelRoom + Wide(r.Value, r.Icon) > Room) || !Fits(lines) ? Whole : Slight;
    }

    private static float Wide(string text, uint icon) => (text.Length * Letter) + (icon == 0 ? 0f : IconRoom);

    /// <summary>A table needs the widest cell of each of its columns.</summary>
    private static bool Fits(IReadOnlyList<QuestInfoRow> lines)
    {
        var columns = new List<float>();
        foreach (var line in lines)
        {
            if (line.IsHeader)
            {
                columns.Clear();
            }

            var state = string.IsNullOrEmpty(line.StatusText) ? 0f : StateRoom;
            if (line.Cells is not { } cells)
            {
                if (Wide(line.Label + line.Value, line.Icon) + state > Room)
                {
                    return false;
                }

                continue;
            }

            for (var i = 0; i < cells.Count; i++)
            {
                var wide = (line.IsHeader && i == 0 ? Wide(line.Label, 0) : cells[i].Tags.Count > 0 ? cells[i].Tags.Sum(t => Wide(t.Count, 1)) : Wide(cells[i].Text, cells[i].Icon)) + Space;
                if (i < columns.Count)
                {
                    columns[i] = Math.Max(columns[i], wide);
                }
                else
                {
                    columns.Add(wide);
                }
            }

            if (columns.Sum() + state > Room)
            {
                return false;
            }
        }

        return true;
    }
}

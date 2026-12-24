using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1171: the search of a page.</summary>
public static class InfoSearch
{
    /// <summary>The lines whose name, or what is to be given for them, has the text; a title stays with one of its lines.</summary>
    public static IReadOnlyList<QuestInfoRow> Keep(IReadOnlyList<QuestInfoRow> rows, string? search, Language language, OtherNames? others = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var text = TextSearch.Clean(search);
        if (text.Length == 0)
        {
            return rows;
        }

        var kept = new List<QuestInfoRow>();
        QuestInfoRow? title = null;
        foreach (var row in rows)
        {
            if (row.IsHeader)
            {
                title = row;
            }
            else if (Has(row, text) || others?.HasItem(row.ItemId, text) == true || others?.Has(CollectibleKind.Quest, row.Quest, text) == true) // R-1440
            {
                if (title is not null)
                {
                    kept.Add(title);
                    title = null;
                }

                kept.Add(row);
            }
        }

        return kept.Count > 0 ? kept : [new QuestInfoRow(string.Empty, Loc.Get(language, Text.NoResults))];
    }

    private static bool Has(QuestInfoRow row, string text)
        => TextSearch.Contains(row.Value, text) || (row.Cells is [var first, ..] && TextSearch.Contains(first.Text, text)) || row.Cells?.Any(c => c.Tags.Any(t => TextSearch.Contains(t.Name, text))) == true;
}

/// <summary>R-1172: the state of a quest told by the colour of its name.</summary>
public static class QuestTints
{
    public static IReadOnlyList<QuestInfoRow> Apply(IReadOnlyList<QuestInfoRow> rows, bool coloured)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return !coloured ? rows : [.. rows.Select(r => r is { IsHeader: false, Status: { } status and not RowStatus.Unknown } ? Told(r, status) : r)];
    }

    /// <summary>R-1210: a count, such as « 3 / 12 », says more than a colour: it stays.</summary>
    private static bool Counts(string? state) => state?.Any(char.IsDigit) == true;

    private static QuestInfoRow Told(QuestInfoRow row, RowStatus status) => Counts(row.StatusText) ? row with { Tint = status } : row with { Tint = status, Status = RowStatus.Unknown, StatusText = string.Empty, Tooltip = Hint(row.Tooltip ?? ((row.ItemId | row.ActionId) != 0 ? null : row.Cells is [var first, ..] ? first.Text : row.Value), row.StatusText) };

    /// <summary>The state in words, under the cursor.</summary>
    public static string Hint(string? tooltip, string? state) => string.Join("\n", new[] { tooltip, state }.Where(t => !string.IsNullOrWhiteSpace(t)));
}

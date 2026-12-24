using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1340: the texts of the community as a table: "Azulmagia - La Grande Mascarade n°25" has a name and a detail.</summary>
public static class ToldRows
{
    private const string Separator = " - ";
    private const int LongText = 50;

    private static readonly HashSet<string> Duties = new(StringComparer.OrdinalIgnoreCase) { "Dungeon", "Trial", "Raid", "Chaotic Raid", "V&C Dungeon", "Deep Dungeon", "Treasure Hunt" };

    /// <param name="category">That of the sources, in English.</param>
    /// <param name="lines">Each with the whole text as its value.</param>
    public static IReadOnlyList<QuestInfoRow> Of(string title, string category, IReadOnlyList<QuestInfoRow> lines, Language language)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(lines);
        var parts = lines.Select(l => PartsOf(l.Value)).ToList();
        var cut = parts.Exists(p => p.Second.Length > 0 || p.Third.Length > 0);
        var sale = parts.Exists(p => p.Third.Length > 0);
        bool IsPhrase(QuestInfoRow line) => Alone(line) && line.Value.Trim().Length > 0 && (line.Value.Length > LongText || Sources.SourceCategories.Comparer.Equals(category, "Other"));
        return InfoTable.Section(
            title,
            [
                new(sale ? Text.OriginShop : Duties.Contains(category) ? Text.OriginDuty : Text.ColumnName, 0f, true),
                new(sale ? Text.InfoPlace : Text.ColumnDetail, 0.4f),
                new(Text.ColumnPrice, 0.7f),
            ],
            [.. lines.Zip(parts, (l, p) => (cut ? l with { Tooltip = (l.ItemId | l.ActionId) == 0 && p.First != l.Value ? l.Value : l.Tooltip } : IsPhrase(l) ? l with { Wraps = true, Phrase = lines.Count == 1 } : l,
                (IReadOnlyList<InfoCell>)[new InfoCell(p.First, l.Icon), new InfoCell(p.Second), new InfoCell(p.Third)]))],
            language);
    }

    /// <summary>R-1375: the only source of a line, short enough for the top of its page; null when it needs its table.</summary>
    /// <param name="category">That of the source, in English, and in words.</param>
    /// <param name="line">With the whole text as its value.</param>
    public static QuestInfoRow? Obtained((string Key, string Name) category, QuestInfoRow line, Language language)
    {
        ArgumentNullException.ThrowIfNull(line);
        var text = line.Value.Trim();
        if (text.Length > LongText || PartsOf(text) is not { Second.Length: 0, Third.Length: 0 })
        {
            return null;
        }

        var name = category.Name.Trim();
        var told = Sources.SourceCategories.Comparer.Equals(category.Key, "Other") && text.Length > 0 ? text
            : text.Length == 0 || text.Equals(name, StringComparison.OrdinalIgnoreCase) ? name
            : name.Length == 0 ? text : $"{name} ({text})";
        return told.Length == 0 ? null : line with { Label = Loc.Get(language, Text.ColumnObtained), Value = told };
    }

    /// <summary>R-1343.</summary>
    public static (QuestInfoRow? Phrase, IReadOnlyList<QuestInfoRow> Others) Apart(IReadOnlyList<QuestInfoRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        for (var i = 1; i < rows.Count; i++)
        {
            if (rows[i].Phrase && rows[i - 1].IsHeader)
            {
                return (rows[i] with { Label = rows[i - 1].Label }, [.. rows.Take(i - 1), .. rows.Skip(i + 1)]);
            }
        }

        return (null, rows);
    }

    private static bool Alone(QuestInfoRow line) => line.Inside is null && line.Place is null && (line.Quest | line.ItemId | line.Icon) == 0;

    /// <summary>What comes last is a price when it starts with a number: "Eschina - L'Étendue de Rhalgr - 6 cornes d'Ixion".</summary>
    internal static (string First, string Second, string Third) PartsOf(string text)
    {
        var parts = text.Split(Separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length < 2 ? (text.Trim(), string.Empty, string.Empty)
            : char.IsAsciiDigit(parts[^1][0]) ? (parts[0], string.Join(Separator, parts[1..^1]), parts[^1])
            : (parts[0], string.Join(Separator, parts[1..]), string.Empty);
    }
}

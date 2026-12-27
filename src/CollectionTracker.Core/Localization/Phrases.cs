using CollectionTracker.Core.Collectibles;

namespace CollectionTracker.Core.Localization;

/// <summary>Specs R-1473, R-1481: the lines of the sheets from the client's language to another one. Used from one thread.</summary>
public sealed class Phrases
{
    /// <summary>What joins names in a line, the longest first.</summary>
    private static readonly string[] Joints = ["\n", " — ", " – ", " · ", " : ", " / ", ": ", "; ", ", ", " (", "（", "、"];
    private static readonly string[] Ends = [")", "）"];

    private readonly NameTable table;
    private readonly Language language;
    private readonly HashSet<string> labels; // R-1491: those of the plugin stay in the client's language
    private readonly Dictionary<string, string> known = new(StringComparer.Ordinal); // the lines are made again and again

    /// <param name="language">The one to tell.</param>
    public Phrases(NameTable table, Language language)
    {
        ArgumentNullException.ThrowIfNull(table);
        (this.table, this.language) = (table, language);
        labels = Enum.GetValues<Text>().Select(t => Loc.Get(table.Client, t)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static bool IsJoined(string text) => Joints.Any(j => text?.IndexOf(j, StringComparison.Ordinal) > 0);

    /// <summary>R-1481: by the numbers of the line, surer than its text, which something else may have; else by its text.</summary>
    private string Of(string text, params ReadOnlySpan<NameKey?> keys)
    {
        var clean = NameTable.Clean(text);
        if (clean.Length > 0)
        {
            foreach (var key in keys)
            {
                if ((table.Of(key, clean, language) ?? (key is { Sheet: NameKeys.Person } person ? table.Of(person with { Column = 1 }, clean, language) : null)) is { } name) // or what someone does
                {
                    return Names.Capitalize(name)!;
                }
            }
        }

        return Of(text);
    }

    /// <summary>The name at the top of a page.</summary>
    public string Title(InfoTarget page, string name) => Of(name, NameKeys.Of(page));

    /// <summary>R-1482: a line of a tab.</summary>
    public string Line(CollectibleKind kind, uint id, string name) => Of(name, NameKeys.Of(kind, id));

    public string Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!text.Any(char.IsLetter))
        {
            return text;
        }

        if (!known.TryGetValue(text, out var found))
        {
            known[text] = found = Find(text);
        }

        return found;
    }

    private string Find(string text)
    {
        var clean = NameTable.Clean(text);
        if (labels.Contains(clean) || table.IsTold(clean, language))
        {
            return text;
        }

        if (table.Find(clean, language) is { } name)
        {
            return char.IsUpper(clean[0]) ? Names.Capitalize(name)! : name;
        }

        if (AfterCount(text) is > 0 and var start) // « 3x », « 1 000x »
        {
            return text[..start] + Of(text[start..]);
        }

        foreach (var joint in Joints)
        {
            if (text.IndexOf(joint, StringComparison.Ordinal) is > 0 and var at)
            {
                return Of(text[..at]) + joint + Of(text[(at + joint.Length)..]);
            }
        }

        return Ends.FirstOrDefault(e => text.Length > e.Length && text.EndsWith(e, StringComparison.Ordinal)) is { } end ? Of(text[..^end.Length]) + end : text;
    }

    private static int AfterCount(string text)
    {
        var at = 0;
        while (at < text.Length && (char.IsDigit(text[at]) || (at > 0 && (char.IsWhiteSpace(text[at]) || text[at] is '.' or ',' or '’'))))
        {
            at++;
        }

        if (at == 0 || at >= text.Length || text[at] is not ('x' or '×'))
        {
            return 0;
        }

        do
        {
            at++;
        }
        while (at < text.Length && char.IsWhiteSpace(text[at]));
        return at < text.Length ? at : 0;
    }

    private string? Maybe(string? text) => text is null ? null : Of(text);

    private static NameKey? ItemKey(uint item) => item == 0 ? null : new NameKey(NameKeys.Item, item);

    private static NameKey? QuestKey(uint quest) => quest == 0 ? null : new NameKey(NameKeys.Quest, quest);

    private static NameKey? ZoneKey(QuestPlace? place) => place is { Territory: not 0 } ? new NameKey(NameKeys.Zone, place.Territory) : null;

    /// <summary>The links keep their names: they lead to the main window.</summary>
    /// <param name="page">The one that has the line: its first lines tell its own name.</param>
    public QuestInfoRow Row(QuestInfoRow row, InfoTarget? page = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        ReadOnlySpan<NameKey?> keys = [QuestKey(row.Quest), NameKeys.Of(row.Inside), ItemKey(row.ItemId), ZoneKey(row.Place), NameKeys.Of(page)];
        return row with
        {
            Label = Of(row.Label, keys),
            Value = Of(row.Value, keys),
            Name = row.Name is { } named ? Of(named, keys) : null,
            Tooltip = Maybe(row.Tooltip),
            StatusText = Maybe(row.StatusText),
            Beside = row.Beside is { } beside ? Row(beside, page) : null,
            Place = Place(row.Place),
            Cells = row.Cells is { } cells ? Cells(cells, keys) : null,
        };
    }

    private InfoCell[] Cells(IReadOnlyList<InfoCell> cells, ReadOnlySpan<NameKey?> keys)
    {
        var made = new InfoCell[cells.Count];
        for (var i = 0; i < made.Length; i++)
        {
            made[i] = cells[i] with { Text = Of(cells[i].Text, keys), Tags = [.. cells[i].Tags.Select(t => t with { Name = Of(t.Name, ItemKey(t.Item)) })] };
        }

        return made;
    }

    private QuestPlace? Place(QuestPlace? place) => place is null ? null : place with { Giver = Maybe(place.Giver), Zone = place.Zone is { } zone ? Of(zone, ZoneKey(place)) : null };

    public IReadOnlyList<QuestInfoRow> Rows(IReadOnlyList<QuestInfoRow> rows, InfoTarget? page = null) => [.. rows.Select(r => Row(r, page))];

    public QuestCard? Card(QuestCard? card) => card is null ? null : card with { Rows = Rows(card.Rows), Place = Place(card.Place) };

    public ChainView? Chain(ChainView? view)
        => view is null ? null : new ChainView([.. view.Rows.Select(r => r with { Name = Of(r.Name, QuestKey(r.Id)), Detail = Of(r.Detail), Tooltip = Of(r.Tooltip) })]);
}

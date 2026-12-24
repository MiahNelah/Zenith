using CollectionTracker.Core.Collectibles;

namespace CollectionTracker.Core.Localization;

/// <summary>Spec R-1473: the names of the game from the client's language to another one.</summary>
public sealed class Phrases
{
    /// <summary>What joins names in a line, the longest first.</summary>
    private static readonly string[] Joints = ["\n", " — ", " – ", " · ", " : ", " / ", ": ", "; ", ", ", " (", "（", "、"];
    private static readonly string[] Ends = [")", "）"];

    private readonly Dictionary<string, string> names = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> told = new(StringComparer.OrdinalIgnoreCase); // already in the other language
    private readonly Dictionary<string, string> known = new(StringComparer.Ordinal); // the lines are made again and again

    /// <param name="pairs">The first of a name wins.</param>
    /// <param name="people">After them: someone may be called as anything is in another language.</param>
    public Phrases(IEnumerable<(string? From, string? To)> pairs, Language language, IEnumerable<(string? From, string? To)>? people = null)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        foreach (var (from, to, person) in pairs.Select(p => (p.From, p.To, false)).Concat((people ?? []).Select(p => (p.From, p.To, true))))
        {
            if (Clean(from) is { Length: > 1 } name && Clean(to) is { Length: > 0 } other)
            {
                names.TryAdd(name, other);
                if (!person)
                {
                    told.Add(other);
                }
            }
        }

        told.UnionWith(Enum.GetValues<Text>().Select(t => Loc.Get(language, t)));
    }

    public int Count => names.Count;

    /// <summary>The two names of what a line leads to, by its number: surer than its text, which something else may have. Null for nothing.</summary>
    public Func<InfoTarget?, uint, (string From, string To)?> Exact { get; init; } = (_, _) => null;

    private string Of(string text, (string From, string To)? exact)
        => exact is { } own && Clean(own.To).Length > 0 && string.Equals(Clean(own.From), Clean(text), StringComparison.OrdinalIgnoreCase) ? Names.Capitalize(Clean(own.To))! : Of(text);

    /// <summary>The name at the top of a page.</summary>
    public string Title(InfoTarget page, string name) => Of(name, Exact(page, 0));

    /// <summary>Without the German endings nor the symbols of the quests.</summary>
    private static string Clean(string? text)
        => text is null ? string.Empty : text.Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal).Trim('\uE0BE', '\uE0BF', ' ');

    /// <summary>The ending of a German adjective, by the gender of its name.</summary>
    public static string German(string text, int gender)
        => text?.Replace("[a]", gender switch { 0 => "er", 1 => "e", 2 => "es", _ => string.Empty }, StringComparison.Ordinal) ?? string.Empty;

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
        var clean = Clean(text);
        if (told.Contains(clean))
        {
            return text;
        }

        if (names.TryGetValue(clean, out var name))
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

    /// <summary>The links keep their names: they lead to the main window.</summary>
    public QuestInfoRow Row(QuestInfoRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var exact = Exact(row.Inside, row.Quest);
        return row with
        {
            Label = Of(row.Label, exact),
            Value = Of(row.Value, exact),
            Name = row.Name is { } named ? Of(named, exact) : null,
            Tooltip = Maybe(row.Tooltip),
            StatusText = Maybe(row.StatusText),
            Beside = row.Beside is { } beside ? Row(beside) : null,
            Place = Place(row.Place),
            Cells = row.Cells is { } cells ? [.. cells.Select(c => c with { Text = Of(c.Text, exact), Tags = [.. c.Tags.Select(t => t with { Name = Of(t.Name) })] })] : null,
        };
    }

    private QuestPlace? Place(QuestPlace? place) => place is null ? null : place with { Giver = Maybe(place.Giver), Zone = Maybe(place.Zone) };

    public IReadOnlyList<QuestInfoRow> Rows(IReadOnlyList<QuestInfoRow> rows) => [.. rows.Select(Row)];

    public QuestCard? Card(QuestCard? card) => card is null ? null : card with { Rows = Rows(card.Rows), Place = Place(card.Place) };

    public ChainView? Chain(ChainView? view)
        => view is null ? null : new ChainView([.. view.Rows.Select(r => r with { Name = Of(r.Name, Exact(null, r.Id)), Detail = Of(r.Detail), Tooltip = Of(r.Tooltip) })]);
}

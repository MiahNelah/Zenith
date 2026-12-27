using Zenith.Core.Collectibles;

namespace Zenith.Core.Localization;

/// <summary>Spec R-1480: a line of a sheet of the game; its first name is column 0.</summary>
public readonly record struct NameKey(string Sheet, uint Row, int Column = 0);

/// <summary>One name in the four languages.</summary>
public sealed record LanguageNames(string? English, string? French, string? German, string? Japanese)
{
    public string? this[Language language] => language switch
    {
        Language.French => French,
        Language.German => German,
        Language.Japanese => Japanese,
        _ => English,
    };
}

/// <param name="Person">Someone may be called as anything is in another language: such a name never tells that a text is already translated.</param>
public sealed record NameLine(NameKey Key, LanguageNames Names, bool Person = false);

/// <summary>Specs F158, F161: the number of a line → its names. Made once, then only read, from any thread.</summary>
public sealed class NameTable
{
    private static readonly Language[] All = Enum.GetValues<Language>();

    private readonly PackedTexts texts;
    private readonly int[][] names = new int[All.Length][]; // by language, then by record: the text, -1 for none
    private readonly Dictionary<(string Sheet, int Column), (uint[] Rows, int[] Records)> lines = [];
    private readonly TextIndex byName; // in the client's language → the record
    private readonly TextIndex[] told = new TextIndex[All.Length];

    /// <param name="same">Lines that have the names of another one.</param>
    /// <param name="read">The first of two lines with the same name is the one found by this name.</param>
    public NameTable(Language client, IEnumerable<NameLine> read, IEnumerable<(NameKey Line, NameKey Named)>? same = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        Client = client;
        var kept = new PackedTexts.Builder();
        var made = new Dictionary<(int English, int French, int German, int Japanese), int>(); // thousands of people have the same name
        var records = new List<LanguageNames>();
        var things = new HashSet<int>();
        var found = new Dictionary<NameKey, int>();
        var firsts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        static string? Kept(string? text) => Clean(text) is { Length: > 0 } clean ? clean : null;
        int Number(string? text) => text is null ? -1 : kept.Add(text);

        foreach (var (key, raw, person) in read)
        {
            var cleaned = new LanguageNames(Kept(raw.English), Kept(raw.French), Kept(raw.German), Kept(raw.Japanese));
            if (cleaned[client] is not { } own)
            {
                continue;
            }

            var numbers = (Number(cleaned.English), Number(cleaned.French), Number(cleaned.German), Number(cleaned.Japanese));
            if (!made.TryGetValue(numbers, out var record))
            {
                made[numbers] = record = records.Count;
                records.Add(cleaned);
            }

            if (!person)
            {
                things.Add(record);
            }

            found.TryAdd(key, record);
            if (own.Length > 1)
            {
                firsts.TryAdd(own, record);
            }
        }

        foreach (var (line, named) in same ?? [])
        {
            if (found.TryGetValue(named, out var record))
            {
                found.TryAdd(line, record);
            }
        }

        foreach (var language in All)
        {
            names[(int)language] = [.. records.Select(r => Number(r[language]))];
        }

        texts = kept.Build();
        byName = new TextIndex(texts, [.. firsts.Select(f => (f.Key, f.Value))], names[(int)client]);
        foreach (var language in All)
        {
            // Only what could be taken for a name of the client, or be cut in parts.
            var set = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var record in things)
            {
                if (records[record][language] is { } name && (firsts.ContainsKey(name) || Phrases.IsJoined(name)))
                {
                    set.TryAdd(name, names[(int)language][record]);
                }
            }

            told[(int)language] = new TextIndex(texts, [.. set.Select(t => (t.Key, t.Value))]);
        }

        foreach (var sheet in found.GroupBy(f => (f.Key.Sheet, f.Key.Column)))
        {
            var sorted = sheet.OrderBy(f => f.Key.Row).ToList();
            lines[sheet.Key] = ([.. sorted.Select(f => f.Key.Row)], [.. sorted.Select(f => f.Value)]);
        }

        Count = found.Count;
        Size = texts.Size + byName.Size + told.Sum(t => t.Size) + (sizeof(int) * (names.Sum(n => (long)n.Length) + lines.Values.Sum(l => 2L * l.Rows.Length)));
    }

    public Language Client { get; }

    public int Count { get; }

    /// <summary>R-1521: in bytes.</summary>
    public long Size { get; }

    /// <summary>-1 for an unknown line.</summary>
    private int RecordOf(NameKey key)
        => key.Sheet is not null && lines.TryGetValue((key.Sheet, key.Column), out var sheet) && Array.BinarySearch(sheet.Rows, key.Row) is >= 0 and var at ? sheet.Records[at] : -1;

    private string? At(int record, Language language) => record >= 0 && names[(int)language][record] is >= 0 and var text ? texts[text] : null;

    /// <summary>The record of a line whose name in the client's language is really this one; -1 for none.</summary>
    private int RecordOf(NameKey? key, string clean) => key is { } known && RecordOf(known) is >= 0 and var record && texts.Is(names[(int)Client][record], clean) ? record : -1;

    /// <summary>Without the German endings that are left, nor the symbols of the quests.</summary>
    public static string Clean(string? text)
        => text is null ? string.Empty
            : (text.Contains('[', StringComparison.Ordinal) ? text.Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal) : text).Trim('\uE0BE', '\uE0BF', ' ');

    /// <summary>The ending of a German adjective, by the gender of its name.</summary>
    public static string German(string text, int gender)
        => text?.Replace("[a]", gender switch { 0 => "er", 1 => "e", 2 => "es", _ => string.Empty }, StringComparison.Ordinal) ?? string.Empty;

    /// <summary>R-1480: null for an unknown line, or one without a name in this language.</summary>
    public string? Of(NameKey key, Language language) => At(RecordOf(key), language);

    /// <summary>R-1481: the name of a line, when the text is really its name in the client's language.</summary>
    public string? Of(NameKey? key, string clean, Language language) => At(RecordOf(key, clean), language);

    /// <summary>R-1481: by its text, for what has no number.</summary>
    public string? Find(string clean, Language language) => At(byName.Find(clean), language);

    /// <summary>Whether a text is already a name of this language.</summary>
    public bool IsTold(string clean, Language language) => told[(int)language].Find(clean) >= 0;

    /// <summary>R-1482: a line of a tab, by its number, else by its name; null when nothing has it.</summary>
    public string? Line(CollectibleKind kind, uint id, string name, Language language) => Record(kind, id, name) is >= 0 and var record ? Named(record, language) : null;

    /// <summary>R-1513: where the names of a line of a tab are; -1 when nothing has it.</summary>
    internal int Record(CollectibleKind kind, uint id, string name)
    {
        var clean = Clean(name);
        return RecordOf(NameKeys.Of(kind, id), clean) is >= 0 and var record ? record : byName.Find(clean);
    }

    /// <summary>The name of a record, else that of the first line called the same by the client.</summary>
    internal string? Named(int record, Language language) => Names.Capitalize(At(record, language) ?? (At(record, Client) is { } own ? Find(own, language) : null));
}

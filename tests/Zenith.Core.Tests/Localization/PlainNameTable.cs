using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Tests.Localization;

/// <summary>I-1510: the first table, made of ordinary dictionaries. What the packed one must answer.</summary>
internal sealed class PlainNameTable
{
    private readonly Dictionary<NameKey, LanguageNames> lines = [];
    private readonly Dictionary<string, LanguageNames> byName = new(StringComparer.OrdinalIgnoreCase); // in the client's language
    private readonly Dictionary<Language, HashSet<string>> told = Enum.GetValues<Language>().ToDictionary(l => l, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase));

    /// <param name="same">Lines that have the names of another one.</param>
    /// <param name="read">The first of two lines with the same name is the one found by this name.</param>
    public PlainNameTable(Language client, IEnumerable<NameLine> read, IEnumerable<(NameKey Line, NameKey Named)>? same = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        Client = client;
        var texts = new Dictionary<string, string>(StringComparer.Ordinal); // thousands of people have the same name
        var made = new Dictionary<LanguageNames, LanguageNames>();
        var things = new HashSet<LanguageNames>(ReferenceEqualityComparer.Instance);
        string? Kept(string? text)
        {
            if (NameTable.Clean(text) is not { Length: > 0 } clean)
            {
                return null;
            }

            return texts.TryAdd(clean, clean) ? clean : texts[clean];
        }

        foreach (var (key, raw, person) in read)
        {
            var names = new LanguageNames(Kept(raw.English), Kept(raw.French), Kept(raw.German), Kept(raw.Japanese));
            if (names[client] is not { } own)
            {
                continue;
            }

            if (!made.TryAdd(names, names))
            {
                names = made[names];
            }

            if (!person)
            {
                things.Add(names);
            }

            lines.TryAdd(key, names);
            if (own.Length > 1)
            {
                byName.TryAdd(own, names);
            }
        }

        foreach (var (line, named) in same ?? [])
        {
            if (lines.TryGetValue(named, out var names))
            {
                lines.TryAdd(line, names);
            }
        }

        // Only what could be taken for a name of the client, or be cut in parts.
        foreach (var names in things)
        {
            foreach (var (language, set) in told)
            {
                if (names[language] is not { } name)
                {
                    continue;
                }

                if (byName.ContainsKey(name) || Phrases.IsJoined(name))
                {
                    set.Add(name);
                }
            }
        }
    }

    public Language Client { get; }

    public int Count => lines.Count;

    /// <summary>R-1480: null for an unknown line, or one without a name in this language.</summary>
    public string? Of(NameKey key, Language language) => lines.GetValueOrDefault(key)?[language];

    /// <summary>R-1481: the name of a line, when the text is really its name in the client's language.</summary>
    public string? Of(NameKey? key, string clean, Language language)
        => key is { } known && lines.TryGetValue(known, out var names) && string.Equals(names[Client], clean, StringComparison.OrdinalIgnoreCase) ? names[language] : null;

    /// <summary>R-1481: by its text, for what has no number.</summary>
    public string? Find(string clean, Language language) => byName.GetValueOrDefault(clean)?[language];

    /// <summary>Whether a text is already a name of this language.</summary>
    public bool IsTold(string clean, Language language) => told[language].Contains(clean);

    /// <summary>R-1482: a line of a tab, by its number, else by its name; null when nothing has it.</summary>
    public string? Line(CollectibleKind kind, uint id, string name, Language language)
    {
        var clean = NameTable.Clean(name);
        return Names.Capitalize(Of(NameKeys.Of(kind, id), clean, language) ?? Find(clean, language));
    }
}

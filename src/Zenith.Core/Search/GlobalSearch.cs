using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Sources;

namespace Zenith.Core.Search;

/// <summary>A line of a tab, as the search reads it. <see cref="Item"/>: 0 for none.</summary>
public readonly record struct SearchLine(uint Id, string Name, uint Item, IReadOnlyList<SetSource> Sources);

/// <param name="Kind">null for the outfits, whose lines are items.</param>
/// <param name="Lines">Read on another thread.</param>
public sealed record SearchTab(string Section, CollectibleKind? Kind, IEnumerable<SearchLine> Lines);

/// <summary>R-2313: why a line is there. <see cref="Term"/>: null for a source that the tab tells.</summary>
public sealed record SearchVia(string Text, OriginTerm? Term);

/// <param name="Rank">R-2312: -1 for the number of the item (R-2324), 0 for the very name, then the less it looks like it.</param>
/// <param name="Via">Empty for a line found by its name.</param>
public sealed record SearchHit(uint Id, int Rank, IReadOnlyList<SearchVia> Via);

/// <summary>The lines of a tab, by their name or by what they come from.</summary>
public sealed record SearchGroup(string Section, bool Related, IReadOnlyList<SearchHit> Hits)
{
    /// <summary>R-2310: tells the groups apart.</summary>
    public string Key => Related ? $"{Section}~" : Section;
}

/// <summary>Spec F241: one search in everything.</summary>
public static class GlobalSearch
{
    /// <summary>R-2314: shown at first in a group.</summary>
    public const int Few = 5;

    /// <summary>R-2314: the most of a group.</summary>
    public const int Most = 300;

    private const int MostReasons = 8; // of a line
    private const int MostAliases = 20;
    private const int ShortestAlias = 4;

    /// <summary>R-2311: two letters; one is a word in Chinese characters.</summary>
    public static bool IsEnough(string? text) => TextSearch.Clean(text) is var clean && (clean.Length >= 2 || clean.Any(c => c >= '\u2E80'));

    /// <summary>R-2324: 0 when the text is not a number. "#39231" too, as some sites write it.</summary>
    private static uint NumberIn(string text)
    {
        var digits = text.Trim();
        return uint.TryParse(digits.StartsWith('#') ? digits[1..] : digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
    }

    /// <summary>R-2310, R-2312, R-2313, R-2315, R-2324. From any thread.</summary>
    /// <param name="origins">null while it is being made.</param>
    public static IReadOnlyList<SearchGroup> Find(IReadOnlyList<SearchTab> tabs, string? text, OtherNames others, OriginIndex? origins, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(others);
        if (!IsEnough(text))
        {
            return [];
        }

        var clean = TextSearch.Clean(text);
        var number = NumberIn(text!);
        var aliases = new HashSet<string>(StringComparer.Ordinal); // R-2315: the sources are only told in the language of the game
        void Alias(string name)
        {
            if (aliases.Count < MostAliases && name.Length >= ShortestAlias)
            {
                aliases.Add(name);
            }
        }

        var from = new Dictionary<uint, List<SearchVia>>();
        foreach (var (term, items, foreign) in origins?.Find(clean, others) ?? [])
        {
            token.ThrowIfCancellationRequested();
            if (foreign)
            {
                Alias(term.Text);
            }

            var via = new SearchVia(term.Text, term);
            foreach (var item in items)
            {
                if (!from.TryGetValue(item, out var known))
                {
                    from[item] = known = [];
                }

                if (known.Count < MostReasons)
                {
                    known.Add(via);
                }
            }
        }

        var named = new List<SearchGroup>();
        var rest = new List<(SearchTab Tab, List<SearchLine> Lines)>();
        foreach (var tab in tabs)
        {
            token.ThrowIfCancellationRequested();
            var hits = new List<(SearchHit Hit, string Name)>();
            var unnamed = new List<SearchLine>();
            foreach (var line in tab.Lines)
            {
                if (number != 0 && line.Item == number)
                {
                    hits.Add((new SearchHit(line.Id, -1, []), line.Name));
                }
                else if (TextSearch.Rank(line.Name, clean) is { } own)
                {
                    hits.Add((new SearchHit(line.Id, own, []), line.Name));
                }
                else if ((tab.Kind is { } kind ? others.Names(kind, line.Id) : others.Items(line.Id)).Select(n => TextSearch.Rank(n, clean)).Min() is { } foreign)
                {
                    hits.Add((new SearchHit(line.Id, foreign, []), line.Name));
                    if (tab.Kind is { } where && IsPlace(where))
                    {
                        Alias(line.Name);
                    }
                }
                else
                {
                    unnamed.Add(line);
                }
            }

            rest.Add((tab, unnamed));
            if (hits.Count > 0)
            {
                named.Add(new SearchGroup(tab.Section, false, [.. hits.OrderBy(h => h.Hit.Rank).ThenBy(h => h.Name, TextSearch.NameComparer).ThenBy(h => h.Hit.Id).Select(h => h.Hit)]));
            }
        }

        var labels = new Dictionary<string, bool>(StringComparer.Ordinal); // thousands of lines have the same
        bool Tells(string label)
        {
            if (!labels.TryGetValue(label, out var tells))
            {
                labels[label] = tells = TextSearch.Contains(label, clean) || aliases.Any(a => TextSearch.Contains(label, a));
            }

            return tells;
        }

        var related = new List<SearchGroup>();
        foreach (var (tab, lines) in rest)
        {
            token.ThrowIfCancellationRequested();
            var hits = new List<SearchHit>();
            foreach (var line in lines)
            {
                var ways = line.Item != 0 ? from.GetValueOrDefault(line.Item) : null;
                var told = line.Sources.Where(s => Tells(s.Label)).Select(s => new SearchVia(s.Label.Trim(), null)).ToList();
                if (told.Count > 0 || ways is not null)
                {
                    hits.Add(new SearchHit(line.Id, 0, [.. told, .. ways ?? []]));
                }
            }

            if (hits.Count > 0)
            {
                related.Add(new SearchGroup(tab.Section, true, hits));
            }
        }

        return [.. named, .. related];
    }

    private static bool IsPlace(CollectibleKind kind)
        => Duties.IsDuty(kind) || Areas.Kinds.Contains(kind) || kind is CollectibleKind.Npc or CollectibleKind.Fate or CollectibleKind.Quest or CollectibleKind.Event or CollectibleKind.Monster;

    /// <summary>R-2310: by name, the best first, then by origin; those of the hidden tabs after all the others.</summary>
    /// <param name="order">Every tab, in the order of the player.</param>
    public static IReadOnlyList<SearchGroup> Arrange(IReadOnlyList<SearchGroup> groups, IReadOnlyList<string> order, Func<string, bool> hidden)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(hidden);
        var places = order.Select((section, i) => (section, i)).ToDictionary(p => p.section, p => p.i, StringComparer.Ordinal);
        return
        [
            .. groups.OrderBy(g => hidden(g.Section)).ThenBy(g => g.Related).ThenBy(g => g.Related || g.Hits.Count == 0 ? 0 : g.Hits[0].Rank)
                .ThenBy(g => places.GetValueOrDefault(g.Section, int.MaxValue)),
        ];
    }

    /// <summary>R-2314: how many lines of a group are shown.</summary>
    /// <param name="alone">There is no other group.</param>
    public static int Shown(int total, bool open, bool alone) => open || alone || total <= Few + 1 /* not a line only to tell that there is one more */ ? total : Few;
}

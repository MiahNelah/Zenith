using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Search;

/// <summary>R-2313: something that items come from: a duty, a seller, a zone, a currency…</summary>
/// <param name="Page">What it is, for the spoilers.</param>
/// <param name="Key">Its name in the other languages, null when unknown.</param>
public sealed record OriginTerm(OriginKind Kind, string Text, InfoTarget? Page = null, uint Quest = 0, NameKey? Key = null);

/// <summary>R-2313: from what is searched to the items that come from it. Made once, then only read, from any thread.</summary>
public sealed class OriginIndex
{
    private readonly IReadOnlyList<(OriginTerm Term, uint[] Items)> terms;

    private OriginIndex(IReadOnlyList<(OriginTerm Term, uint[] Items)> terms) => this.terms = terms;

    public int Count => terms.Count;

    public static OriginIndex Build(IEnumerable<uint> items, Func<uint, IReadOnlyList<Origin>> waysOf, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(waysOf);
        var made = new Dictionary<OriginTerm, List<uint>>();
        foreach (var item in items)
        {
            token.ThrowIfCancellationRequested();
            foreach (var term in waysOf(item).SelectMany(TermsOf).Distinct())
            {
                if (!made.TryGetValue(term, out var list))
                {
                    made[term] = list = [];
                }

                list.Add(item);
            }
        }

        return new OriginIndex([.. made.Select(m => (m.Key, m.Value.ToArray()))]);
    }

    /// <summary>What can be searched in a way to get an item: neither a level, nor an amount, nor the job of a recipe.</summary>
    public static IEnumerable<OriginTerm> TermsOf(Origin way)
    {
        ArgumentNullException.ThrowIfNull(way);
        var zone = way.Place is { Territory: not 0 } place ? new NameKey(NameKeys.Zone, place.Territory) : (NameKey?)null;
        IEnumerable<OriginTerm> found = way.Kind switch
        {
            OriginKind.Craft or OriginKind.Workshop or OriginKind.Extraction => [],
            OriginKind.Shop or OriginKind.Exchange or OriginKind.Company =>
            [
                .. way.Paid.Where(p => p.Item != 0).Select(p => Of(p.Name, new InfoTarget(InfoKind.Item, p.Item))),
                Of(way.Second, way.Seller),
                new OriginTerm(way.Kind, way.Third ?? string.Empty, way.Seller, Key: zone),
            ],
            OriginKind.Fate or OriginKind.Monster => [Of(way.Text, way.Inside), new OriginTerm(way.Kind, way.Second ?? string.Empty, way.Inside, Key: zone)],
            OriginKind.Gathering or OriginKind.Fishing => [new OriginTerm(way.Kind, way.Text, Key: zone), new OriginTerm(way.Kind, way.Second ?? string.Empty)],
            OriginKind.Voyage => [Of(way.Text, way.Inside), new OriginTerm(way.Kind, way.Second ?? string.Empty, way.Inside)],
            OriginKind.Quest => [new OriginTerm(way.Kind, way.Text, Quest: way.Quest, Key: way.Quest == 0 ? null : new NameKey(NameKeys.Quest, way.Quest))],
            _ => [Of(way.Text, way.Inside)],
        };
        return found.Where(t => !string.IsNullOrWhiteSpace(t.Text));

        OriginTerm Of(string? text, InfoTarget? page) => new(way.Kind, text ?? string.Empty, page, Key: NameKeys.Of(page));
    }

    /// <param name="cleanedText">From <see cref="TextSearch.Clean"/>.</param>
    public IEnumerable<(OriginTerm Term, IReadOnlyList<uint> Items, bool Foreign)> Find(string cleanedText, OtherNames others)
    {
        ArgumentNullException.ThrowIfNull(others);
        foreach (var (term, items) in terms)
        {
            if (TextSearch.Contains(term.Text, cleanedText))
            {
                yield return (term, items, false);
            }
            else if (term.Key is { } key && others.Of(key).Any(n => TextSearch.Contains(n, cleanedText)))
            {
                yield return (term, items, true);
            }
        }
    }
}

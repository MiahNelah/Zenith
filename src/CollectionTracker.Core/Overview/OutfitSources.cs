using System.Globalization;
using System.Text.RegularExpressions;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Overview;

/// <summary>R-990: a piece of an outfit, and every way to get it.</summary>
public sealed record SourcedPiece(string Name, uint Item, uint Icon, IReadOnlyList<Origin> Origins);

/// <summary>R-993: a known source of the outfit. <see cref="Category"/>: not translated.</summary>
public sealed record KnownSource(string Category, string Kind, string Text);

/// <summary>Spec F98: where an outfit comes from, told as the rewards of a quest.</summary>
public static partial class OutfitSources
{
    private const int MaxLines = 12;
    private const int MaxCurrencies = 2;
    private const int ShortestName = 4;

    /// <param name="outfit">R-993: the known sources of the outfit.</param>
    public static IReadOnlyList<QuestInfoRow> Rows(IReadOnlyList<SourcedPiece> pieces, IReadOnlyList<KnownSource> outfit, Language language)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        ArgumentNullException.ThrowIfNull(outfit);
        var all = pieces.SelectMany((p, i) => Origins.Distinct(p.Origins, language).Select(o => Of(i, p, o))).ToList();
        var known = outfit.Where(s => !string.IsNullOrWhiteSpace(s.Kind) || !string.IsNullOrWhiteSpace(s.Text)).Distinct().ToList();
        bool Names(KnownSource source, Found found) => Salvage(found.Kind) && found.Row.Value.Length >= ShortestName && source.Text.Contains(found.Row.Value, StringComparison.OrdinalIgnoreCase);
        var ways = Ordered(all.Where(f => !Salvage(f.Kind) || known.Exists(k => Names(k, f))), language);
        if (ways.Count == 0 && known.Count == 0)
        {
            ways = Ordered(all, language);
        }

        known.RemoveAll(k => all.Exists(f => Names(k, f)) || Repeats(k, ways)); // R-995
        QuestInfoRow[] told =
        [
            .. ways.Select(w => w.Row with { Label = Loc.Get(language, Origins.Label(w.Kind)) }),
            .. known.Where(k => !ways.Exists(w => string.Equals(w.Row.Name, k.Text, StringComparison.OrdinalIgnoreCase))).Select(k => new QuestInfoRow(k.Kind, k.Text)),
        ];
        if (told.Length == 0)
        {
            return [new QuestInfoRow(string.Empty, Loc.Get(language, Text.OriginUnknown))];
        }

        var shown = told.Length > MaxLines + 1 ? MaxLines : told.Length; // never "1 more"
        return [.. told.Take(shown), .. told.Length > shown ? [new QuestInfoRow(string.Empty, Loc.Format(language, Text.OriginMore, told.Length - shown))] : (QuestInfoRow[])[]];
    }

    /// <summary>One way to get one piece. <see cref="Coffer"/>: R-1081. <see cref="Group"/>: the same for the ways that make one line.</summary>
    private sealed record Found(int Piece, OriginKind Kind, string Group, IReadOnlyList<(string Name, uint Count)> Costs, QuestInfoRow Row, uint Coffer)
    {
        public IReadOnlyList<PriceTag> Paid { get; init; } = [];

        public bool Leads => Row.Quest != 0 || Row.Inside is not null || Row.Place is not null;
    }

    private sealed record Way(OriginKind Kind, IReadOnlyList<long> Prices, QuestInfoRow Row);

    /// <summary>R-990: a recipe is shown as what it makes, a price as who asks it.</summary>
    private static Found Of(int index, SourcedPiece piece, Origin origin)
    {
        var made = origin.Kind == OriginKind.Craft && origin.Text != Spoilers.Mask;
        var priced = origin.Costs.Count > 0;
        var seller = origin.Kind is OriginKind.Shop or OriginKind.Exchange or OriginKind.Company && !origin.SellerUnknown && !string.IsNullOrWhiteSpace(origin.Second);
        var name = made ? piece.Name : seller ? origin.Second! : priced ? string.Empty : origin.Text;
        return new Found(index, origin.Kind, name.Length > 0 ? name : string.Join('+', origin.Costs.Select(c => c.Name)), origin.Costs, new QuestInfoRow(string.Empty, name)
        {
            Name = name.Length == 0 || name == Spoilers.Mask ? null : name,
            Icon = made ? piece.Icon : seller && !priced ? 0 : origin.Icon,
            ItemId = made ? piece.Item : 0,
            Quest = origin.Quest,
            Inside = seller ? origin.Seller ?? origin.Inside : origin.Inside, // R-1031
            Place = origin.Place,
        }, origin.Coffer) { Paid = origin.Paid };
    }

    /// <summary>R-991: each name once, with what leads the best.</summary>
    private static List<Way> Ordered(IEnumerable<Found> found, Language language)
    {
        static int Pieces(IEnumerable<Found> of) => of.Select(f => f.Piece).Distinct().Count();
        return
        [
            .. found.GroupBy(f => f.Kind).OrderByDescending(Pieces).ThenBy(k => !k.Any(f => f.Leads)).ThenBy(k => k.Key)
                .SelectMany(k => k.GroupBy(f => f.Group, StringComparer.OrdinalIgnoreCase).OrderByDescending(Pieces).ThenBy(n => !n.Any(f => f.Leads))
                    .Select(n => Priced([.. n], language))),
        ];
    }

    /// <summary>R-994: what the outfit costs, each piece once; R-1081: a coffer once for all it holds.</summary>
    private static Way Priced(IReadOnlyList<Found> same, Language language)
    {
        var best = same.FirstOrDefault(f => f.Leads) ?? same[0];
        var costs = same.Where(f => f.Costs.Count > 0).DistinctBy(f => f.Coffer != 0 ? (0, f.Coffer) : (f.Piece + 1, 0u)).SelectMany(f => f.Costs)
            .GroupBy(c => c.Name, StringComparer.Ordinal).Select(g => (Name: g.Key, Count: g.Sum(c => (long)c.Count))).ToList();
        if (costs.Count == 0)
        {
            return new Way(best.Kind, [], best.Row);
        }

        // R-1362: each currency has its own page, when all of them are known.
        var known = same.SelectMany(f => f.Paid).Where(p => p.Item != 0 && p.Name.Length > 0).DistinctBy(p => p.Name).ToDictionary(p => p.Name, StringComparer.Ordinal);
        if (costs.Count <= MaxCurrencies && costs.TrueForAll(c => known.ContainsKey(c.Name)))
        {
            return new Way(best.Kind, [.. costs.Select(c => c.Count)], best.Row with { Icon = 0, Paid = [.. costs.Select(c => known[c.Name] with { Count = $"{QuestInfo.Number(c.Count, language)}x {c.Name}" })] });
        }

        var price = string.Join(" + ", costs.Select(c => c.Name.Length == 0 ? QuestInfo.Number(c.Count, language) : $"{QuestInfo.Number(c.Count, language)}x {c.Name}"));
        var row = best.Row.Value.Length == 0 ? best.Row with { Value = price }
            : costs.Count > MaxCurrencies ? best.Row with { Icon = 0 }
            : best.Row with { Value = $"{best.Row.Value} — {price}" };
        return new Way(best.Kind, [.. costs.Select(c => c.Count)], row);
    }

    /// <summary>R-995: says nothing more than one of these lines.</summary>
    private static bool Repeats(KnownSource source, List<Way> ways)
    {
        var numbers = Numbers.Matches(source.Text).Select(m => string.Concat(m.Value.Where(char.IsAsciiDigit))).ToHashSet(StringComparer.Ordinal);
        return numbers.Count == 0
            ? source.Category == Crafting && ways.Exists(w => w.Kind == OriginKind.Craft)
            : ways.Exists(w => w.Prices.Any(p => numbers.Contains(p.ToString(CultureInfo.InvariantCulture))));
    }

    private const string Crafting = "Crafting"; // a category of the sources

    [GeneratedRegex(@"[0-9]+([\s,.][0-9]{3}(?![0-9]))*", RegexOptions.CultureInvariant)]
    private static partial Regex Numbers { get; }

    private static bool Salvage(OriginKind kind) => kind is OriginKind.Desynthesis or OriginKind.Reduction or OriginKind.Extraction;
}

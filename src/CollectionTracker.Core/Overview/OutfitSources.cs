using System.Globalization;
using System.Text.RegularExpressions;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Overview;

/// <summary>R-990: a piece of an outfit, and every way to get it.</summary>
public sealed record SourcedPiece(string Name, uint Item, uint Icon, IReadOnlyList<Origin> Origins);

/// <summary>R-993: a known source of the outfit. <see cref="Category"/>: not translated.</summary>
public sealed record KnownSource(string Category, string Kind, string Text)
{
    /// <summary>R-1383: where it leads, null for nowhere.</summary>
    public QuestInfoRow? Line { get; init; }
}

/// <summary>Spec F98: where an outfit comes from, told as the rewards of a quest.</summary>
public static partial class OutfitSources
{
    private const int MaxLines = 12;
    private const int MaxCurrencies = 4;
    private const int ShortestName = 4;

    /// <summary>R-1382: a section for each way, as the page of an item.</summary>
    /// <param name="linked">R-1383: what the game knows of the known sources.</param>
    /// <param name="outfit">R-993: the other known sources of the outfit.</param>
    public static IReadOnlyList<QuestInfoRow> Rows(IReadOnlyList<SourcedPiece> pieces, IReadOnlyList<Origin> linked, IReadOnlyList<KnownSource> outfit, Language language)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        ArgumentNullException.ThrowIfNull(linked);
        ArgumentNullException.ThrowIfNull(outfit);
        var all = pieces.SelectMany((p, i) => Origins.Distinct(p.Origins, language).Select(o => Of(i, p, o))).ToList();
        var whole = new SourcedPiece(string.Empty, 0, 0, linked);
        all.AddRange(Origins.Distinct([.. linked.Where(l => !pieces.Any(p => p.Origins.Any(o => SheetSources.Same(l, o))))], language).Select(o => Of(-1, whole, o)));
        var known = outfit.Where(s => !string.IsNullOrWhiteSpace(s.Kind) || !string.IsNullOrWhiteSpace(s.Text)).DistinctBy(s => (s.Category, s.Kind, s.Text)).ToList();
        bool Names(KnownSource source, Found found) => Salvage(found.Kind) && found.Row.Value.Length >= ShortestName && source.Text.Contains(found.Row.Value, StringComparison.OrdinalIgnoreCase);
        var ways = Ordered(all.Where(f => !Salvage(f.Kind) || known.Exists(k => Names(k, f))), language);
        if (ways.Count == 0 && known.Count == 0)
        {
            ways = Ordered(all, language);
        }

        known.RemoveAll(k => all.Exists(f => Names(k, f)) || Repeats(k, ways) || ways.Exists(w => string.Equals(w.Row.Name, k.Text, StringComparison.OrdinalIgnoreCase))); // R-995
        var total = ways.Count + known.Count;
        if (total == 0)
        {
            return [new QuestInfoRow(string.Empty, Loc.Get(language, Text.OriginUnknown))];
        }

        var shown = total > MaxLines + 1 ? MaxLines : total; // never "1 more"
        List<IReadOnlyList<QuestInfoRow>> sections =
        [
            .. ways.Take(shown).GroupBy(w => w.Kind).Select(g => Section(g.Key, [.. g], language)),
            .. known.Take(Math.Max(0, shown - ways.Count)).GroupBy(k => (k.Category, k.Kind)).Select(g => ToldRows.Of(g.Key.Kind, g.Key.Category, [.. g.Select(LineOf)], language)),
        ];
        var said = sections.Select(s => Alone(s, language)).ToList();
        return
        [
            .. said.OfType<QuestInfoRow>().DistinctBy(r => r.Value, StringComparer.OrdinalIgnoreCase),
            .. sections.Where((_, i) => said[i] is null).SelectMany(s => s),
            .. total > shown ? [new QuestInfoRow(string.Empty, Loc.Format(language, Text.OriginMore, total - shown))] : (QuestInfoRow[])[],
        ];
    }

    private static QuestInfoRow LineOf(KnownSource source)
    {
        var said = string.IsNullOrWhiteSpace(source.Text) ? source.Kind : source.Text.Trim();
        var line = source.Line ?? new QuestInfoRow(string.Empty, string.Empty);
        return line with { Value = said, Name = line.Name ?? said }; // R-1424
    }

    /// <summary>R-1383: the line of a section that says nothing more than its title, null for any other section.</summary>
    private static QuestInfoRow? Alone(IReadOnlyList<QuestInfoRow> section, Language language)
        => section is [{ IsHeader: true } title, var only] && string.Equals(title.Label.Trim(), only.Value.Trim(), StringComparison.OrdinalIgnoreCase) ? only with { Label = Loc.Get(language, Text.ColumnObtained), Cells = null } : null;

    /// <summary>One way to get one piece. <see cref="Group"/>: the same for the ways that make one line.</summary>
    private sealed record Found(int Piece, OriginKind Kind, string Group, Origin Origin, QuestInfoRow Row)
    {
        public IReadOnlyList<(string Name, uint Count)> Costs => Origin.Costs;

        /// <summary>R-1081.</summary>
        public uint Coffer => Origin.Coffer;

        public bool Leads => Row.Quest != 0 || Row.Inside is not null || Row.Place is not null;
    }

    private sealed record Way(OriginKind Kind, IReadOnlyList<long> Prices, QuestInfoRow Row, Origin Origin)
    {
        public IReadOnlyList<PriceTag> Paid { get; init; } = [];
    }

    private static bool Sells(OriginKind kind) => kind is OriginKind.Shop or OriginKind.Exchange or OriginKind.Company;

    /// <summary>R-990: a recipe is shown as what it makes, a price as who asks it.</summary>
    private static Found Of(int index, SourcedPiece piece, Origin origin)
    {
        var made = origin.Kind == OriginKind.Craft && origin.Text != Spoilers.Mask;
        var seller = Sells(origin.Kind) && !origin.SellerUnknown && !string.IsNullOrWhiteSpace(origin.Second);
        var name = made ? piece.Name : seller ? origin.Second! : Sells(origin.Kind) && origin.Costs.Count > 0 ? string.Empty : origin.Text;
        return new Found(index, origin.Kind, name.Length > 0 ? name : string.Join('+', origin.Costs.Select(c => c.Name)), origin, new QuestInfoRow(string.Empty, name)
        {
            Name = name.Length == 0 || name == Spoilers.Mask ? null : name,
            Icon = made ? piece.Icon : Sells(origin.Kind) ? 0 : origin.Icon,
            ItemId = made ? piece.Item : 0,
            Quest = origin.Quest,
            Inside = seller ? origin.Seller ?? origin.Inside : origin.Inside, // R-1031
            Place = origin.Place,
        });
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
        string? Shared(Func<Origin, string?> of) => same.All(f => of(f.Origin) == of(best.Origin)) ? of(best.Origin) : null; // the coffer of one piece is not that of the outfit
        var origin = best.Origin with { Second = Shared(o => o.Second), Third = Shared(o => o.Third) };
        var costs = same.Where(f => f.Costs.Count > 0).DistinctBy(f => f.Coffer != 0 ? (0, f.Coffer) : (f.Piece + 1, 0u)).SelectMany(f => f.Costs)
            .GroupBy(c => c.Name, StringComparer.Ordinal).Select(g => (Name: g.Key, Count: g.Sum(c => (long)c.Count))).ToList();
        var known = same.SelectMany(f => f.Origin.Paid).ToList();
        PriceTag Tag((string Name, long Count) cost)
        {
            var count = QuestInfo.Number(cost.Count, language);
            return known.Find(p => cost.Name.Length == 0 || p.Name == cost.Name) is { } paid ? paid with { Count = count } // R-1362
                : cost.Name.Length == 0 ? new PriceTag(0, string.Empty, best.Origin.Icon, count) : new PriceTag(0, cost.Name, 0, $"{count}x {cost.Name}");
        }

        return new Way(best.Kind, [.. costs.Select(c => c.Count)], best.Row, origin) { Paid = costs.Count > MaxCurrencies ? [] : costs.Count > 0 ? [.. costs.Select(Tag)] : best.Origin.Paid };
    }

    /// <summary>R-1382.</summary>
    private static IReadOnlyList<QuestInfoRow> Section(OriginKind kind, IReadOnlyList<Way> ways, Language language)
    {
        var title = Loc.Get(language, Origins.Label(kind));
        if (Sells(kind))
        {
            return InfoTable.Section(title, [new(Text.OriginShop, 0f, true), new(Text.InfoPlace, 0.5f) { Hidden = true }, new(Text.ColumnPrice, 0.7f) { End = true }], [.. ways.Select(w =>
            {
                var name = w.Row.Value.Length > 0 ? w.Row.Value : Loc.Get(language, Text.OriginNoSeller);
                return (w.Row with { Value = name }, (IReadOnlyList<InfoCell>)[new InfoCell(name), new InfoCell(w.Origin.Third ?? string.Empty), new InfoCell(string.Empty) { Tags = w.Paid }]);
            })], language);
        }

        if (kind == OriginKind.Store)
        {
            return [new QuestInfoRow(title) { IsHeader = true }, ways[0].Row with { Value = title }]; // R-1383: there is only one
        }

        return kind == OriginKind.Craft
            ? InfoTable.Section(title, [new(Text.InfoItem, 0f, true), new(Text.ColumnClass, 0.65f)], [.. ways.Select(w => (w.Row, (IReadOnlyList<InfoCell>)[new InfoCell(w.Row.Value, w.Row.Icon), new InfoCell(w.Origin.Text == w.Row.Value ? string.Empty : w.Origin.Text)]))], language)
            : Origins.Table(title, kind, [.. ways.Select(w => (w.Origin, w.Row))], language);
    }

    /// <summary>R-995: says nothing more than one of these lines.</summary>
    private static bool Repeats(KnownSource source, List<Way> ways)
    {
        var numbers = Numbers.Matches(source.Text).Select(m => string.Concat(m.Value.Where(char.IsAsciiDigit))).ToHashSet(StringComparer.Ordinal);
        return numbers.Count == 0
            ? (source.Category == Crafting && ways.Exists(w => w.Kind == OriginKind.Craft)) || (SourceCategories.Comparer.Equals(source.Category, SourceCategories.Premium) && ways.Exists(w => w.Kind == OriginKind.Store)) // R-1383
            : ways.Exists(w => w.Prices.Any(p => numbers.Contains(p.ToString(CultureInfo.InvariantCulture))));
    }

    private const string Crafting = "Crafting"; // a category of the sources

    [GeneratedRegex(@"[0-9]+([\s,.][0-9]{3}(?![0-9]))*", RegexOptions.CultureInvariant)]
    private static partial Regex Numbers { get; }

    private static bool Salvage(OriginKind kind) => kind is OriginKind.Desynthesis or OriginKind.Reduction or OriginKind.Extraction;
}

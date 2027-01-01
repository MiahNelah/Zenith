using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Outfits;

namespace Zenith.Core.Overview;

/// <summary>R-2500: a wish that is not obtained. <see cref="Item"/>: what a shop would sell, 0 for none.</summary>
public sealed record BudgetWish(uint Item, string Name, uint Icon)
{
    public InfoTarget? Page { get; init; }

    public uint Quest { get; init; }
}

/// <summary>R-2501: a wish in the total of a currency. <see cref="Open"/>: whether the character may use this counter, null when it is not known.</summary>
/// <param name="Others">The prices in other currencies.</param>
public sealed record BudgetPart(BudgetWish Wish, long Count, ShopOffer Offer, bool? Open, IReadOnlyList<string> Others);

/// <summary>R-2502.</summary>
public enum CurrencyKind
{
    Money,
    Token,
    Gear,
}

/// <summary>R-2501: all that is sold for a currency, bought with it. <see cref="Held"/>: null when unknown.</summary>
public sealed record BudgetLine(uint Currency, CurrencyKind Kind, long Needed, int? Held, IReadOnlyList<BudgetPart> Parts)
{
    /// <summary>R-2502: nothing is missing and no wish waits for something else.</summary>
    public bool Affordable => Missing == 0 && Parts.All(p => p.Open != false);

    public long? Missing => Held is { } held ? Math.Max(0, Needed - held) : null;
}

/// <summary>Spec F261: what the wishes cost, each currency apart. <see cref="Unpriced"/>: what no shop sells.</summary>
public sealed record Budget(IReadOnlyList<BudgetLine> Lines, IReadOnlyList<BudgetWish> Unpriced)
{
    /// <summary>The <see cref="ItemRow.FoldKey"/> of the wishes without price.</summary>
    public const string UnpricedKey = "-";

    /// <param name="kept">What the character already has somewhere, to be used.</param>
    /// <param name="company">R-2503: the Grand Company of the character, 0 for none.</param>
    public static Budget Of(
        IEnumerable<BudgetWish> wishes, Func<uint, IReadOnlyList<ShopOffer>> offers, Func<uint, int?> held, Func<ShopOffer, bool?> open, Func<uint, CurrencyKind> kindOf, IReadOnlySet<uint> kept, uint company)
    {
        ArgumentNullException.ThrowIfNull(wishes);
        ArgumentNullException.ThrowIfNull(offers);
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(kindOf);
        ArgumentNullException.ThrowIfNull(kept);
        var parts = new Dictionary<uint, List<BudgetPart>>();
        var unpriced = new List<BudgetWish>();
        foreach (var wish in wishes.Where(w => w.Item == 0 || !kept.Contains(ItemIds.Normalize(w.Item))).GroupBy(w => w.Item).SelectMany(g => g.Key == 0 ? g : g.Take(1)))
        {
            var ways = wish.Item == 0 ? [] : Usable(offers(wish.Item), company).Select(o => (Offer: o, Open: open(o))).ToList();
            if (ways.Count == 0)
            {
                unpriced.Add(wish);
                continue;
            }

            foreach (var currency in ways.SelectMany(w => w.Offer.Costs).Select(c => c.Currency).Distinct())
            {
                var best = ways.Where(w => w.Offer.Costs.Any(c => c.Currency == currency))
                    .OrderBy(w => w.Open switch { true => 0, null => 1, false => 2 })
                    .ThenBy(w => w.Offer.Costs.DistinctBy(c => c.Currency).Count())
                    .ThenBy(w => CountOf(w.Offer, currency)).First();
                if (!parts.TryGetValue(currency, out var list))
                {
                    parts[currency] = list = [];
                }

                list.Add(new BudgetPart(wish, CountOf(best.Offer, currency), best.Offer, best.Open, [.. ways.Where(w => w.Offer.Costs.All(c => c.Currency != currency)).Select(w => w.Offer.Price).Distinct()]));
            }
        }

        return new Budget(
            [
                .. parts.Select(p => new BudgetLine(p.Key, kindOf(p.Key), p.Value.Sum(x => x.Count), held(p.Key), [.. p.Value.OrderByDescending(x => x.Count)]))
                    .OrderBy(l => l.Kind).ThenByDescending(l => l.Parts.Count).ThenBy(l => l.Currency),
            ],
            unpriced);
    }

    private static long CountOf(ShopOffer offer, uint currency) => offer.Costs.Where(c => c.Currency == currency).Sum(c => (long)c.Count);

    /// <summary>R-2503: the prices that are fully known, without the counters of the other Grand Companies; those whose seller is unknown only when there is nothing else.</summary>
    private static List<ShopOffer> Usable(IReadOnlyList<ShopOffer> offers, uint company)
    {
        var known = offers.Where(o => o.Costs.Count > 0 && o.Costs.All(c => c is { Currency: not 0, Count: not 0 }) && (company == 0 || o.Company.Company == 0 || o.Company.Company == company)).ToList();
        var sold = known.Where(o => o.Seller is not null || o.Tribal).ToList();
        return sold.Count > 0 ? sold : known;
    }

    /// <summary>R-2504: every wish shown, by the <see cref="ItemRow.Id"/> of its line.</summary>
    private readonly List<BudgetWish> wishes = [.. Lines.SelectMany(l => l.Parts).Select(p => p.Wish).Concat(Unpriced).Distinct()];

    /// <summary>The wish of a line, null for a currency or a title.</summary>
    public BudgetWish? WishOf(ItemRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.IsHeader || row.Expandable ? null : wishes.ElementAtOrDefault((int)row.Id);
    }

    /// <summary>R-2508: after the name and the state: needed, held, missing, merchant.</summary>
    public static IReadOnlyList<ListColumn> Columns { get; } =
    [
        new(ListColumnKind.Cell, Text.BudgetNeeded, 86f, Right: true) { Cell = 0 },
        new(ListColumnKind.Cell, Text.BudgetHeld, 86f, Right: true) { Cell = 1 },
        new(ListColumnKind.Cell, Text.BudgetMissing, 86f, Right: true) { Cell = 2 },
        new(ListColumnKind.Cell, Text.OriginShop, 130f, 2f) { Cell = 3 },
    ];

    /// <summary>R-2508: none when there is nothing to buy.</summary>
    /// <param name="opened">R-2504: the currencies whose wishes are shown, by <see cref="ItemRow.FoldKey"/>.</param>
    public IReadOnlyList<ItemRow> Rows(IReadOnlySet<string> opened, Func<uint, (string Name, uint Icon)> currency, Language language)
    {
        ArgumentNullException.ThrowIfNull(opened);
        ArgumentNullException.ThrowIfNull(currency);
        var rows = new List<ItemRow>();
        foreach (var kind in Lines.GroupBy(l => l.Kind))
        {
            rows.Add(new ItemRow(0, 0, Loc.Get(language, kind.Key switch { CurrencyKind.Money => Text.TabCurrency, CurrencyKind.Token => Text.BudgetTokens, _ => Text.BudgetGear }), RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true });
            foreach (var line in kind)
            {
                var shown = opened.Contains(Key(line));
                rows.Add(Line(line, currency(line.Currency), shown, language));
                rows.AddRange(shown ? line.Parts.Select(p => Part(p, language)) : []);
            }
        }

        if (Unpriced.Count > 0)
        {
            var shown = opened.Contains(UnpricedKey);
            rows.Add(new ItemRow(0, 0, $"{Sign(shown)}{Loc.Get(language, Text.BudgetUnpriced)} ({Unpriced.Count})", RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true, Expandable = true, FoldKey = UnpricedKey });
            rows.AddRange(shown ? Unpriced.Select(w => WishRow(w, w.Name) with { Depth = 1 }) : []);
        }

        return rows;
    }

    private static string Key(BudgetLine line) => $"{line.Currency}";

    private static string Sign(bool shown) => shown ? "- " : "+ ";

    private static ItemRow Line(BudgetLine line, (string Name, uint Icon) currency, bool shown, Language language)
    {
        var blocked = line.Parts.Count(p => p.Open == false);
        var (status, told) = line.Affordable ? (RowStatus.Owned, Loc.Get(language, Text.BudgetReady))
            : blocked > 0 ? (RowStatus.Available, Loc.Format(language, Text.BudgetBlockedCount, blocked))
            : (RowStatus.Unknown, string.Empty);
        return new ItemRow(line.Currency, currency.Icon, $"{Sign(shown)}{currency.Name} ({line.Parts.Count})", status, string.Empty, string.Empty)
        {
            StatusText = told,
            Depth = 1,
            ItemId = line.Currency,
            Expandable = true,
            FoldKey = Key(line),
            Cells = [QuestInfo.Number(line.Needed, language), line.Held is { } held ? QuestInfo.Number(held, language) : "?", line.Missing is { } missing ? QuestInfo.Number(missing, language) : "?", string.Empty],
        };
    }

    private ItemRow Part(BudgetPart part, Language language)
    {
        var seller = part.Offer.Seller is not { } name ? string.Empty : string.IsNullOrWhiteSpace(part.Offer.Zone) ? name : $"{name} ({part.Offer.Zone})";
        var closed = part.Open == false;
        return WishRow(part.Wish, string.Join('\n', new[] { part.Wish.Name, part.Offer.Price, seller, closed ? Loc.Get(language, Text.BudgetClosed) : null, part.Others.Count == 0 ? null : Loc.Format(language, Text.BudgetOthers, string.Join(" / ", part.Others)) }.Where(t => !string.IsNullOrEmpty(t)))) with
        {
            Status = closed ? RowStatus.Missing : RowStatus.Unknown,
            StatusText = closed ? Loc.Get(language, Text.BudgetBlocked) : string.Empty,
            Cells = [QuestInfo.Number(part.Count, language), string.Empty, string.Empty, seller],
        };
    }

    /// <summary>R-2509: further to the right than its currency.</summary>
    private ItemRow WishRow(BudgetWish wish, string tooltip)
        => new((uint)wishes.IndexOf(wish), wish.Icon, wish.Name, RowStatus.Unknown, string.Empty, tooltip) { StatusText = string.Empty, Depth = 2 };
}

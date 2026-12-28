using Zenith.Core.Collectibles;
using Zenith.Core.Outfits;

namespace Zenith.Core.Overview;

/// <summary>R-1770: a counter that sells an item. <see cref="Costs"/>: item rows, gil included; <see cref="Seller"/>: null when unknown.</summary>
public sealed record ShopOffer(string Price, IReadOnlyList<(uint Currency, uint Count)> Costs, string? Seller, string? Zone)
{
    /// <summary>R-1771: the quests it asks for.</summary>
    public IReadOnlyList<uint> Quests { get; init; } = [];

    /// <summary>R-1771: 0 for none.</summary>
    public uint Achievement { get; init; }

    /// <summary>R-1771: a Grand Company and the rank in it, 0 for none.</summary>
    public (uint Company, int Rank) Company { get; init; }

    /// <summary>R-1893: it asks for a shared FATE rank, which is not readable.</summary>
    public bool Ranked { get; init; }

    /// <summary>The currency of a people: its counter is known even when its keeper is not.</summary>
    public bool Tribal { get; init; }
}

/// <summary>R-1770: a wish and the item that gives it. <see cref="Unlock"/>: null for the piece of an outfit.</summary>
public sealed record WishedItem(uint Item, UnlockTarget? Unlock, AdviceSet? Set);

/// <summary>Spec F187: the wishes that the character can pay for.</summary>
public static class Purchases
{
    public const uint Gemstone = 26807; // the bicolor one

    /// <summary>R-1893: of the shops of each gemstone trader, by rank, those open from the first one. A single shop has its ranks line by line.</summary>
    public static IReadOnlySet<uint> OpenShops(IEnumerable<IReadOnlyList<uint>> traders)
    {
        ArgumentNullException.ThrowIfNull(traders);
        return traders.Select(t => t.Where(s => s != 0).Distinct().ToList()).Where(t => t.Count > 1).Select(t => t[0]).ToHashSet();
    }

    /// <summary>One advice for each item, whatever the wishes it answers.</summary>
    /// <param name="held">How many of an item or of a currency; null when unknown.</param>
    /// <param name="open">R-1771: whether the character may use a counter.</param>
    public static IReadOnlyList<Advice> Of(IEnumerable<WishedItem> wishes, Func<uint, IReadOnlyList<ShopOffer>> offers, Func<uint, int?> held, Func<ShopOffer, bool> open, IReadOnlySet<uint> kept)
    {
        ArgumentNullException.ThrowIfNull(wishes);
        ArgumentNullException.ThrowIfNull(offers);
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(kept);
        return
        [
            .. wishes.Where(w => w.Item != 0 && !kept.Contains(ItemIds.Normalize(w.Item)) && held(w.Item) is null or 0).GroupBy(w => w.Item).OrderBy(g => g.Key)
                .Select(g => (Wishes: g, Offer: offers(g.Key).FirstOrDefault(o => !o.Ranked && (o.Seller is not null || o.Tribal) && Pays(o, held) && open(o))))
                .Where(g => g.Offer is not null)
                .Select(g => new Advice(g.Wishes.Key, AdviceKind.Buy, [], [.. g.Wishes.Select(w => w.Unlock).OfType<UnlockTarget>().DistinctBy(u => (u.Kind, u.Id))], g.Wishes.Select(w => w.Set).FirstOrDefault(s => s is not null), []) { Offer = g.Offer, Advances = true }),
        ];
    }

    /// <summary>Every part of the price is held; the same currency may be asked twice.</summary>
    public static bool Pays(ShopOffer offer, Func<uint, int?> held)
    {
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentNullException.ThrowIfNull(held);
        return offer.Costs.Count > 0 && offer.Costs.All(c => c is { Currency: not 0, Count: not 0 }) && offer.Costs.GroupBy(c => c.Currency).All(g => held(g.Key) is { } have && have >= g.Sum(c => (long)c.Count));
    }
}

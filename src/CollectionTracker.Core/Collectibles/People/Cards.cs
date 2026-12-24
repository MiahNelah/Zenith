using System.Globalization;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-800, R-801: a Triple Triad card; <see cref="Type"/>: empty for none.</summary>
public sealed record CardFacts(uint Id, int Top, int Right, int Bottom, int Left, int TypeId = 0, string Type = "", int Stars = 0);

/// <summary>Spec F78.</summary>
public static class Cards
{
    private const int Highest = 10;

    /// <summary>R-800: top, right, bottom, left; empty when not known.</summary>
    public static IReadOnlyList<string> Digits(CardFacts? card)
    {
        if (card is null)
        {
            return [];
        }

        int[] values = [card.Top, card.Right, card.Bottom, card.Left];
        return values.Any(v => v is < 1 or > Highest) ? [] : [.. values.Select(v => v == Highest ? "A" : v.ToString(CultureInfo.InvariantCulture))];
    }

    /// <summary>R-800: where the symbol of a type is in the game's drawing of a card, null for none.</summary>
    public static int? Symbol(CardFacts? card) => card?.TypeId switch
    {
        1 => 38, // primals
        2 => 60, // scions
        3 => 82, // beastmen
        4 => 16, // Garlemald
        _ => null,
    };

    /// <summary>R-826: the items that only hold cards, with these cards.</summary>
    /// <param name="cardOf">0 for an item that is not a card.</param>
    public static IReadOnlyDictionary<uint, IReadOnlyList<uint>> Packs(IReadOnlyDictionary<uint, IReadOnlyList<uint>> containers, Func<uint, uint> cardOf)
    {
        ArgumentNullException.ThrowIfNull(containers);
        ArgumentNullException.ThrowIfNull(cardOf);
        return containers.Where(c => c.Value.Count > 0 && c.Value.All(i => cardOf(i) != 0)).ToDictionary(c => c.Key, c => (IReadOnlyList<uint>)[.. c.Value.Select(cardOf).Distinct()]);
    }

    /// <summary>R-826: obtained / total; null when not known.</summary>
    public static (int Owned, int Total)? Count(IReadOnlyList<uint>? cards, Func<uint, bool>? owned) => cards is not { Count: > 0 } || owned is null ? null : (cards.Count(owned), cards.Count);

    /// <summary>R-801.</summary>
    public static string? TypeOf(CardFacts? card) => card is null || card.TypeId == 0 || string.IsNullOrWhiteSpace(card.Type) ? null : card.Type.Trim();

    /// <summary>R-1345: the value of each side, by facet.</summary>
    private static readonly (string Id, Text Label, Func<CardFacts, int> Of)[] Sides =
        [("cardtop", Text.CardTop, c => c.Top), ("cardbottom", Text.CardBottom, c => c.Bottom), ("cardleft", Text.CardLeft, c => c.Left), ("cardright", Text.CardRight, c => c.Right)];

    /// <summary>R-1345: to list, sort and filter; the best value is written as in the game.</summary>
    public static IReadOnlyList<Facet> Values(IEnumerable<CardFacts> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        var known = cards.Where(c => Digits(c).Count > 0).DistinctBy(c => c.Id).ToList();
        static string Key(int value) => value.ToString(CultureInfo.InvariantCulture);
        return [.. Sides.Select(s => new Facet(
            s.Id,
            s.Label,
            [.. known.Select(s.Of).Distinct().Order().Select(v => new FacetOption(Key(v), v == Highest ? "A" : Key(v)))],
            known.ToDictionary(c => c.Id, c => (IReadOnlyList<string>)[Key(s.Of(c))])) { FilterOnly = true, Narrow = true, Shown = true })];
    }

    /// <summary>R-801, R-1356: the types in use, in the game's order.</summary>
    /// <param name="normal">The name of what has no type.</param>
    public static Facet Types(IEnumerable<CardFacts> cards, string normal)
    {
        ArgumentNullException.ThrowIfNull(cards);
        static string Key(CardFacts card) => card.TypeId.ToString(CultureInfo.InvariantCulture);
        string? NameOf(CardFacts card) => card.TypeId == 0 ? normal : TypeOf(card);
        var all = cards.DistinctBy(c => c.Id).ToList();
        return new Facet(
            FacetBuilder.TypeFacet,
            Text.FacetType,
            [.. all.Where(c => NameOf(c) is not null).DistinctBy(c => c.TypeId).OrderBy(c => c.TypeId).Select(c => new FacetOption(Key(c), NameOf(c)!))],
            all.ToDictionary(c => c.Id, c => (IReadOnlyList<string>)(NameOf(c) is null ? [] : [Key(c)])))
        {
            Shown = true,
            Pictures = all.Where(c => Symbol(c) is not null).ToDictionary(c => c.Id, c => new CellPicture(0) { Symbol = (uint)Symbol(c)!.Value }), // R-1357
        };
    }
}

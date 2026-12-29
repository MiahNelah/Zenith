using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>Spec F206, F210: what the colour of an item says in the windows of the game.</summary>
public static class ShopStates
{
    /// <summary>R-2030: the red and the green stars are only for the player who asks for them.</summary>
    public static NameMark Shown(NameMark mark, bool missing, bool obtained)
        => (mark == NameMark.Missing && !missing) || (mark == NameMark.Obtained && !obtained) ? NameMark.None : mark;

    /// <summary>R-2010: a wish is said before what is missing, and never of what is obtained.</summary>
    /// <param name="has">See <see cref="Of"/>.</param>
    public static NameMark Mark(bool? has, bool wished) => has switch
    {
        true => NameMark.Obtained,
        _ when wished => NameMark.Wished,
        false => NameMark.Missing,
        null => NameMark.None,
    };

    /// <summary>R-2020: a duty has a star while it still gives something to collect, none once all is obtained; equipment only counts when it is wished.</summary>
    /// <param name="given">The state of each, and whether it is kept somewhere without being used yet.</param>
    /// <param name="wished">It gives something that is wished.</param>
    public static NameMark Duty(IEnumerable<(RowStatus? Status, bool Held)> given, bool wished)
    {
        ArgumentNullException.ThrowIfNull(given);
        return wished ? NameMark.Wished : given.Any(g => g is { Status: RowStatus.Missing or RowStatus.Available, Held: false }) ? NameMark.Missing : NameMark.None;
    }

    /// <summary>R-2000: true for what the character has, false for what is missing, null for what keeps its colour.</summary>
    /// <param name="pack">The cards of a pack of cards, null for any other item.</param>
    /// <param name="equipment">A piece of equipment is never said to be had: it may be worn, sold or given to another.</param>
    /// <param name="wanted">R-1960: this piece is missing to an outfit that is followed.</param>
    /// <param name="held">It is kept somewhere, and not used yet.</param>
    public static bool? Of((int Owned, int Total)? pack, bool equipment, bool wanted, RowStatus? status, bool held)
    {
        if (pack is { } cards)
        {
            return cards.Owned >= cards.Total; // even with one in the bags: it is about the cards
        }

        if (equipment)
        {
            return wanted && !held ? false : null;
        }

        return status switch
        {
            RowStatus.Owned => true,
            RowStatus.Missing or RowStatus.Available when !held => false,
            _ => null,
        };
    }
}

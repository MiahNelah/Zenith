namespace Zenith.Core.Collectibles;

/// <summary>A set of the dreamfitting. <paramref name="Names"/>: its own and those of the outfits with the same pieces, for the game leaves many without one.</summary>
public sealed record FittingSet(uint Id, IReadOnlyList<uint> Pieces, IReadOnlyList<string> Names);

/// <summary>Spec F207: the sets of the dreamfitting, known by the text the game writes.</summary>
public sealed class FittingSets
{
    private readonly Dictionary<uint, IReadOnlyList<uint>> pieces;
    private readonly ShopNames names;

    public FittingSets(IEnumerable<FittingSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        FittingSet[] all = [.. sets.Where(s => s.Pieces.Count > 0)];
        pieces = all.ToDictionary(s => s.Id, s => s.Pieces);
        names = new ShopNames(all.SelectMany(s => s.Names.Distinct(StringComparer.Ordinal).Select(n => (s.Id, n))));
    }

    /// <summary>R-1970: the text names a set, and not an item.</summary>
    public bool Names(string? text) => names.Find(text).Count > 0;

    /// <summary>R-1970: null when it names nothing, or sets that do not agree.</summary>
    public bool? Complete(string? text, Func<IReadOnlyList<uint>, bool?> state)
    {
        ArgumentNullException.ThrowIfNull(state);
        bool?[] told = [.. names.Find(text).Select(id => state(pieces[id])).Distinct()];
        return told is [var only] ? only : null;
    }

    /// <summary>R-2010: the set it names has a piece that is wished.</summary>
    public bool Wished(string? text, Func<uint, bool> wished) => names.Wished(text, id => pieces[id].Any(wished));
}

namespace Zenith.Core.Overview;

/// <summary>
/// Spec F181: the pieces of an outfit given to the game's fitting window, one at each update. The first one the window takes is tried on as the
/// game does, which clears what was there; the others have to be kept with it (R-1711).
/// </summary>
public sealed class OutfitTryOn
{
    private readonly Queue<uint> pieces = new();

    public bool Waits => pieces.Count > 0;

    /// <summary>R-1711: a piece of this outfit is already in the window.</summary>
    public bool Keeps { get; private set; }

    /// <summary>In the place of the outfit that was being tried on.</summary>
    public void Start(IEnumerable<uint> outfit)
    {
        ArgumentNullException.ThrowIfNull(outfit);
        pieces.Clear();
        foreach (var piece in outfit.Where(p => p != 0).Distinct())
        {
            pieces.Enqueue(piece);
        }

        Keeps = false;
    }

    /// <returns>The piece to try on now, 0 for none.</returns>
    public uint Next() => pieces.TryDequeue(out var piece) ? piece : 0;

    /// <param name="taken">What the window said of the last piece: it refuses those the character cannot wear.</param>
    public void Tried(bool taken) => Keeps |= taken;
}

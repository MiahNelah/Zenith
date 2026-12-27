namespace Zenith.Core.Overview;

/// <summary>
/// Spec F181: the pieces of an outfit given to the game's fitting window, one at each update. The window only shows them together while its
/// own option to keep the pieces is on: the first one opens it, the others wait for this option.
/// </summary>
public sealed class OutfitTryOn
{
    /// <summary>R-1711: how long they wait, in milliseconds.</summary>
    public const long Patience = 60_000;

    private readonly Queue<uint> pieces = new();
    private bool opened;
    private long until;

    public bool Waits => pieces.Count > 0;

    /// <summary>In the place of the outfit that was being tried on.</summary>
    public void Start(IEnumerable<uint> outfit, long now)
    {
        ArgumentNullException.ThrowIfNull(outfit);
        pieces.Clear();
        foreach (var piece in outfit.Where(p => p != 0).Distinct())
        {
            pieces.Enqueue(piece);
        }

        opened = false;
        until = now + Patience;
    }

    /// <param name="keeps">The window keeps the pieces already tried on.</param>
    /// <returns>The piece to try on now, 0 for none.</returns>
    public uint Next(bool keeps, long now)
    {
        if (now >= until)
        {
            pieces.Clear();
        }

        if (pieces.Count == 0 || (opened && !keeps))
        {
            return 0;
        }

        opened = true;
        return pieces.Dequeue();
    }
}

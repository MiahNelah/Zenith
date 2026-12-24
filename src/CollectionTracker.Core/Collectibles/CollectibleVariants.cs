namespace CollectionTracker.Core.Collectibles;

/// <summary>
/// Reviewed variant table (spec F12, R-114): sheet rows that are alternative appearances of another row.
/// Checked against game data and FFXIV Collect, which lists only the target rows.
/// </summary>
public static class CollectibleVariants
{
    private static readonly Dictionary<uint, uint> Minions = new()
    {
        [68] = 67, [69] = 67, [70] = 67, // héros de la Lumière (Minion of Light)
        [72] = 71, [73] = 71, [74] = 71, // dirigeant miniature: Merlwyb, Kan-E, Raubahn
    };

    private static readonly Dictionary<uint, uint> None = [];

    public static IReadOnlyDictionary<uint, uint> For(CollectibleKind kind) => kind == CollectibleKind.Minion ? Minions : None;
}

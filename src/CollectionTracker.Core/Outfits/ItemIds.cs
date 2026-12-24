namespace CollectionTracker.Core.Outfits;

/// <summary>Spec F2: item id normalisation.</summary>
public static class ItemIds
{
    public const uint HqOffset = 1_000_000;
    public const uint CollectableOffset = 500_000;

    /// <summary>Strips the HQ / collectable offsets. Idempotent (I-10).</summary>
    public static uint Normalize(uint raw) => raw switch
    {
        >= HqOffset and < HqOffset + CollectableOffset => raw - HqOffset,
        >= CollectableOffset and < HqOffset => raw - CollectableOffset,
        _ => raw,
    };
}

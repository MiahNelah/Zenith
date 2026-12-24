namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec F148: the mementos of the game's collection menu (McGuffin rows).</summary>
public static class Mementos
{
    public static IReadOnlyList<RawCollectible> Rows(IEnumerable<(uint Id, string? Name, uint Icon, int Order)> rows)
        => [.. rows.Where(r => r.Id != 0 && !string.IsNullOrWhiteSpace(r.Name)).DistinctBy(r => r.Id).OrderBy(r => r.Order).ThenBy(r => r.Id).Select((r, i) => new RawCollectible(r.Id, r.Name!.Trim(), r.Icon, i + 1))];
}

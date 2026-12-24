namespace CollectionTracker.Core.Collectibles;

/// <summary>Row filters shared by the sheet mappings (spec F18).</summary>
public static class RawCollectibles
{
    /// <summary>Spec R-170: drops rows whose icon is also used by another row (generic icon). Icon 0 is left to R-112.</summary>
    public static IReadOnlyList<RawCollectible> WithoutSharedIcons(IEnumerable<RawCollectible> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var list = rows.ToList();
        var uses = new Dictionary<uint, int>();
        foreach (var row in list)
        {
            uses[row.Icon] = uses.GetValueOrDefault(row.Icon) + 1;
        }

        return [.. list.Where(r => r.Icon == 0 || uses[r.Icon] == 1)];
    }
}

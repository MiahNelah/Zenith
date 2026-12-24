using System.Globalization;
using CollectionTracker.Core.Collectibles;

namespace CollectionTracker.Core.Overview;

/// <summary>R-201a: the patch of every item, by ranges (LuminaSupplemental).</summary>
public sealed class PatchRanges
{
    private readonly List<(uint First, uint Last, string Patch, decimal Order)> ranges = [];

    private PatchRanges()
    {
    }

    public static PatchRanges Parse(string csv)
    {
        ArgumentNullException.ThrowIfNull(csv);
        var result = new PatchRanges();
        foreach (var cells in SupplementalCsv.Cells(csv, "StartItemId", "EndItemId", "PatchNo"))
        {
            var patch = cells[2].TrimEnd('a', 'b', 'c', 'h'); // "3.55b": a hotfix of the same patch
            if (uint.TryParse(cells[0], NumberStyles.None, CultureInfo.InvariantCulture, out var first)
                && uint.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out var last)
                && decimal.TryParse(patch, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var order))
            {
                result.ranges.Add((first, last, patch, order));
            }
        }

        return result;
    }

    /// <summary>The latest patch among these items; null when one of them is unknown.</summary>
    public string? Latest(IReadOnlyList<uint> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var found = items.Select(i => ranges.FindIndex(r => i >= r.First && i <= r.Last)).ToList();
        return found.Count == 0 || found.Contains(-1) ? null : ranges[found.MaxBy(i => ranges[i].Order)].Patch;
    }
}

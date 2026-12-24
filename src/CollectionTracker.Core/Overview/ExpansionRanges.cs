using System.Globalization;
using System.Text;
using System.Text.Json;
using CollectionTracker.Core.Collectibles;

namespace CollectionTracker.Core.Overview;

/// <summary>R-936: the expansion of the items, by ranges.</summary>
public sealed class ExpansionRanges
{
    private readonly List<(uint First, uint Last, int Expansion)> ranges;

    private ExpansionRanges(IEnumerable<(uint First, uint Last, int Expansion)> known)
    {
        ranges = [.. known.OrderBy(r => r.First)];
    }

    public int Count => ranges.Count;

    /// <summary>From the patches of LuminaSupplemental; neighbours of the same expansion are joined.</summary>
    public static ExpansionRanges FromPatches(string csv)
    {
        ArgumentNullException.ThrowIfNull(csv);
        var known = new List<(uint First, uint Last, int Expansion)>();
        foreach (var cells in SupplementalCsv.Cells(csv, "StartItemId", "EndItemId", "PatchNo"))
        {
            if (uint.TryParse(cells[0], NumberStyles.None, CultureInfo.InvariantCulture, out var first)
                && uint.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out var last)
                && Expansions.FromPatch(cells[2]) is { } expansion)
            {
                known.Add((first, last, expansion));
            }
        }

        return Join(known);
    }

    internal IReadOnlyList<(uint First, uint Last, int Expansion)> All => ranges;

    internal static ExpansionRanges Join(IEnumerable<(uint First, uint Last, int Expansion)> known)
    {
        var joined = new List<(uint First, uint Last, int Expansion)>();
        foreach (var range in known.OrderBy(r => r.First))
        {
            if (joined.Count > 0 && joined[^1] is var before && before.Expansion == range.Expansion && range.First <= before.Last + 1)
            {
                joined[^1] = before with { Last = Math.Max(before.Last, range.Last) };
            }
            else
            {
                joined.Add(range);
            }
        }

        return new ExpansionRanges(joined);
    }

    /// <summary>Knows nothing when the resource is missing or invalid.</summary>
    public static ExpansionRanges Parse(string? json)
    {
        var known = new List<(uint First, uint Last, int Expansion)>();
        if (string.IsNullOrWhiteSpace(json))
        {
            return new ExpansionRanges(known);
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out var v) && v == 1
                && root.TryGetProperty("ranges", out var all) && all.ValueKind == JsonValueKind.Array)
            {
                foreach (var range in all.EnumerateArray())
                {
                    if (range.ValueKind == JsonValueKind.Array && range.GetArrayLength() == 3 && range.EnumerateArray().All(n => n.ValueKind == JsonValueKind.Number)
                        && range[0].TryGetUInt32(out var first) && range[1].TryGetUInt32(out var last) && range[2].TryGetInt32(out var expansion) && first <= last && expansion >= 0)
                    {
                        known.Add((first, last, expansion));
                    }
                }
            }
        }
        catch (JsonException)
        {
            known.Clear();
        }

        return new ExpansionRanges(known);
    }

    public string Serialize()
    {
        var text = new StringBuilder("{\"version\":1,\"ranges\":[");
        text.AppendJoin(',', ranges.Select(r => string.Create(CultureInfo.InvariantCulture, $"[{r.First},{r.Last},{r.Expansion}]")));
        return text.Append("]}").ToString();
    }

    public int? Of(uint item)
    {
        var (low, high) = (0, ranges.Count - 1);
        while (low <= high)
        {
            var middle = (low + high) / 2;
            if (item < ranges[middle].First)
            {
                high = middle - 1;
            }
            else if (item > ranges[middle].Last)
            {
                low = middle + 1;
            }
            else
            {
                return ranges[middle].Expansion;
            }
        }

        return null;
    }
}

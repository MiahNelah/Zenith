using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Overview;

/// <summary>Facets several sections share (R-475, R-506, R-531).</summary>
public static class FacetBuilder
{
    public const string JobFacet = "job";
    public const string RegionFacet = "region";
    public const string TypeFacet = "type";

    /// <summary>R-1320: what each line is, by the game's number; 0 or no name for none.</summary>
    public static Facet Named(string id, Text label, IEnumerable<(uint Id, uint Key, string? Name)> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        static string KeyOf(uint key) => key.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var told = lines.Where(l => l.Key != 0 && !string.IsNullOrWhiteSpace(l.Name)).DistinctBy(l => l.Id).ToList();
        return new Facet(
            id,
            label,
            [.. told.DistinctBy(l => l.Key).OrderBy(l => l.Key).Select(l => new FacetOption(KeyOf(l.Key), l.Name!.Trim()))],
            told.ToDictionary(l => l.Id, l => (IReadOnlyList<string>)[KeyOf(l.Key)]));
    }

    /// <summary>R-1350: a number of each line, none for 0.</summary>
    public static Facet Numbers(string id, Text label, IEnumerable<(uint Id, uint Value)> lines)
        => Named(id, label, lines.Select(l => (l.Id, l.Value, (string?)l.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)))) with { Narrow = true };

    /// <summary>R-1350: names without a number of their own, in their order.</summary>
    public static Facet Names(string id, Text label, IEnumerable<(uint Id, string? Name)> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var all = lines.ToList();
        var ranks = all.Where(l => !string.IsNullOrWhiteSpace(l.Name)).Select(l => l.Name!.Trim()).Distinct(StringComparer.Ordinal).Order(StringComparer.CurrentCultureIgnoreCase).Index().ToDictionary(n => n.Item, n => (uint)n.Index + 1, StringComparer.Ordinal);
        return Named(id, label, all.Select(l => (l.Id, l.Name is { } name && ranks.TryGetValue(name.Trim(), out var rank) ? rank : 0u, l.Name)));
    }

    /// <summary>R-1350: lines that have several answers.</summary>
    public static Facet Several(string id, Text label, IReadOnlyList<string> answers, IEnumerable<(uint Id, IReadOnlyList<int> Ranks)> lines)
    {
        static string KeyOf(int rank) => rank.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new Facet(id, label, [.. answers.Select((a, i) => new FacetOption(KeyOf(i), a))], lines.DistinctBy(l => l.Id).ToDictionary(l => l.Id, l => (IReadOnlyList<string>)[.. l.Ranks.Select(KeyOf)]));
    }

    /// <summary>Regions by expansion, then by name.</summary>
    public static Facet Region(IReadOnlyList<(uint Id, string? Region, int? Expansion)> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var options = items
            .Where(i => !string.IsNullOrWhiteSpace(i.Region))
            .GroupBy(i => i.Region!.Trim(), StringComparer.Ordinal)
            .OrderBy(g => g.Min(i => i.Expansion ?? int.MaxValue))
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new FacetOption(g.Key, g.Key));
        return new Facet(RegionFacet, Text.FacetRegion, [.. options],
            items.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g.Where(i => !string.IsNullOrWhiteSpace(i.Region)).Select(i => i.Region!.Trim()).Distinct(StringComparer.Ordinal)])); // R-1131
    }

    /// <summary>The jobs in use, in the given order; then the names that are not jobs ("all classes"), sorted.</summary>
    public static Facet Job(IReadOnlyDictionary<uint, IReadOnlyList<string>> jobsOf, IReadOnlyList<string> jobOrder)
    {
        ArgumentNullException.ThrowIfNull(jobsOf);
        ArgumentNullException.ThrowIfNull(jobOrder);
        var used = jobsOf.Values.SelectMany(j => j).ToHashSet(StringComparer.Ordinal);
        var known = jobOrder.Where(used.Contains).Distinct(StringComparer.Ordinal).ToList();
        return new Facet(JobFacet, Text.FacetJob, [.. known.Concat(used.Except(known, StringComparer.Ordinal).Order(StringComparer.Ordinal)).Select(j => new FacetOption(j, j))], jobsOf);
    }
}

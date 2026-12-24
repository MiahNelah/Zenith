using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Overview;

public sealed record FacetOption(string Key, string Label);

/// <summary>R-474: one more filter of a section; <see cref="Values"/> gives the option keys an item belongs to.</summary>
public sealed record Facet(string Id, Text Label, IReadOnlyList<FacetOption> Options, IReadOnlyDictionary<uint, IReadOnlyList<string>> Values)
{
    /// <summary>R-531: offered as a grouping, not as a filter.</summary>
    public bool GroupOnly { get; init; }

    /// <summary>R-647: offered as a filter, not as a grouping.</summary>
    public bool FilterOnly { get; init; }

    /// <summary>R-532: an option that overlaps the others, never a group.</summary>
    public string? NotGroup { get; init; }

    /// <summary>R-1350: short values, in a narrow column.</summary>
    public bool Narrow { get; init; }

    /// <summary>R-1345: its column is shown at first.</summary>
    public bool Shown { get; init; }

    /// <summary>R-1352: for its column.</summary>
    public IReadOnlyDictionary<uint, CellPicture>? Pictures { get; init; }

    /// <summary>R-884: answered by yes or no.</summary>
    public bool YesNo { get; init; }

    /// <summary>R-884: instead of <see cref="Values"/>, for what is read elsewhere.</summary>
    public Func<uint, IReadOnlyList<string>>? KeysOf { get; init; }

    public IReadOnlyList<string> Of(uint id) => KeysOf is { } read ? read(id) : Values.GetValueOrDefault(id) ?? [];
}

/// <summary>Spec R-474.</summary>
public static class Facets
{
    /// <summary>R-474: in every chosen facet; a choice that is not offered counts as "all".</summary>
    public static bool Matches(IReadOnlyList<Facet> facets, IReadOnlyDictionary<string, string> chosen, uint id)
    {
        ArgumentNullException.ThrowIfNull(facets);
        ArgumentNullException.ThrowIfNull(chosen);
        return facets.All(f => Chosen(f, chosen) is not { } key || f.Of(id).Contains(key, StringComparer.Ordinal));
    }

    public static bool Active(IReadOnlyList<Facet> facets, IReadOnlyDictionary<string, string> chosen)
    {
        ArgumentNullException.ThrowIfNull(facets);
        ArgumentNullException.ThrowIfNull(chosen);
        return facets.Any(f => Chosen(f, chosen) is not null);
    }

    private static string? Chosen(Facet facet, IReadOnlyDictionary<string, string> chosen)
        => chosen.TryGetValue(facet.Id, out var key) && facet.Options.Any(o => o.Key == key) ? key : null;
}

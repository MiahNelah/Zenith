using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Overview;

/// <summary>Spec R-535: groupings of the outfits, by job then by level.</summary>
public static class OutfitFacets
{
    public static IReadOnlyList<Facet> Build(IReadOnlyList<(uint SetId, IReadOnlyList<string> Jobs, int Level)> sets, IReadOnlyList<string> jobOrder)
    {
        ArgumentNullException.ThrowIfNull(sets);
        return
        [
            FacetBuilder.Job(sets.ToDictionary(s => s.SetId, s => s.Jobs), jobOrder) with { GroupOnly = true },
            Weapons.LevelFacetOf([.. sets.Select(s => (s.SetId, s.Level))]) with { GroupOnly = true },
        ];
    }
}

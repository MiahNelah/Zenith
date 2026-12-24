using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Outfits;

public sealed record CollectionSummary(int Sets, int CompleteSets, int Pieces, int AcquiredPieces);

public sealed record CollectionView(IReadOnlyList<SetEntry> Entries, CollectionSummary Summary, IReadOnlyList<string> Categories, int Excluded = 0)
{
    /// <summary>R-1114, R-1125.</summary>
    public GlobalEffects Effects { get; init; } = GlobalEffects.None;
}

/// <summary>Spec F11.</summary>
public static class CollectionViewBuilder
{
    public static CollectionView Build(
        IReadOnlyList<OutfitSet> catalog, OwnershipResolver resolver, OwnershipSnapshot ownership, ProgressOptions options, SourceMetadata metadata,
        ContentExclusion? exclusion = null, Func<OutfitSet, TrackingRule>? rulesOf = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(ownership);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(metadata);

        var entries = new List<SetEntry>(catalog.Count);
        int sets = 0, complete = 0, pieces = 0, acquired = 0;

        foreach (var set in catalog)
        {
            var progress = SetProgressCalculator.Compute(set, resolver, ownership, options);
            var sources = metadata.For(set.SetId); // R-103: only catalog sets are looked up
            var reasons = exclusion?.Why(sources) ?? GlobalFilter.None; // R-231
            if (exclusion is { OppositeGender: true } && set.Pieces.Count > 0 && set.Pieces.All(p => GenderRules.IsOppositeGender(p.Restriction, exclusion.Character)))
            {
                reasons |= GlobalFilter.OppositeGender; // R-1112
            }

            var excluded = reasons != GlobalFilter.None;
            var rules = excluded || rulesOf is null ? TrackingRule.None : rulesOf(set); // R-1123
            entries.Add(new SetEntry(progress, GenderRules.Classify(set), sources, excluded) { Filters = reasons, Rules = rules });

            if (progress.Completion == CompletionState.NotApplicable || excluded || rules != TrackingRule.None)
            {
                continue;
            }

            sets++;
            complete += progress.Completion == CompletionState.Complete ? 1 : 0;
            pieces += progress.Total;
            acquired += progress.Acquired;
        }

        var counted = entries.Where(e => !e.Excluded).ToList(); // R-232
        var sorted = CategoryFilter.Collect(counted.Select(e => e.Sources));

        return new CollectionView(entries, new CollectionSummary(sets, complete, pieces, acquired), sorted, entries.Count - counted.Count)
        {
            Effects = GlobalEffects.Of(entries.Select(e => (e.Filters, e.Rules))),
        };
    }
}

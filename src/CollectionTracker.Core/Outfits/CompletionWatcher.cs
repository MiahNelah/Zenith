namespace CollectionTracker.Core.Outfits;

/// <summary>Spec F27: one observation of the complete sets.</summary>
public sealed record CompletionObservation(ulong Character, ProgressOptions Options, bool Readable, IReadOnlySet<uint> Complete);

/// <summary>Spec F27: detects sets that became complete since the last readable observation.</summary>
public sealed class CompletionWatcher
{
    private (ulong Character, ProgressOptions Options, HashSet<uint> Complete)? reference;

    /// <summary>R-261.</summary>
    public static bool IsReadable(OwnershipSnapshot snapshot, ArmoirePolicy armoire)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return !snapshot.UnknownSources.Contains(OwnershipSource.Dresser)
               && (armoire == ArmoirePolicy.Exclude || !snapshot.UnknownSources.Contains(OwnershipSource.Armoire));
    }

    /// <summary>R-262, R-263: sets to notify, by increasing id.</summary>
    public IReadOnlyList<uint> Observe(CompletionObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        if (observation.Character == 0 || !observation.Readable)
        {
            return [];
        }

        var complete = observation.Complete.ToHashSet(); // own copy (the caller may change its set)
        if (reference is not { } r || r.Character != observation.Character || r.Options != observation.Options)
        {
            reference = (observation.Character, observation.Options, complete);
            return [];
        }

        var notified = complete.Where(id => !r.Complete.Contains(id)).Order().ToList();
        reference = (observation.Character, observation.Options, complete);
        return notified;
    }
}

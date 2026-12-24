using CollectionTracker.Core.Outfits;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Outfits;

internal static class Watch
{
    public static readonly ProgressOptions Options = ProgressOptions.Default;

    public static CompletionObservation Obs(ulong character, bool readable, params uint[] complete)
        => new(character, Options, readable, complete.ToHashSet());
}

[Trait("Feature", "F27")]
public sealed class CompletionWatcherTests
{
    [Fact]
    [Trait("Spec", "R-263")]
    public void Newly_complete_sets_are_notified_once()
    {
        var watcher = new CompletionWatcher();
        Assert.Empty(watcher.Observe(Watch.Obs(1, true, 10)));
        Assert.Equal([20u, 30u], watcher.Observe(Watch.Obs(1, true, 10, 30, 20)));
        Assert.Empty(watcher.Observe(Watch.Obs(1, true, 10, 20, 30)));
    }

    [Fact]
    [Trait("Spec", "R-261")]
    public void Readable_needs_the_dresser_and_the_armoire_when_it_counts()
    {
        var unknownArmoire = new OwnershipSnapshot(unknownSources: [OwnershipSource.Armoire, OwnershipSource.Retainers]);
        Assert.False(CompletionWatcher.IsReadable(unknownArmoire, ArmoirePolicy.CountAsAcquired));
        Assert.True(CompletionWatcher.IsReadable(unknownArmoire, ArmoirePolicy.Exclude));
        Assert.False(CompletionWatcher.IsReadable(new OwnershipSnapshot(unknownSources: [OwnershipSource.Dresser]), ArmoirePolicy.Exclude));
        Assert.True(CompletionWatcher.IsReadable(OwnershipSnapshot.Empty, ArmoirePolicy.CountAsAcquired));
    }

    [Property]
    [Trait("Spec", "I-260")]
    public bool Never_notifies_a_set_twice_while_it_stays_complete(byte[][] steps)
    {
        var watcher = new CompletionWatcher();
        var notifiedSinceLeft = new HashSet<uint>();
        var first = true;
        foreach (var step in steps ?? [])
        {
            var complete = (step ?? []).Select(b => (uint)(b % 8)).ToHashSet();
            var notified = watcher.Observe(new CompletionObservation(1, Watch.Options, true, complete));
            if (first && notified.Count > 0)
            {
                return false;
            }

            first = false;
            if (notified.Any(notifiedSinceLeft.Contains))
            {
                return false;
            }

            notifiedSinceLeft.IntersectWith(complete);
            notifiedSinceLeft.UnionWith(notified);
        }

        return true;
    }
}

[Trait("Feature", "F27")]
[Trait("Category", "Adversarial")]
public sealed class CompletionWatcherAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-262")]
    public void Data_arriving_late_does_not_flood_notifications()
    {
        var watcher = new CompletionWatcher();
        Assert.Empty(watcher.Observe(Watch.Obs(1, false)));
        Assert.Empty(watcher.Observe(Watch.Obs(1, true, 1, 2, 3, 4)));
    }

    [Fact]
    [Trait("Spec", "R-262")]
    public void Unreadable_observations_keep_the_reference()
    {
        var watcher = new CompletionWatcher();
        watcher.Observe(Watch.Obs(1, true, 1));
        Assert.Empty(watcher.Observe(Watch.Obs(1, false)));
        Assert.Equal([2u], watcher.Observe(Watch.Obs(1, true, 1, 2)));
    }

    [Fact]
    [Trait("Spec", "R-262")]
    public void Switching_character_resets_the_reference()
    {
        var watcher = new CompletionWatcher();
        watcher.Observe(Watch.Obs(1, true));
        Assert.Empty(watcher.Observe(Watch.Obs(2, true, 5, 6)));
        Assert.Empty(watcher.Observe(Watch.Obs(1, true, 5)));
    }

    [Fact]
    [Trait("Spec", "R-262")]
    public void Changing_counting_options_resets_the_reference()
    {
        var watcher = new CompletionWatcher();
        watcher.Observe(Watch.Obs(1, true));
        var armoireExcluded = new ProgressOptions(ArmoirePolicy.Exclude, OppositeGenderPolicy.Include, null);
        Assert.Empty(watcher.Observe(new CompletionObservation(1, armoireExcluded, true, new HashSet<uint> { 7 })));
    }

    [Fact]
    [Trait("Spec", "R-261")]
    public void No_character_is_ignored()
    {
        var watcher = new CompletionWatcher();
        watcher.Observe(Watch.Obs(1, true));
        Assert.Empty(watcher.Observe(Watch.Obs(0, true, 9)));
        Assert.Equal([9u], watcher.Observe(Watch.Obs(1, true, 9)));
    }

    [Fact]
    [Trait("Spec", "I-260")]
    public void A_set_completed_again_after_losing_a_piece_is_notified_again()
    {
        var watcher = new CompletionWatcher();
        watcher.Observe(Watch.Obs(1, true));
        Assert.Equal([3u], watcher.Observe(Watch.Obs(1, true, 3)));
        Assert.Empty(watcher.Observe(Watch.Obs(1, true)));
        Assert.Equal([3u], watcher.Observe(Watch.Obs(1, true, 3)));
    }

    [Fact]
    [Trait("Spec", "R-263")]
    public void The_caller_changing_its_set_afterwards_does_not_corrupt_the_reference()
    {
        var watcher = new CompletionWatcher();
        var complete = new HashSet<uint> { 1 };
        watcher.Observe(new CompletionObservation(1, Watch.Options, true, complete));
        complete.Add(2);
        Assert.Equal([2u], watcher.Observe(Watch.Obs(1, true, 1, 2)));
    }

    [Fact]
    [Trait("Spec", "R-263")]
    public void Null_observation_is_rejected()
        => Assert.Throws<ArgumentNullException>(() => new CompletionWatcher().Observe(null!));
}

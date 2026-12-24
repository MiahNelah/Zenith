using CollectionTracker.Core.Outfits;
using FsCheck.Xunit;
using static CollectionTracker.Core.Tests.Outfits.OwnershipTestData;

namespace CollectionTracker.Core.Tests.Outfits;

internal static class ProgressHelpers
{
    public static SetProgress Progress(OutfitSet set, OwnershipSnapshot o, ProgressOptions? options = null, IReadOnlyList<OutfitSet>? catalog = null)
        => SetProgressCalculator.Compute(set, new OwnershipResolver(catalog ?? [set]), o, options ?? ProgressOptions.Default);

    public static OwnershipSnapshot Registered(uint setId, params EquipSlot[] slots)
        => new(dresserSets: new Dictionary<uint, SlotMask> { [setId] = SlotMask.Of(slots) });
}

[Trait("Feature", "F4")]
public sealed class SetProgressTests
{
    private static readonly OutfitSet Outfit = Set(100, P(1, EquipSlot.Head), P(2, EquipSlot.Body), P(3, EquipSlot.Feet));

    [Fact]
    [Trait("Spec", "R-30")]
    public void All_registered_is_complete()
    {
        var progress = ProgressHelpers.Progress(Outfit, ProgressHelpers.Registered(100, EquipSlot.Head, EquipSlot.Body, EquipSlot.Feet));

        Assert.Equal(CompletionState.Complete, progress.Completion);
        Assert.Equal((3, 3, 3), (progress.Total, progress.Acquired, progress.Owned));
        Assert.Equal(1.0, progress.Ratio);
    }

    [Fact]
    [Trait("Spec", "R-34")]
    public void Partially_registered_is_in_progress()
    {
        var o = new OwnershipSnapshot(
            inventory: [3],
            dresserSets: new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Head) });

        var progress = ProgressHelpers.Progress(Outfit, o);

        Assert.Equal(CompletionState.InProgress, progress.Completion);
        Assert.Equal((3, 1, 2), (progress.Total, progress.Acquired, progress.Owned));
        Assert.Equal(new[] { PieceState.Registered, PieceState.Missing, PieceState.InInventory }, progress.Pieces.Select(p => p.State));
    }

    [Property]
    [Trait("Spec", "I-30")]
    public bool Counters_are_ordered(byte[] d, byte[] a, byte[] i, byte[] s, byte[] r, ushort[] masks, bool excludeArmoire, bool excludeGender, byte gender)
    {
        var options = Options(excludeArmoire, excludeGender, gender);
        var o = Snapshot(d, a, i, s, r, masks);
        return SampleCatalog.All(set =>
        {
            var p = ProgressHelpers.Progress(set, o, options, SampleCatalog);
            return 0 <= p.Acquired && p.Acquired <= p.Owned && p.Owned <= p.Total && p.Total <= set.Pieces.Count
                && p.Ratio is >= 0 and <= 1;
        });
    }

    [Property]
    [Trait("Spec", "I-31")]
    public bool Completion_follows_the_rules(byte[] d, byte[] a, byte[] i, byte[] s, byte[] r, ushort[] masks, bool excludeArmoire, bool excludeGender, byte gender)
    {
        var options = Options(excludeArmoire, excludeGender, gender);
        var o = Snapshot(d, a, i, s, r, masks);
        return SampleCatalog.All(set =>
        {
            var p = ProgressHelpers.Progress(set, o, options, SampleCatalog);
            var anyArmoireExcluded = p.Pieces.Any(x => x.Counting == PieceCounting.ExcludedArmoire);
            var expected = p.Total == 0
                ? anyArmoireExcluded ? CompletionState.Complete : CompletionState.NotApplicable
                : p.Acquired == p.Total ? CompletionState.Complete
                : p.Owned == 0 ? CompletionState.NotStarted
                : CompletionState.InProgress;
            return p.Completion == expected;
        });
    }

    internal static ProgressOptions Options(bool excludeArmoire, bool excludeGender, byte gender) => new(
        excludeArmoire ? ArmoirePolicy.Exclude : ArmoirePolicy.CountAsAcquired,
        excludeGender ? OppositeGenderPolicy.Exclude : OppositeGenderPolicy.Include,
        (gender % 3) switch { 0 => Gender.Male, 1 => Gender.Female, _ => null });
}

/// <summary>R-35: pieces stored one by one in the glamour dresser count as acquired.</summary>
[Trait("Feature", "F4")]
[Trait("Category", "Adversarial")]
public sealed class LooseDresserPiecesAdversarialTests
{
    // Real case from the user's data: Tenue de Hraesvelgr, 5 pieces loose in the dresser, none accepted by the armoire.
    private static readonly OutfitSet Hraesvelgr = Set(45405,
        P(30762, EquipSlot.Head), P(30763, EquipSlot.Body), P(30764, EquipSlot.Hands), P(30765, EquipSlot.Legs), P(30766, EquipSlot.Feet));

    [Fact]
    [Trait("Spec", "R-35")]
    public void All_pieces_loose_in_the_dresser_is_complete()
    {
        var p = ProgressHelpers.Progress(Hraesvelgr, new OwnershipSnapshot(dresser: [30762, 30763, 30764, 30765, 30766]));

        Assert.Equal(CompletionState.Complete, p.Completion);
        Assert.Equal((5, 5, 5), (p.Total, p.Acquired, p.Owned));
        Assert.All(p.Pieces, x => Assert.True(x.IsAcquired));
    }

    [Fact]
    [Trait("Spec", "R-35")]
    public void Mix_of_registered_loose_and_armoire_is_complete()
    {
        var o = new OwnershipSnapshot(
            dresser: [30763, 30764],
            armoire: [30765, 30766],
            dresserSets: new Dictionary<uint, SlotMask> { [45405] = SlotMask.Of(EquipSlot.Head) });

        Assert.Equal(CompletionState.Complete, ProgressHelpers.Progress(Hraesvelgr, o).Completion);
    }

    [Fact]
    [Trait("Spec", "R-21")]
    public void Hq_ids_loose_in_the_dresser_count()
    {
        var o = new OwnershipSnapshot(dresser: Hraesvelgr.Pieces.Select(x => x.ItemId + ItemIds.HqOffset));
        Assert.Equal(CompletionState.Complete, ProgressHelpers.Progress(Hraesvelgr, o).Completion);
    }

    [Fact]
    [Trait("Spec", "R-320")]
    public void Piece_locked_in_another_set_is_acquired()
    {
        var other = Set(45999, P(30766, EquipSlot.Feet));
        var o = new OwnershipSnapshot(
            dresser: [30762, 30763, 30764, 30765],
            dresserSets: new Dictionary<uint, SlotMask> { [45999] = SlotMask.Of(EquipSlot.Feet) });

        var p = ProgressHelpers.Progress(Hraesvelgr, o, catalog: [Hraesvelgr, other]);

        Assert.Equal(PieceState.InOtherSet, p.Pieces[4].State);
        Assert.Equal((5, CompletionState.Complete), (p.Acquired, p.Completion)); // R-320 (was R-35: not acquired)
    }

    [Theory]
    [Trait("Spec", "R-35")]
    [InlineData("inventory")]
    [InlineData("saddlebag")]
    [InlineData("retainers")]
    public void Pieces_outside_dresser_and_armoire_are_owned_but_not_acquired(string source)
    {
        uint[] ids = [.. Hraesvelgr.Pieces.Select(x => x.ItemId)];
        var o = source switch
        {
            "inventory" => new OwnershipSnapshot(inventory: ids),
            "saddlebag" => new OwnershipSnapshot(saddlebag: ids),
            _ => new OwnershipSnapshot(retainers: ids),
        };

        var p = ProgressHelpers.Progress(Hraesvelgr, o);
        Assert.Equal((0, 5, CompletionState.InProgress), (p.Acquired, p.Owned, p.Completion));
    }

    [Fact]
    [Trait("Spec", "I-41")]
    public void Exclude_armoire_policy_keeps_loose_dresser_pieces_counted_and_acquired()
    {
        var o = new OwnershipSnapshot(dresser: [30762, 30763, 30764], armoire: [30765, 30766]);
        var p = ProgressHelpers.Progress(Hraesvelgr, o, new ProgressOptions(Armoire: ArmoirePolicy.Exclude));

        Assert.Equal((3, 3, CompletionState.Complete), (p.Total, p.Acquired, p.Completion));
    }
}

[Trait("Feature", "F4")]
[Trait("Category", "Adversarial")]
public sealed class SetProgressAdversarialTests
{
    private static readonly OutfitSet Outfit = Set(100, P(1, EquipSlot.Head), P(2, EquipSlot.Body));

    [Fact]
    [Trait("Spec", "R-33")]
    public void Nothing_owned_is_not_started()
    {
        var p = ProgressHelpers.Progress(Outfit, OwnershipSnapshot.Empty);
        Assert.Equal(CompletionState.NotStarted, p.Completion);
        Assert.Equal(0.0, p.Ratio);
    }

    [Fact]
    [Trait("Spec", "R-34")]
    public void Everything_owned_but_nothing_registered_is_in_progress_not_complete()
    {
        var p = ProgressHelpers.Progress(Outfit, new OwnershipSnapshot(inventory: [1], retainers: [2]));
        Assert.Equal(CompletionState.InProgress, p.Completion);
        Assert.Equal((2, 0, 2), (p.Total, p.Acquired, p.Owned));
    }

    [Fact]
    [Trait("Spec", "R-320")]
    public void Piece_locked_in_another_set_completes_this_one()
    {
        var other = Set(200, P(2, EquipSlot.Body));
        var o = new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask>
        {
            [100] = SlotMask.Of(EquipSlot.Head),
            [200] = SlotMask.Of(EquipSlot.Body),
        });

        var p = ProgressHelpers.Progress(Outfit, o, catalog: [Outfit, other]);

        Assert.Equal(CompletionState.Complete, p.Completion);
        Assert.Equal(PieceState.InOtherSet, p.Pieces[1].State);
        Assert.True(p.Pieces[1].IsAcquired);
    }

    [Fact]
    [Trait("Spec", "R-30")]
    public void Single_piece_set_registered_is_complete()
    {
        var solo = Set(300, P(9, EquipSlot.Ring));
        Assert.Equal(CompletionState.Complete, ProgressHelpers.Progress(solo, ProgressHelpers.Registered(300, EquipSlot.Ring)).Completion);
    }

    [Fact]
    [Trait("Spec", "R-32")]
    public void Zero_counted_pieces_by_gender_is_not_applicable_without_nan()
    {
        var femaleOnly = Set(300, P(9, EquipSlot.Body, GenderRestriction.FemaleOnly));
        var p = ProgressHelpers.Progress(femaleOnly, OwnershipSnapshot.Empty, new ProgressOptions(OppositeGender: OppositeGenderPolicy.Exclude, Character: Gender.Male));

        Assert.Equal(CompletionState.NotApplicable, p.Completion);
        Assert.Equal(0, p.Total);
        Assert.False(double.IsNaN(p.Ratio));
    }

    [Fact]
    public void Loose_duplicate_in_dresser_does_not_double_count()
    {
        var o = new OwnershipSnapshot(
            dresser: [1, 2, 1_000_001],
            dresserSets: new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Head, EquipSlot.Body) });

        var p = ProgressHelpers.Progress(Outfit, o);

        Assert.Equal((2, 2, 2), (p.Total, p.Acquired, p.Owned));
        Assert.Equal(CompletionState.Complete, p.Completion);
    }

    [Fact]
    public void Registered_slot_not_in_the_set_is_ignored()
    {
        // The dresser may report a slot the sheet leaves empty (corrupted or outdated data).
        var p = ProgressHelpers.Progress(Outfit, ProgressHelpers.Registered(100, EquipSlot.Head, EquipSlot.Ring));

        Assert.Equal((2, 1), (p.Total, p.Acquired));
        Assert.Equal(CompletionState.InProgress, p.Completion);
    }

    [Fact]
    public void Null_arguments_are_rejected()
    {
        var r = new OwnershipResolver([Outfit]);
        Assert.Throws<ArgumentNullException>(() => SetProgressCalculator.Compute(null!, r, OwnershipSnapshot.Empty, ProgressOptions.Default));
        Assert.Throws<ArgumentNullException>(() => SetProgressCalculator.Compute(Outfit, null!, OwnershipSnapshot.Empty, ProgressOptions.Default));
        Assert.Throws<ArgumentNullException>(() => SetProgressCalculator.Compute(Outfit, r, null!, ProgressOptions.Default));
        Assert.Throws<ArgumentNullException>(() => SetProgressCalculator.Compute(Outfit, r, OwnershipSnapshot.Empty, null!));
    }
}

using CollectionTracker.Core.Outfits;
using FsCheck.Xunit;
using static CollectionTracker.Core.Tests.Outfits.OwnershipTestData;

namespace CollectionTracker.Core.Tests.Outfits;

[Trait("Feature", "F5")]
public sealed class ArmoirePolicyTests
{
    private static readonly OutfitSet Outfit = Set(100, P(1, EquipSlot.Head), P(2, EquipSlot.Body));
    private static readonly ProgressOptions Exclude = new(Armoire: ArmoirePolicy.Exclude);

    [Fact]
    [Trait("Spec", "R-40")]
    public void Count_as_acquired_counts_armoire_pieces()
    {
        var p = ProgressHelpers.Progress(Outfit, new OwnershipSnapshot(armoire: [1]));

        Assert.Equal(PieceCounting.Counted, p.Pieces[0].Counting);
        Assert.True(p.Pieces[0].IsAcquired);
        Assert.Equal((2, 1), (p.Total, p.Acquired));
    }

    [Fact]
    [Trait("Spec", "R-41")]
    public void Exclude_removes_armoire_pieces_from_the_total()
    {
        var p = ProgressHelpers.Progress(Outfit, new OwnershipSnapshot(armoire: [1]), Exclude);

        Assert.Equal(PieceCounting.ExcludedArmoire, p.Pieces[0].Counting);
        Assert.Equal((1, 0), (p.Total, p.Acquired));
    }

    [Property]
    [Trait("Spec", "I-41")]
    public bool Policy_never_changes_completeness(byte[] d, byte[] a, byte[] i, byte[] s, byte[] r, ushort[] masks, bool excludeGender, byte gender)
    {
        var o = Snapshot(d, a, i, s, r, masks);
        var count = SetProgressTests.Options(false, excludeGender, gender);
        var exclude = SetProgressTests.Options(true, excludeGender, gender);
        return SampleCatalog.All(set =>
            (ProgressHelpers.Progress(set, o, count, SampleCatalog).Completion == CompletionState.Complete)
            == (ProgressHelpers.Progress(set, o, exclude, SampleCatalog).Completion == CompletionState.Complete));
    }

    [Property]
    [Trait("Spec", "I-42")]
    public bool Every_piece_in_set_or_armoire_means_complete(
        byte setIndex, ushort armoireBits, ushort looseBits, byte[] noise, bool excludeArmoire, bool excludeGender, byte gender)
    {
        var set = SampleCatalog[setIndex % SampleCatalog.Count];
        var armoire = new List<uint>();
        var loose = new List<uint>(Snapshot(noise, null, null, null, null, null).Dresser);
        var registered = SlotMask.None;
        for (var i = 0; i < set.Pieces.Count; i++)
        {
            if ((armoireBits & (1 << i)) != 0)
            {
                armoire.Add(set.Pieces[i].ItemId);
            }
            else if ((looseBits & (1 << i)) != 0)
            {
                loose.Add(set.Pieces[i].ItemId + (i % 2 == 0 ? 0 : ItemIds.HqOffset));
            }
            else
            {
                registered = registered.With(set.Pieces[i].Slot);
            }
        }

        // Noise: the same items may also be loose in the dresser, the inventory, or registered in other sets.
        var o = new OwnershipSnapshot(
            dresser: loose,
            dresserSets: SampleCatalog.ToDictionary(s => s.SetId, s => s.SetId == set.SetId ? registered : new SlotMask(armoireBits)),
            armoire: armoire,
            inventory: Snapshot(noise, null, null, null, null, null).Dresser);

        var options = SetProgressTests.Options(excludeArmoire, excludeGender, gender);
        var p = ProgressHelpers.Progress(set, o, options, SampleCatalog);
        var allGenderExcluded = p.Pieces.All(x => x.Counting == PieceCounting.ExcludedGender);
        return allGenderExcluded || p.Completion == CompletionState.Complete;
    }

    [Property]
    [Trait("Spec", "I-40")]
    public bool Policy_never_changes_piece_states(byte[] d, byte[] a, byte[] i, byte[] s, byte[] r, ushort[] masks)
    {
        var o = Snapshot(d, a, i, s, r, masks);
        return SampleCatalog.All(set =>
            ProgressHelpers.Progress(set, o, ProgressOptions.Default, SampleCatalog).Pieces.Select(x => x.State)
                .SequenceEqual(ProgressHelpers.Progress(set, o, Exclude, SampleCatalog).Pieces.Select(x => x.State)));
    }
}

[Trait("Feature", "F5")]
[Trait("Category", "Adversarial")]
public sealed class ArmoirePolicyAdversarialTests
{
    private static readonly OutfitSet Outfit = Set(100, P(1, EquipSlot.Head), P(2, EquipSlot.Body));
    private static readonly ProgressOptions Exclude = new(Armoire: ArmoirePolicy.Exclude);

    [Fact]
    [Trait("Spec", "R-31")]
    public void Exclude_with_every_piece_in_armoire_is_complete()
    {
        var p = ProgressHelpers.Progress(Outfit, new OwnershipSnapshot(armoire: [1, 2]), Exclude);

        Assert.Equal(CompletionState.Complete, p.Completion);
        Assert.Equal(0, p.Total);
        Assert.Equal(1.0, p.Ratio);
    }

    [Fact]
    public void Exclude_with_armoire_and_registered_mix_is_complete()
    {
        var o = new OwnershipSnapshot(armoire: [1], dresserSets: new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Body) });
        var p = ProgressHelpers.Progress(Outfit, o, Exclude);

        Assert.Equal(CompletionState.Complete, p.Completion);
        Assert.Equal((1, 1), (p.Total, p.Acquired));
    }

    [Fact]
    public void Count_as_acquired_with_one_missing_is_in_progress()
    {
        var p = ProgressHelpers.Progress(Outfit, new OwnershipSnapshot(armoire: [1]));
        Assert.Equal(CompletionState.InProgress, p.Completion);
    }

    [Fact]
    [Trait("Spec", "I-40")]
    public void Excluded_piece_keeps_its_armoire_state()
        => Assert.Equal(PieceState.InArmoire, ProgressHelpers.Progress(Outfit, new OwnershipSnapshot(armoire: [1]), Exclude).Pieces[0].State);

    [Fact]
    [Trait("Spec", "R-51")]
    public void Gender_exclusion_wins_over_armoire_exclusion()
    {
        var set = Set(100, P(1, EquipSlot.Head, GenderRestriction.FemaleOnly), P(2, EquipSlot.Body));
        var options = new ProgressOptions(ArmoirePolicy.Exclude, OppositeGenderPolicy.Exclude, Gender.Male);

        var p = ProgressHelpers.Progress(set, new OwnershipSnapshot(armoire: [1]), options);

        Assert.Equal(PieceCounting.ExcludedGender, p.Pieces[0].Counting);
    }

    [Fact]
    public void Piece_both_registered_and_in_armoire_stays_counted_under_exclude()
    {
        var o = new OwnershipSnapshot(armoire: [1], dresserSets: new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Head) });
        var p = ProgressHelpers.Progress(Outfit, o, Exclude);

        Assert.Equal(PieceCounting.Counted, p.Pieces[0].Counting);
        Assert.Equal(PieceState.Registered, p.Pieces[0].State);
    }

    [Fact]
    [Trait("Spec", "I-42")]
    public void Default_policy_with_every_piece_in_armoire_is_complete()
    {
        var p = ProgressHelpers.Progress(Outfit, new OwnershipSnapshot(armoire: [1, 2]));

        Assert.Equal(CompletionState.Complete, p.Completion);
        Assert.Equal((2, 2), (p.Total, p.Acquired));
    }

    [Theory]
    [Trait("Spec", "I-42")]
    [InlineData(ArmoirePolicy.CountAsAcquired)]
    [InlineData(ArmoirePolicy.Exclude)]
    public void Mix_of_set_and_armoire_is_complete_under_both_policies(ArmoirePolicy policy)
    {
        var o = new OwnershipSnapshot(armoire: [2], dresserSets: new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Head) });
        Assert.Equal(CompletionState.Complete, ProgressHelpers.Progress(Outfit, o, new ProgressOptions(Armoire: policy)).Completion);
    }

    [Fact]
    [Trait("Spec", "I-42")]
    public void Armoire_piece_also_registered_in_another_set_still_completes_this_one()
    {
        var other = Set(200, P(2, EquipSlot.Body));
        var o = new OwnershipSnapshot(
            armoire: [1, 2],
            dresser: [1],
            inventory: [2],
            dresserSets: new Dictionary<uint, SlotMask> { [200] = SlotMask.Of(EquipSlot.Body) });

        var p = ProgressHelpers.Progress(Outfit, o, catalog: [Outfit, other]);

        Assert.All(p.Pieces, x => Assert.Equal(PieceState.InArmoire, x.State));
        Assert.Equal(CompletionState.Complete, p.Completion);
    }

    [Fact]
    [Trait("Spec", "I-42")]
    public void One_piece_missing_besides_armoire_is_not_complete()
    {
        var three = Set(100, P(1, EquipSlot.Head), P(2, EquipSlot.Body), P(3, EquipSlot.Feet));
        Assert.Equal(CompletionState.InProgress, ProgressHelpers.Progress(three, new OwnershipSnapshot(armoire: [1, 2])).Completion);
    }

    [Fact]
    [Trait("Spec", "R-85")]
    public void Armoire_never_read_cannot_complete_a_set()
    {
        // If the armoire was never opened, its pieces are unknown: the UI warns instead of guessing.
        var o = new OwnershipSnapshot(unknownSources: [OwnershipSource.Armoire]);
        Assert.Equal(CompletionState.NotStarted, ProgressHelpers.Progress(Outfit, o).Completion);
    }

    [Fact]
    public void Armoire_excluded_and_gender_excluded_only_is_complete()
    {
        // total = 0 with at least one armoire exclusion -> R-31 wins over R-32.
        var set = Set(100, P(1, EquipSlot.Head, GenderRestriction.FemaleOnly), P(2, EquipSlot.Body));
        var options = new ProgressOptions(ArmoirePolicy.Exclude, OppositeGenderPolicy.Exclude, Gender.Male);

        Assert.Equal(CompletionState.Complete, ProgressHelpers.Progress(set, new OwnershipSnapshot(armoire: [2]), options).Completion);
    }
}

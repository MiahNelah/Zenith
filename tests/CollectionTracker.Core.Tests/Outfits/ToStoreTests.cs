using CollectionTracker.Core.Outfits;
using FsCheck.Xunit;
using static CollectionTracker.Core.Tests.Outfits.OwnershipTestData;

namespace CollectionTracker.Core.Tests.Outfits;

[Trait("Feature", "F4")]
public sealed class ToStoreTests
{
    private static SetProgress Progress(OutfitSet set, OwnershipSnapshot o, ProgressOptions? options = null)
        => SetProgressCalculator.Compute(set, new OwnershipResolver([set]), o, options ?? ProgressOptions.Default);

    [Fact]
    [Trait("Spec", "R-36")]
    public void Inventory_saddlebag_and_retainer_pieces_are_to_store()
    {
        var set = Set(10, P(1, EquipSlot.Head), P(2, EquipSlot.Body), P(3, EquipSlot.Hands), P(4, EquipSlot.Feet));
        var o = new OwnershipSnapshot(inventory: [1], saddlebag: [2], retainers: [3]);
        Assert.Equal(3, Progress(set, o).ToStore);
    }

    [Property]
    [Trait("Spec", "R-36")]
    public bool To_store_plus_obtained_never_exceeds_the_total(byte[] d, byte[] a, byte[] i, byte[] s, byte[] r, ushort[] masks, bool excludeArmoire, bool excludeGender, byte gender)
        => SampleCatalog.All(set =>
        {
            var p = SetProgressCalculator.Compute(set, new OwnershipResolver(SampleCatalog), Snapshot(d, a, i, s, r, masks), SetProgressTests.Options(excludeArmoire, excludeGender, gender));
            return p.ToStore >= 0 && p.ToStore + p.Acquired <= p.Total && p.ToStore <= p.Owned;
        });
}

[Trait("Feature", "F4")]
[Trait("Category", "Adversarial")]
public sealed class ToStoreAdversarialTests
{
    private static SetProgress Progress(OutfitSet set, OwnershipSnapshot o, ProgressOptions? options = null)
        => SetProgressCalculator.Compute(set, new OwnershipResolver([set]), o, options ?? ProgressOptions.Default);

    [Fact]
    [Trait("Spec", "R-36")]
    public void Stored_pieces_are_not_to_store()
    {
        var set = Set(10, P(1, EquipSlot.Head), P(2, EquipSlot.Body));
        Assert.Equal(0, Progress(set, new OwnershipSnapshot(dresser: [1], armoire: [2])).ToStore);
    }

    [Fact]
    [Trait("Spec", "R-36")]
    public void Excluded_armoire_pieces_are_not_to_store()
    {
        var set = Set(10, P(1, EquipSlot.Head));
        var options = new ProgressOptions(ArmoirePolicy.Exclude);
        Assert.Equal(0, Progress(set, new OwnershipSnapshot(armoire: [1]), options).ToStore);
    }

    [Fact]
    [Trait("Spec", "R-36")]
    public void Opposite_gender_pieces_are_not_to_store_when_excluded()
    {
        var set = Set(10, P(1, EquipSlot.Body, GenderRestriction.FemaleOnly), P(2, EquipSlot.Head));
        var options = new ProgressOptions(ArmoirePolicy.CountAsAcquired, OppositeGenderPolicy.Exclude, Gender.Male);
        Assert.Equal(1, Progress(set, new OwnershipSnapshot(inventory: [1, 2]), options).ToStore);
    }

    [Fact]
    [Trait("Spec", "R-36")]
    public void Pieces_in_another_outfit_are_not_to_store()
    {
        var a = Set(10, P(1, EquipSlot.Head));
        var b = Set(20, P(1, EquipSlot.Head));
        var o = new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask> { [20] = SlotMask.Of(EquipSlot.Head) });
        var p = SetProgressCalculator.Compute(a, new OwnershipResolver([a, b]), o, ProgressOptions.Default);
        Assert.Equal(PieceState.InOtherSet, p.Pieces[0].State);
        Assert.Equal(0, p.ToStore);
    }

    [Fact]
    [Trait("Spec", "R-36")]
    public void A_piece_both_stored_and_in_the_inventory_is_not_to_store()
    {
        var set = Set(10, P(1, EquipSlot.Head));
        Assert.Equal(0, Progress(set, new OwnershipSnapshot(dresser: [1], inventory: [1])).ToStore);
    }

    [Fact]
    [Trait("Spec", "R-36")]
    public void Missing_pieces_and_empty_sets_have_nothing_to_store()
    {
        Assert.Equal(0, Progress(Set(10, P(1, EquipSlot.Head)), OwnershipSnapshot.Empty).ToStore);
        Assert.Equal(0, Progress(Set(10), new OwnershipSnapshot(inventory: [1])).ToStore);
    }

    [Fact]
    [Trait("Spec", "R-36")]
    public void High_quality_copies_count_as_the_normal_piece()
    {
        var set = Set(10, P(1, EquipSlot.Head));
        Assert.Equal(1, Progress(set, new OwnershipSnapshot(retainers: [1_000_001])).ToStore);
    }
}

using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F144")]
public sealed class F144Tests
{
    private static readonly HashSet<uint> Takes = [11, 21, 22, 90];

    private static List<(AdviceKind Kind, uint Item)> Of(OwnershipSnapshot holdings, IReadOnlySet<AdviceSource>? included = null)
        => [.. AdviceData.Build(holdings, armoire: Takes, included: included).Select(a => (a.Kind, a.ItemId))];

    [Fact]
    [Trait("Spec", "R-1390")]
    public void What_the_armoire_takes_is_to_move()
    {
        var advice = Assert.Single(AdviceData.Build(new OwnershipSnapshot(dresser: [11u, 12u]), armoire: Takes));
        Assert.Equal((AdviceKind.MoveToArmoire, 11u, 100u), (advice.Kind, advice.ItemId, advice.Set?.SetId));
        Assert.Equal([AdviceSource.Dresser], advice.Locations);
        Assert.Empty(advice.Disposals);
    }

    [Fact]
    [Trait("Spec", "R-1390")]
    [Trait("Category", "Adversarial")]
    public void An_item_of_no_outfit_can_move_too() => Assert.Equal([(AdviceKind.MoveToArmoire, 90u)], Of(new OwnershipSnapshot(dresser: [90u])));

    [Fact]
    [Trait("Spec", "R-1391")]
    [Trait("Category", "Adversarial")]
    public void What_is_in_both_is_a_duplicate() => Assert.Equal([(AdviceKind.Dispose, 11u)], Of(new OwnershipSnapshot(dresser: [11u], armoire: [11u])));

    [Fact]
    [Trait("Spec", "R-1391")]
    [Trait("Category", "Adversarial")]
    public void A_piece_registered_in_an_outfit_is_left_there()
        => Assert.Empty(Of(new OwnershipSnapshot(dresser: [100u], dresserSets: new Dictionary<uint, SlotMask> { [100] = SlotMask.None.With((EquipSlot)2) })));

    [Theory]
    [Trait("Spec", "R-1392")]
    [Trait("Category", "Adversarial")]
    [InlineData(OwnershipSource.Dresser)]
    [InlineData(OwnershipSource.Armoire)]
    public void Without_a_reading_nothing_is_said(OwnershipSource unread) => Assert.Empty(Of(new OwnershipSnapshot(dresser: [11u], unknownSources: [unread])));

    [Fact]
    [Trait("Spec", "R-1392")]
    [Trait("Category", "Adversarial")]
    public void It_can_be_turned_off()
    {
        Assert.Contains(AdviceSource.Dresser, Advisor.DefaultSources);
        Assert.Empty(Of(new OwnershipSnapshot(dresser: [11u]), new HashSet<AdviceSource> { AdviceSource.Bags }));
        Assert.Equal(OwnershipSource.Dresser, Advisor.OwnershipOf(AdviceSource.Dresser));
    }

    [Fact]
    [Trait("Spec", "R-1391")]
    [Trait("Category", "Adversarial")]
    public void A_copy_in_the_bags_does_not_go_there_as_well()
        => Assert.Equal([(AdviceKind.MoveToArmoire, 11u), (AdviceKind.Dispose, 11u)], Of(new OwnershipSnapshot(inventory: [11u], dresser: [11u])));

    [Property]
    [Trait("Spec", "R-1391")]
    [Trait("Category", "Adversarial")]
    public bool Never_moved_when_already_there(byte[] dresser, byte[] armoire)
    {
        var (from, to) = ((dresser ?? []).Select(i => (uint)(i % 30)).ToList(), (armoire ?? []).Select(i => (uint)(i % 30)).ToList());
        var moved = Of(new OwnershipSnapshot(dresser: from, armoire: to)).Where(a => a.Kind == AdviceKind.MoveToArmoire).Select(a => a.Item).ToList();
        return moved.Count == moved.Distinct().Count() && moved.ToHashSet().SetEquals(from.Where(i => Takes.Contains(i) && !to.Contains(i)));
    }
}

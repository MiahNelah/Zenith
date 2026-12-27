using FsCheck.Xunit;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F181")]
public sealed class F181Tests
{
    private static List<uint> Run(OutfitTryOn fitting, bool keeps, int updates, long now = 0)
        => [.. Enumerable.Range(0, updates).Select(_ => fitting.Next(keeps, now)).Where(p => p != 0)];

    private static OutfitTryOn Of(params uint[] pieces)
    {
        var fitting = new OutfitTryOn();
        fitting.Start(pieces, 0);
        return fitting;
    }

    [Fact]
    [Trait("Spec", "R-1710")]
    public void All_the_pieces_follow_each_other() => Assert.Equal([1u, 2u, 3u], Run(Of(1, 2, 3), true, 5));

    [Fact]
    [Trait("Spec", "R-1711")]
    public void Without_the_option_only_the_first_is_tried_on_then_the_others_follow_it()
    {
        var fitting = Of(1, 2, 3);
        Assert.Equal([1u], Run(fitting, false, 10));
        Assert.True(fitting.Waits);
        Assert.Equal([2u, 3u], Run(fitting, true, 10));
        Assert.False(fitting.Waits);
    }

    [Fact]
    [Trait("Spec", "R-1711")]
    [Trait("Category", "Adversarial")]
    public void They_do_not_wait_for_ever()
    {
        var fitting = Of(1, 2);
        Assert.Equal([1u], Run(fitting, false, 3));
        Assert.Empty(Run(fitting, true, 3, OutfitTryOn.Patience));
        Assert.False(fitting.Waits);
    }

    [Fact]
    [Trait("Spec", "R-1710")]
    [Trait("Category", "Adversarial")]
    public void Another_outfit_takes_the_place_of_the_one_that_waits()
    {
        var fitting = Of(1, 2, 3);
        Run(fitting, false, 1);
        fitting.Start([7, 8], 5);
        Assert.Equal([7u, 8u], Run(fitting, true, 9, 5));
    }

    [Fact]
    [Trait("Spec", "R-1710")]
    [Trait("Category", "Adversarial")]
    public void Empty_and_repeated_pieces_are_left_out() => Assert.Equal([4u, 5u], Run(Of(0, 4, 4, 0, 5), true, 9));

    [Fact]
    [Trait("Spec", "R-1710")]
    [Trait("Category", "Adversarial")]
    public void Nothing_asked_is_nothing_done() => Assert.Empty(Run(new OutfitTryOn(), true, 3));

    [Property]
    [Trait("Spec", "R-1710")]
    [Trait("Category", "Adversarial")]
    public bool Whatever_the_option_does_no_piece_is_lost_or_repeated(ushort[] pieces, bool[] option)
    {
        var fitting = Of([.. pieces.Select(p => (uint)p)]);
        var seen = option.Select(o => fitting.Next(o, 1)).Concat(Enumerable.Range(0, pieces.Length + 1).Select(_ => fitting.Next(true, 1))).Where(p => p != 0);
        return seen.SequenceEqual(pieces.Select(p => (uint)p).Where(p => p != 0).Distinct());
    }

    [Fact]
    [Trait("Spec", "R-1710")]
    public void An_outfit_offers_it()
        => Assert.Equal([ItemAction.TryOnAll, ItemAction.CopyName], ItemMenus.Entries(5, new ItemFacts(false, false) { Pieces = [1, 2] }, false));

    [Fact]
    [Trait("Spec", "R-1710")]
    [Trait("Category", "Adversarial")]
    public void A_line_without_item_does_not()
        => Assert.DoesNotContain(ItemAction.TryOnAll, ItemMenus.Entries(0, new ItemFacts(false, false) { Pieces = [1, 2] }, false));
}

using FsCheck.Xunit;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F181")]
public sealed class F181Tests
{
    /// <summary>What each update gives: the piece, and whether the window has to keep the others.</summary>
    private static List<(uint Piece, bool Keeps)> Run(OutfitTryOn fitting, int updates, Func<uint, bool>? taken = null)
    {
        var done = new List<(uint, bool)>();
        for (var i = 0; i < updates; i++)
        {
            var keeps = fitting.Keeps;
            if (fitting.Next() is var piece and not 0)
            {
                done.Add((piece, keeps));
                fitting.Tried(taken?.Invoke(piece) ?? true);
            }
        }

        return done;
    }

    private static OutfitTryOn Of(params uint[] pieces)
    {
        var fitting = new OutfitTryOn();
        fitting.Start(pieces);
        return fitting;
    }

    [Fact]
    [Trait("Spec", "R-1711")]
    public void The_first_piece_clears_the_window_and_the_others_are_kept_with_it()
    {
        var fitting = Of(1, 2, 3);
        Assert.Equal([(1u, false), (2u, true), (3u, true)], Run(fitting, 5));
        Assert.False(fitting.Waits);
    }

    [Fact]
    [Trait("Spec", "R-1711")]
    [Trait("Category", "Adversarial")]
    public void A_refused_first_piece_leaves_its_place_to_the_next_one()
    {
        Assert.Equal([(1u, false), (2u, false), (3u, true)], Run(Of(1, 2, 3), 5, p => p != 1));
        Assert.Equal([(1u, false), (2u, true), (3u, true)], Run(Of(1, 2, 3), 5, p => p != 2));
    }

    [Fact]
    [Trait("Spec", "R-1710")]
    [Trait("Category", "Adversarial")]
    public void Another_outfit_takes_the_place_of_the_one_that_waits()
    {
        var fitting = Of(1, 2, 3);
        Run(fitting, 2);
        fitting.Start([7, 8]);
        Assert.Equal([(7u, false), (8u, true)], Run(fitting, 9));
    }

    [Fact]
    [Trait("Spec", "R-1710")]
    [Trait("Category", "Adversarial")]
    public void Nothing_asked_is_nothing_done() => Assert.Empty(Run(new OutfitTryOn(), 3));

    [Property]
    [Trait("Spec", "R-1710")]
    [Trait("Category", "Adversarial")]
    public bool No_piece_is_lost_or_repeated(ushort[] pieces, bool taken)
        => Run(Of([.. pieces.Select(p => (uint)p)]), pieces.Length + 1, _ => taken).Select(p => p.Piece).SequenceEqual(pieces.Select(p => (uint)p).Where(p => p != 0).Distinct());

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

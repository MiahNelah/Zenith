using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F187")]
public sealed class F187Tests
{
    private const uint Token = 21074;
    private static readonly WishedItem Wish = new(5, new UnlockTarget(CollectibleKind.Minion, 7, "Pixie", false), null);

    private static ShopOffer Offer(params (uint, uint)[] costs) => new("8x Jeton", costs, "Marchand", "Zone");

    private static IReadOnlyList<Advice> Of(ShopOffer offer, int? held, Func<ShopOffer, bool>? open = null, params uint[] kept)
        => Purchases.Of([Wish], _ => [offer], i => i == Token ? held : 0, open ?? (_ => true), kept.ToHashSet());

    [Theory]
    [Trait("Spec", "R-1770")]
    [InlineData(7, 0)]
    [InlineData(8, 1)]
    [InlineData(null, 0)]
    public void A_wish_is_told_once_it_can_be_paid(int? held, int expected) => Assert.Equal(expected, Of(Offer((Token, 8)), held).Count);

    [Fact]
    [Trait("Spec", "R-1770")]
    [Trait("Category", "Adversarial")]
    public void Every_part_of_a_price_counts()
    {
        Assert.Empty(Of(Offer((Token, 8), (99, 1)), 100));
        Assert.Empty(Of(Offer((Token, 8), (Token, 8)), 15));
        Assert.Empty(Of(Offer((0, 8)), 100));
        Assert.Empty(Of(Offer(), 100));
        Assert.Empty(Of(Offer((Token, uint.MaxValue), (Token, uint.MaxValue)), int.MaxValue));
    }

    [Fact]
    [Trait("Spec", "R-1771")]
    public void Not_what_is_held_closed_or_sold_by_nobody()
    {
        Assert.Empty(Of(Offer((Token, 8)), 8, kept: 5));
        Assert.Empty(Of(Offer((Token, 8)), 8, _ => false));
        Assert.Empty(Of(Offer((Token, 8)) with { Seller = null }, 8));
        Assert.Single(Of(Offer((Token, 8)) with { Seller = null, Tribal = true }, 8));
    }

    [Fact]
    [Trait("Spec", "R-1770")]
    public void The_line_says_where_and_how_much()
    {
        var advice = Assert.Single(Of(Offer((Token, 8)), 8));
        Assert.Equal(["Marchand, Zone", "Mascottes", "8x Jeton; Pixie"], AdviceRows.Cells(advice, _ => "Mascottes", Language.French));
        Assert.True(advice.Advances);
        Assert.Equal(AdviceKind.Buy, advice.Kind);
    }

    [Fact]
    [Trait("Spec", "R-1770")]
    public void Two_wishes_of_one_item_make_one_line()
        => Assert.Equal(2, Assert.Single(Purchases.Of([Wish, Wish with { Unlock = Wish.Unlock! with { Id = 8 } }], _ => [Offer((Token, 8))], i => i == Token ? 8 : 0, _ => true, new HashSet<uint>())).Unlocks.Count);
}

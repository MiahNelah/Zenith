using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F210")]
public sealed class F210Tests
{
    [Theory]
    [Trait("Spec", "R-2000")]
    [InlineData(RowStatus.Owned, false, true)]
    [InlineData(RowStatus.Owned, true, true)] // one more in the bags
    [InlineData(RowStatus.Missing, false, false)]
    [InlineData(RowStatus.Available, false, false)]
    [InlineData(RowStatus.Missing, true, null)] // bought, not used yet
    [InlineData(RowStatus.Unknown, false, null)]
    [InlineData(null, false, null)]
    public void An_item_is_had_or_missing(RowStatus? status, bool held, bool? expected) => Assert.Equal(expected, ShopStates.Of(null, false, false, status, held));

    [Theory]
    [Trait("Spec", "R-2001")]
    [InlineData(5, 5, false, true)]
    [InlineData(4, 5, false, false)]
    [InlineData(0, 5, true, false)]
    public void A_pack_is_complete_with_all_its_cards(int owned, int total, bool held, bool expected) => Assert.Equal(expected, ShopStates.Of((owned, total), false, false, null, held));

    [Fact]
    [Trait("Spec", "R-1960")]
    [Trait("Category", "Adversarial")]
    public void A_piece_of_equipment_is_only_ever_missing()
    {
        Assert.False(ShopStates.Of(null, true, true, RowStatus.Owned, false));
        Assert.Null(ShopStates.Of(null, true, true, null, true));
        Assert.Null(ShopStates.Of(null, true, false, RowStatus.Owned, true));
        Assert.Null(ShopStates.Of(null, true, false, RowStatus.Missing, false));
    }
}

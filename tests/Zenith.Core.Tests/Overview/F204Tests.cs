using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F204")]
public sealed class F204Tests
{
    private const float Gap = 6f;

    [Theory]
    [Trait("Spec", "R-1940")]
    [InlineData(528f, 4)]
    [InlineData(562f, 4)] // without a bar above
    [InlineData(498f, 3)] // two lines of tabs
    [InlineData(80f, 1)]
    public void Whole_cards_fill_the_window(float room, int shown)
    {
        var height = CardSizes.Fit(room, Gap);
        Assert.True(height >= CardSizes.Least);
        Assert.Equal(shown, InfoHeights.Window(EventCards.Plan([.. Enumerable.Repeat(height, 10)], Gap), 0f, room).Count);
        Assert.True(shown == 1 || room - ((shown * (height + Gap)) - Gap) is >= 0f and <= Gap + 4f);
    }

    [Theory]
    [Trait("Spec", "R-1940")]
    [Trait("Category", "Adversarial")]
    [InlineData(528f, CardSizes.Least, 4)] // peoples, deliveries
    [InlineData(562f, CardSizes.Least, 4)] // side contents
    [InlineData(498f, CardSizes.Least, 3)]
    [InlineData(494f, 112f, 4)] // the fights of a tier
    public void The_lists_of_the_toolkit_show_as_many(float room, float least, int shown)
        => Assert.Equal(shown, (int)(room / (CardSizes.Fit(room, Gap, least) + Gap))); // as ListNode counts its nodes

    [Fact]
    [Trait("Spec", "R-1941")]
    public void Everything_has_its_place_in_the_lowest_card()
    {
        Assert.True(CardSizes.SubtitleTop + CardSizes.SubtitleHeight <= CardSizes.BarsTop);
        Assert.True(CardSizes.BarHeight < CardSizes.BarStep);
        Assert.True(CardSizes.BarsTop + (2f * CardSizes.BarStep) + CardSizes.BarHeight <= CardSizes.Least - CardSizes.Foot + 1f); // three bars, then the last line
        Assert.True(CardSizes.Foot >= CardSizes.FootHeight + 1f);
        Assert.True((EventCards.LinesOf(EventCards.MostLoot) * 37f) + 2f <= CardSizes.Least);
    }

    [Theory]
    [Trait("Spec", "R-1942")]
    [InlineData(10, 0, 10, 0)]
    [InlineData(36, 0, 36, 0)]
    [InlineData(36, 4, 35, 5)]
    [InlineData(50, 14, 35, 15)]
    [InlineData(3, 2, 3, 2)] // rewards that are no item
    [InlineData(0, 2, 0, 2)]
    [InlineData(0, 0, 0, 0)]
    public void What_is_left_takes_the_last_place(int loot, int more, int icons, int left)
        => Assert.Equal((icons, left), CardSizes.Icons(loot, more, EventCards.MostLoot));

    [Property]
    [Trait("Spec", "R-1942")]
    [Trait("Category", "Adversarial")]
    public bool Nothing_is_forgotten(byte loot, byte others)
    {
        var more = Math.Max(0, loot - EventCards.MostLoot) + others;
        var (icons, left) = CardSizes.Icons(loot, more, EventCards.MostLoot);
        return icons + left == loot + others && icons + (left > 0 ? 1 : 0) <= EventCards.MostLoot;
    }

    [Theory]
    [Trait("Spec", "R-2252")]
    [InlineData(480f, 3)]
    [InlineData(541f, 3)]
    [InlineData(300f, 2)] // too low for three
    public void Three_fights_fill_the_window(float room, int shown)
        => Assert.Equal(shown, (int)(room / (CardSizes.Share(room, Gap, 3, 112f) + Gap)));
}

using FsCheck.Xunit;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F180")]
public sealed class F180Tests
{
    [Fact]
    [Trait("Spec", "R-1701")]
    public void What_the_window_says_comes_first() => Assert.Equal(5u, MenuItems.Of(5, 7));

    [Fact]
    [Trait("Spec", "R-1701")]
    public void Else_it_is_the_item_under_the_mouse() => Assert.Equal(7u, MenuItems.Of(null, 7));

    [Fact]
    [Trait("Spec", "R-1701")]
    [Trait("Category", "Adversarial")]
    public void The_menu_of_a_player_is_not_about_the_item_under_the_mouse() => Assert.Equal(0u, MenuItems.Of(0, 7));

    [Theory]
    [Trait("Spec", "R-1701")]
    [Trait("Category", "Adversarial")]
    [InlineData(1_004_551ul, 4551u)]
    [InlineData(504_551ul, 4551u)]
    public void The_quality_does_not_matter(ulong raw, uint expected)
    {
        Assert.Equal(expected, MenuItems.Of(null, raw));
        Assert.Equal(expected, MenuItems.Of((uint)raw, 0));
    }

    [Theory]
    [Trait("Spec", "R-1701")]
    [Trait("Category", "Adversarial")]
    [InlineData(2_000_000ul)]
    [InlineData(2_001_234ul)]
    [InlineData(4_294_967_297ul)] // would be 1 once cut to 32 bits
    [InlineData(ulong.MaxValue)]
    public void A_quest_item_has_no_sheet(ulong raw) => Assert.Equal(0u, MenuItems.Of(null, raw));

    [Fact]
    [Trait("Spec", "R-1701")]
    [Trait("Category", "Adversarial")]
    public void Nothing_is_nothing() => Assert.Equal(0u, MenuItems.Of(null, 0));

    [Property]
    [Trait("Spec", "R-1701")]
    [Trait("Category", "Adversarial")]
    public bool An_ordinary_item_is_itself(ushort id) => MenuItems.Of(id, 0) == id && MenuItems.Of(null, id) == id;
}

using System.Globalization;
using System.Numerics;
using FsCheck.Xunit;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F179")]
public sealed class F179Tests
{
    [Theory]
    [Trait("Spec", "R-1690")]
    [InlineData("4551", 4551u)]
    [InlineData(" 46767 ", 46767u)]
    [InlineData("4294967295", uint.MaxValue)]
    public void A_number_is_that_of_a_sheet(string argument, uint expected) => Assert.Equal(expected, Commands.Sheet(argument));

    [Theory]
    [Trait("Spec", "R-1690")]
    [Trait("Category", "Adversarial")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData("12.5")]
    [InlineData("1 000")]
    [InlineData("0x10")]
    [InlineData("4294967296")]
    [InlineData("config")]
    [InlineData("12 config")]
    public void Anything_else_is_not(string? argument) => Assert.Null(Commands.Sheet(argument));

    [Property]
    [Trait("Spec", "R-1690")]
    [Trait("Category", "Adversarial")]
    public bool A_number_never_opens_the_settings(uint id)
        => Commands.Resolve(id.ToString(CultureInfo.InvariantCulture)) == CommandTarget.Window && Commands.Sheet(id.ToString(CultureInfo.InvariantCulture)) == (id == 0 ? null : id);

    [Fact]
    [Trait("Spec", "R-1692")]
    public void Alone_it_is_in_the_middle() => Assert.Equal(new Vector2(700f, 240f), WindowDock.Centre(new Vector2(520f, 600f), new Vector2(1920f, 1080f)));

    [Fact]
    [Trait("Spec", "R-1692")]
    [Trait("Category", "Adversarial")]
    public void A_window_larger_than_the_screen_keeps_its_title_in_view() => Assert.Equal(Vector2.Zero, WindowDock.Centre(new Vector2(2000f, 1200f), new Vector2(1280f, 720f)));
}

using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

/// <summary>Spec F229: a shortcut to open the window.</summary>
public sealed class F229Tests
{
    private const int K = 75;
    private const int Ctrl = 17;

    [Fact]
    [Trait("Spec", "R-2180")]
    public void The_keys_pressed_are_chosen_with_ctrl_shift_and_alt()
    {
        Assert.Equal((KeyAnswer.Chosen, new KeyCombo(K, Ctrl: true, Alt: true)), Shortcuts.Read([Ctrl, 162, 18, K], true, false, true));
        Assert.Equal((KeyAnswer.Chosen, new KeyCombo(112)), Shortcuts.Read([112], false, false, false));
    }

    [Theory]
    [Trait("Spec", "R-2180")]
    [InlineData(1)] // the click in the field
    [InlineData(Ctrl)]
    [InlineData(160)] // left shift
    [InlineData(91)] // Windows
    [InlineData(13)]
    public void Alone_these_keys_choose_nothing(int key) => Assert.Equal((KeyAnswer.None, null), Shortcuts.Read([key], true, true, true));

    [Theory]
    [Trait("Spec", "R-2180")]
    [InlineData(46, KeyAnswer.Removed)]
    [InlineData(8, KeyAnswer.Removed)]
    [InlineData(27, KeyAnswer.Cancelled)]
    public void Delete_removes_and_escape_cancels(int key, KeyAnswer answer) => Assert.Equal((answer, null), Shortcuts.Read([key], false, false, false));

    [Fact]
    [Trait("Spec", "R-2180")]
    public void The_name_says_the_keys()
    {
        Assert.Equal("Ctrl + Alt + Shift + K", Shortcuts.Name(new KeyCombo(K, true, true, true), _ => "K"));
        Assert.Equal(string.Empty, Shortcuts.Name(null, _ => "K"));
    }

    [Fact]
    [Trait("Spec", "R-2181")]
    public void It_opens_once_for_each_press()
    {
        var (watch, combo) = (new ShortcutWatch(), new KeyCombo(K));
        Assert.Equal([false, true, false, false, true], new[] { false, true, true, false, true }.Select(down => watch.Pressed(combo, down, false)));
    }

    [Fact]
    [Trait("Spec", "R-2181")]
    public void Keys_still_down_after_they_were_chosen_open_nothing()
    {
        var watch = new ShortcutWatch();
        watch.Pressed(null, false, false);
        Assert.False(watch.Pressed(new KeyCombo(K), true, false));
        Assert.False(watch.Pressed(new KeyCombo(K), false, false));
        Assert.True(watch.Pressed(new KeyCombo(K), true, false));
    }

    [Fact]
    [Trait("Spec", "R-2181")]
    public void Nothing_opens_while_writing_nor_just_after_with_the_same_press()
    {
        var (watch, combo) = (new ShortcutWatch(), new KeyCombo(K));
        watch.Pressed(combo, false, false);
        Assert.False(watch.Pressed(combo, true, true));
        Assert.False(watch.Pressed(combo, true, false));
    }

    [Theory]
    [Trait("Feature", "F255")]
    [Trait("Spec", "R-2440")]
    [InlineData(true, 42UL, 42u)]
    [InlineData(true, 1_000_042UL, 42u)] // high quality
    [InlineData(false, 42UL, 0u)] // the mouse has left it
    [InlineData(true, 0UL, 0u)]
    [InlineData(true, 43UL, 0u)] // no sheet
    [InlineData(true, 2_000_042UL, 0u)] // a quest item
    [InlineData(true, ulong.MaxValue, 0u)]
    public void Over_an_item_it_opens_its_sheet(bool shown, ulong hovered, uint sheet)
        => Assert.Equal(sheet, Shortcuts.SheetOf(shown, hovered, id => id == 42));

    [Theory]
    [Trait("Feature", "F255")]
    [Trait("Spec", "R-2443")]
    [InlineData(7u, 7u)]
    [InlineData(9u, 7u)] // one of its variants
    [InlineData(8u, null)]
    [InlineData(0u, null)]
    public void What_the_game_shows_leads_to_its_line(uint shown, uint? line)
    {
        Collectible[] lines = [new(CollectibleKind.Minion, 7, "Mascotte", 0, 0, 0, [7, 9]), new(CollectibleKind.Minion, 0, "Vide", 0, 1, 0, [])];
        Assert.Equal(line, Shortcuts.LineOf(lines, shown));
    }
}

using System.Text;
using FsCheck.Xunit;
using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F217")]
public sealed class F217Tests
{
    private static readonly byte[] Text = [.. "Une"u8, 2, 0x10, 1, 3, .. "pochette"u8];

    [Fact]
    [Trait("Spec", "R-2070")]
    public void The_count_comes_before_the_text()
    {
        var made = TextCounts.Of(Text, 13, 15);
        Assert.True(TextCounts.Begins(made));
        Assert.True(made.AsSpan().EndsWith(Text));
        Assert.Contains("13 / 15", Encoding.UTF8.GetString(made), StringComparison.Ordinal);
        Assert.DoesNotContain((byte)0, made);
    }

    [Property]
    [Trait("Spec", "R-2070")]
    [Trait("Category", "Adversarial")]
    public bool A_count_is_replaced_and_never_doubled_even_when_text_was_added_around_it(byte owned, byte more, byte other)
    {
        var total = owned + more + 1;
        var once = TextCounts.Of(Text, owned, total);
        byte[] moved = [.. "Avant"u8, 2, 0x10, 1, 3, .. once, 2, 0x10, 1, 3, .. "Après"u8, .. once];
        byte[] bare = [.. "Avant"u8, 2, 0x10, 1, 3, .. Text, 2, 0x10, 1, 3, .. "Après"u8, .. Text];
        return TextCounts.Bare(once).SequenceEqual(Text) && TextCounts.Of(once, other, total).SequenceEqual(TextCounts.Of(Text, other, total)) && TextCounts.Bare(moved).SequenceEqual(bare);
    }

    [Fact]
    [Trait("Spec", "R-2072")]
    [Trait("Category", "Adversarial")]
    public void Any_other_line_is_left_alone()
    {
        var made = TextCounts.Of([], 3, 12);
        Assert.False(TextCounts.Begins(Text));
        Assert.False(TextCounts.Begins([]));
        Assert.False(TextCounts.Begins([.. "a"u8, .. made]));
        for (var cut = 1; cut < made.Length; cut++)
        {
            Assert.False(TextCounts.Begins(made.AsSpan(0, cut)));
            Assert.Equal(made[..cut], TextCounts.Bare(made.AsSpan(0, cut)));
        }
    }

    [Fact]
    [Trait("Spec", "R-2072")]
    public void The_room_of_the_bar_and_the_count_replace_each_other()
    {
        var room = TextCounts.Room(Text);
        var count = TextCounts.Of(room, 3, 12);
        Assert.True(TextCounts.HasRoom(room));
        Assert.True(TextCounts.Begins(room));
        Assert.False(TextCounts.HasRoom(count));
        Assert.Equal(TextCounts.Of(Text, 3, 12), count);
        Assert.Equal(room, TextCounts.Room(count));
        Assert.Equal(Text, TextCounts.Bare([.. room[..^Text.Length], .. room]));
    }

    [Theory]
    [Trait("Spec", "R-2071")]
    [InlineData("Une\npochette", "Une pochette", true)]
    [InlineData("Une pochette contenant une carte de jeu.\nRareté\u00A0: élevée (autre)", "Une pochette contenant une carte de jeu.Rareté : élevée", true)]
    [InlineData("Une pochette", "Une pochette contenant une carte de jeu", false)]
    [InlineData("Une pochette", "Une autre", false)]
    [InlineData("", "", false)]
    [InlineData(null, null, false)]
    public void Only_the_description_of_the_item_is_changed(string? text, string? description, bool shown) => Assert.Equal(shown, TextCounts.Shows(text, description));
}

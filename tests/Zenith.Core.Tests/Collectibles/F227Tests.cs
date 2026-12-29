using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F227: a picture fills a card.</summary>
public sealed class F227Tests
{
    [Theory]
    [Trait("Spec", "R-2160")]
    [InlineData(564f, 180f, 1036f, 120f)] // a duty, on a condensed card
    [InlineData(376f, 120f, 1036f, 266f)] // the small file, on a tall card
    [InlineData(1920f, 612f, 1036f, 120f)] // a loading screen
    [InlineData(564f, 180f, 300f, 200f)] // higher than the picture
    public void The_part_shown_has_the_shape_of_the_card_and_stays_in_the_middle(float width, float height, float roomWidth, float roomHeight)
    {
        var part = SideContents.Crop((width, height), (roomWidth, roomHeight));
        Assert.True(part.Width == width || part.Height == height);
        Assert.InRange(part.Width / part.Height / (roomWidth / roomHeight), 0.97f, 1.03f);
        Assert.InRange((2f * part.X) + part.Width, width - 2f, width);
        Assert.InRange((2f * part.Y) + part.Height, height - 2f, height);
    }

    [Fact]
    [Trait("Spec", "R-2160")]
    public void Without_a_size_there_is_nothing_to_show() => Assert.Equal(default, SideContents.Crop((0f, 0f), (1036f, 120f)));
}

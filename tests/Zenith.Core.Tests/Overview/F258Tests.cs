using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

/// <summary>Spec F258: the shortcut over a piece with a glamour asks which one to show.</summary>
[Trait("Feature", "F258")]
public sealed class F258Tests
{
    private static readonly Glamours Known = new([(10, 4, "Robe d'été"), (11, 4, "Tunique"), (12, 5, "Tunique"), (13, 4, "Tunique +1"), (14, 4, ""), (15, 4, "夏の衣")]);

    [Theory]
    [Trait("Spec", "R-2470")]
    [InlineData("Robe d'été", 99u, 4u, 10u)]
    [InlineData("\uE03B Robe d'été \uE03C", 99u, 4u, 10u)] // the signs of the game
    [InlineData("夏の衣", 99u, 4u, 15u)]
    [InlineData("Tunique", 99u, 5u, 12u)] // two items have this name
    [InlineData("Tunique", 99u, 4u, 11u)]
    [InlineData("Tunique", 99u, 3u, 11u)] // a glamour of another slot
    [InlineData("Tunique +1", 99u, 4u, 13u)]
    public void The_name_of_the_glamour_leads_to_its_item(string shown, uint item, uint slot, uint glamour) => Assert.Equal(glamour, Known.Of(shown, item, slot));

    [Theory]
    [Trait("Spec", "R-2470")]
    [Trait("Category", "Adversarial")]
    [InlineData(null, 99u)]
    [InlineData("", 99u)]
    [InlineData("\uE03B", 99u)]
    [InlineData("Robe", 99u)] // only a part of a name
    [InlineData("Robe d'été", 10u)] // itself
    [InlineData("Robe d'été", 0u)]
    public void Without_a_known_glamour_nothing_is_asked(string? shown, uint item) => Assert.Equal(0u, Known.Of(shown, item, 4));

    [Theory]
    [Trait("Spec", "R-2471")]
    [InlineData(500, 400, 460, 380)]
    [InlineData(5, 5, 0, 0)]
    [InlineData(1910, 1070, 1520, 930)]
    public void The_question_is_under_the_mouse_and_on_the_screen(float x, float y, float left, float top)
        => Assert.Equal(new Vector2(left, top), WindowDock.Under(new Vector2(x, y), new Vector2(400, 150), new Vector2(1920, 1080)));
}

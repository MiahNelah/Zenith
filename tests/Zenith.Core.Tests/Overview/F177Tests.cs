using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F177")]
public sealed class F177Tests
{
    [Theory]
    [Trait("Spec", "R-1671")]
    [InlineData(InfoKind.Fish, 3)]
    [InlineData(InfoKind.Item, 4)]
    [InlineData(InfoKind.Recipe, 4)]
    [InlineData(InfoKind.Workshop, 4)]
    [InlineData(InfoKind.Fate, 6)]
    [InlineData(InfoKind.Duty, 6)]
    [InlineData(InfoKind.Sources, 6)]
    public void Lines_in_sight(InfoKind page, int lines) => Assert.Equal(lines, InfoHeights.TextLines(page));

    [Fact]
    [Trait("Spec", "R-1671")]
    [Trait("Category", "Adversarial")]
    public void Every_page_shows_some_lines_and_a_fish_the_fewest()
        => Assert.All(Enum.GetValues<InfoKind>().Where(k => k != InfoKind.Route /* R-1901: only a text */), k => Assert.InRange(InfoHeights.TextLines(k), InfoHeights.TextLines(InfoKind.Fish), 6));
}

using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F88")]
public sealed class F88Tests
{
    private const OptionPage S = OptionPage.Sources;
    private const OptionPage F = OptionPage.Filters;
    private const OptionPage P = OptionPage.Properties;

    [Fact]
    [Trait("Spec", "R-890")]
    public void Three_categories_in_the_order_asked() => Assert.Equal([F, P, S], OptionPages.Of(false, 12, 5));

    [Theory]
    [Trait("Spec", "R-890")]
    [Trait("Category", "Adversarial")]
    [InlineData(1, 0, new[] { F, S })]
    [InlineData(0, 1, new[] { F, P })]
    [InlineData(0, 0, new[] { F })]
    [InlineData(-1, -1, new[] { F })]
    public void An_empty_category_is_not_offered(int sources, int properties, OptionPage[] expected)
        => Assert.Equal(expected, OptionPages.Of(false, sources, properties));

    [Fact]
    [Trait("Spec", "R-890")]
    [Trait("Category", "Adversarial")]
    public void A_plain_window_has_only_its_filters() => Assert.Equal([F], OptionPages.Of(true, 12, 5));

    [Theory]
    [Trait("Spec", "R-891")]
    [Trait("Category", "Adversarial")]
    [InlineData(null, F)]
    [InlineData(S, S)]
    [InlineData(P, F)] // gone since
    [InlineData((OptionPage)99, F)]
    public void The_last_category_is_kept_while_it_exists(OptionPage? asked, OptionPage expected)
        => Assert.Equal(expected, OptionPages.Shown([F, S], asked));

    [Fact]
    [Trait("Spec", "R-892")]
    [Trait("Category", "Adversarial")]
    public void A_category_not_offered_does_not_count_in_the_height()
        => Assert.Equal(200f, OptionPages.Height([S, F], p => p switch { S => 100f, F => 200f, _ => 900f }));

    [Property]
    [Trait("Spec", "R-892")]
    public bool The_window_holds_every_category(bool plain, int sources, int properties, byte a, byte b, byte c)
    {
        var heights = new Dictionary<OptionPage, float> { [S] = a, [F] = b, [P] = c };
        var pages = OptionPages.Of(plain, sources, properties);
        var height = OptionPages.Height(pages, p => heights[p]);
        return pages.Contains(F) && pages.All(p => heights[p] <= height) && pages.Any(p => heights[p] == height);
    }

    [Property]
    [Trait("Spec", "R-891")]
    public bool What_is_shown_is_offered(bool plain, int sources, int properties, OptionPage? asked)
    {
        var pages = OptionPages.Of(plain, sources, properties);
        return pages.Contains(OptionPages.Shown(pages, asked));
    }
}

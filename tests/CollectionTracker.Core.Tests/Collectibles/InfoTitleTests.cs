using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F75")]
[Trait("Spec", "R-770")]
public sealed class InfoTitleTests
{
    private static readonly IReadOnlyList<QuestInfoRow> Page = [new("Sastasha") { IsHeader = true }, new("", "x")];

    private static LootItem Item(string name, uint icon = 7) => new(5, name, icon, false, null);

    [Fact]
    public void An_item_gives_its_name_its_icon_and_itself() => Assert.Equal(new InfoTitle("Potion", 7, 5), InfoTitle.Of(Item("Potion"), Page, 9));

    [Fact]
    public void Anything_else_has_the_title_of_its_page() => Assert.Equal(new InfoTitle("Sastasha", 9, 0), InfoTitle.Of(null, Page, 9));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void No_page_has_no_title() => Assert.Null(InfoTitle.Of(null, [], 9));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_blank_title_is_none() => Assert.Null(InfoTitle.Of(null, [new("  ") { IsHeader = true }], 9));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_first_line_that_is_no_heading_is_no_title() => Assert.Null(InfoTitle.Of(null, [new("Rang", "15")], 9));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_nameless_item_takes_the_title_of_the_page_and_stays_an_item() => Assert.Equal(new InfoTitle("Sastasha", 7, 5), InfoTitle.Of(Item(" "), Page, 9));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void An_item_without_an_icon_takes_the_one_given() => Assert.Equal(new InfoTitle("Potion", 9, 5), InfoTitle.Of(Item("Potion", 0), Page, 9));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Spaces_around_the_name_are_removed() => Assert.Equal("Potion", InfoTitle.Of(Item(" Potion "), [], 0)?.Name);

    [Property]
    public bool A_title_is_never_blank(string? name, string? heading, uint icon)
        => InfoTitle.Of(Item(name ?? "", icon), [new(heading ?? "") { IsHeader = true }], 0) is { } title
            ? title.Name.Length > 0 && title.Name == title.Name.Trim()
            : string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(heading);

    [Theory]
    [InlineData(3, "3x Potion")]
    [InlineData(1200, "1 200x Potion")]
    [InlineData(1, "Potion")]
    [InlineData(0, "Potion")]
    public void A_recipe_says_how_many_it_makes_before_the_name(int amount, string text)
    {
        var title = new InfoTitle("Potion", 7, 5).Making(amount, Language.French);
        Assert.Equal(text, title.Text.Replace('\u00A0', ' ').Replace('\u202F', ' '));
        Assert.Equal("Potion", title.Name);
        Assert.Equal(new InfoTarget(InfoKind.Item, 5), title.Inside);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_recipe_without_its_item_leads_nowhere() => Assert.Null(new InfoTitle("Potion", 7, 0).Making(3, Language.French).Inside);
}

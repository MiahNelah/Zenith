using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F84")]
public sealed class F84Tests
{
    private static IReadOnlyList<QuestInfoRow> Recipe(string crafter, string? level, bool? met = null)
        => RecipeInfo.Rows(new RecipeFacts(F63Data.Item(1), 1, crafter, []) { Level = level, LevelMet = met }, null, Language.French);

    private static Origin Trade(string price, string? zone) => F64Data.Way(OriginKind.Exchange, price) with { Second = "Rowena", Third = zone };

    [Fact]
    [Trait("Spec", "R-860")]
    public void A_fish_has_rows_of_the_usual_height_except_its_places()
    {
        var names = new FishNames(i => F63Data.Item(i), _ => false, _ => "Pluie", _ => null);
        var rows = FishInfo.Rows(new FishFacts(F63Data.Item(1), new FishGuide { Bait = 5, Weather = [1] }) { Spots = [new Origin(OriginKind.Fishing, "Lac")] }, names, Language.French);
        Assert.Equal(["Lac"], rows.Where(r => r.Compact).Select(r => r.Value));
    }

    [Property]
    [Trait("Spec", "R-860")]
    public bool Five_places_never_more_above_a_category(ushort room, ushort stay, ushort places)
        => InfoPages.Shares(room, stay, places, true).Scrolled <= 5 * InfoHeights.Compact;

    [Fact]
    [Trait("Spec", "R-862")]
    public void An_exchange_says_its_place_under_the_cursor()
    {
        var rows = F64Data.Rows(Trade("5x Assignat", "Mor Dhona"));
        Assert.Equal(["Prix | Marchand", "5x Assignat | Rowena"], rows.Skip(1).Select(F64Data.Said));
        Assert.Contains("Lieu : Mor Dhona", rows[^1].Tooltip);
    }

    [Fact]
    [Trait("Spec", "R-862")]
    [Trait("Category", "Adversarial")]
    public void An_exchange_without_place_says_nothing_more() => Assert.Null(F64Data.Rows(Trade("5x", " "))[^1].Tooltip);

    [Fact]
    [Trait("Spec", "R-862")]
    [Trait("Category", "Adversarial")]
    public void A_merchant_in_two_places_stays_on_two_lines() => Assert.Equal(2, F64Data.Rows(Trade("5x", "A"), Trade("5x", "B")).Count(r => !r.IsHeader));

    [Fact]
    [Trait("Spec", "R-862")]
    [Trait("Category", "Adversarial")]
    public void A_sale_keeps_its_place() => Assert.Equal("Prix | Marchand | Lieu", F64Data.Said(F64Data.Rows(F64Data.Way(OriginKind.Shop, "5") with { Second = "a", Third = "b" })[1]));

    [Fact]
    [Trait("Spec", "R-864")]
    public void The_level_faces_the_job()
    {
        var row = Recipe("Forgeron", "50 ★", false)[1];
        Assert.Equal(("Forgeron", null, "Niveau", "50 ★", false), (row.Value, row.Met, row.Beside?.Label, row.Beside?.Value, row.Beside?.Met));
    }

    [Theory]
    [Trait("Spec", "R-864")]
    [Trait("Category", "Adversarial")]
    [InlineData("Forgeron", null, "Job")]
    [InlineData("Forgeron", " ", "Job")]
    [InlineData("", "50", "Niveau")]
    public void One_without_the_other_has_its_own_line(string crafter, string? level, string label)
    {
        var row = Recipe(crafter, level)[1];
        Assert.Equal((label, null), (row.Label, row.Beside));
    }
}

using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class TitleData
{
    public static TitleReward Reward(uint title, uint achievement, string category = "Battle")
        => new(title, achievement, $"Ach{achievement}", 9000 + achievement, new SetSource(category, $"cat{achievement}"));
}

[Trait("Feature", "F29")]
public sealed class TitlesTests
{
    [Theory]
    [InlineData("the Hero", "the Heroine", "The Hero / The Heroine")]
    [InlineData("Paladin", "Paladin", "Paladin")]
    [InlineData("  Paladin ", "", "Paladin")]
    [InlineData("", "the Heroine", "The Heroine")]
    [Trait("Spec", "R-290")]
    public void Name_shows_both_forms_only_when_they_differ(string masculine, string feminine, string expected)
        => Assert.Equal(expected, Titles.Name(masculine, feminine));

    [Fact]
    [Trait("Spec", "R-290")]
    public void Catalog_rows_with_order_and_prefix_description()
    {
        var catalog = Titles.Build([new TitleRow(1, "Sir", "Dame", true, 5), new TitleRow(2, "", "", false, 1), new TitleRow(3, "of Ul'dah", "of Ul'dah", false, 2)], [], Language.English);
        Assert.Equal([1u, 3u], catalog.Rows.Select(r => r.Id));
        Assert.Equal(["Sir / Dame", "Of Ul'dah"], catalog.Rows.Select(r => r.Name));
        Assert.Equal([5, 2], catalog.Rows.Select(r => r.Order));
        Assert.All(catalog.Rows, r => Assert.Null(r.Description)); // R-322 (was: before / after the name)
    }

    [Fact]
    [Trait("Spec", "R-291")]
    public void Sources_and_icon_come_from_the_rewarding_achievements()
    {
        var catalog = Titles.Build([new TitleRow(1, "Sir", "Sir", true, 1)], [TitleData.Reward(1, 30, "PvP"), TitleData.Reward(1, 20, "Battle")], Language.English);
        Assert.Equal([new SetSource("Battle", "Ach20"), new SetSource("PvP", "Ach30")], catalog.Sources.For(1));
        Assert.Equal(0u, Assert.Single(catalog.Rows).Icon); // R-295: titles have no icon
    }

    [Fact]
    [Trait("Spec", "R-292")]
    public void Patch_of_the_first_achievement_that_has_one()
    {
        var catalog = Titles.Build([new TitleRow(1, "Sir", "Sir", true, 1), new TitleRow(2, "Lord", "Lord", true, 2)], [TitleData.Reward(1, 30), TitleData.Reward(1, 20), TitleData.Reward(2, 40)], Language.English);
        var patches = Titles.Patches(catalog, new Dictionary<uint, string> { [30] = "3.0", [40] = "6.1" });
        Assert.Equal(new Dictionary<uint, string> { [1] = "3.0", [2] = "6.1" }, patches);
    }

    [Property]
    [Trait("Spec", "R-290")]
    public bool Name_never_throws_and_is_empty_only_when_both_forms_are(string? masculine, string? feminine)
    {
        var name = Titles.Name(masculine, feminine);
        return string.IsNullOrWhiteSpace(masculine) && string.IsNullOrWhiteSpace(feminine) ? name is null : !string.IsNullOrWhiteSpace(name);
    }
}

[Trait("Feature", "F29")]
[Trait("Category", "Adversarial")]
public sealed class TitlesAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-291")]
    public void Title_without_achievement_has_no_source_and_no_icon()
    {
        var catalog = Titles.Build([new TitleRow(1, "Sir", "Sir", true, 1)], [], Language.English);
        Assert.Empty(catalog.Sources.For(1));
        Assert.Equal(0u, Assert.Single(catalog.Rows).Icon);
    }

    [Fact]
    [Trait("Spec", "R-291")]
    public void Duplicate_rewards_give_one_source()
    {
        var catalog = Titles.Build([new TitleRow(1, "Sir", "Sir", true, 1)], [TitleData.Reward(1, 20), TitleData.Reward(1, 20)], Language.English);
        Assert.Single(catalog.Sources.For(1));
    }

    [Fact]
    [Trait("Spec", "R-291")]
    public void Rewards_for_unknown_or_unnamed_titles_are_ignored()
    {
        var catalog = Titles.Build([new TitleRow(1, "", " ", true, 1)], [TitleData.Reward(1, 20), TitleData.Reward(99, 21)], Language.English);
        Assert.Empty(catalog.Rows);
        Assert.Empty(catalog.Sources.For(1));
        Assert.Empty(catalog.Sources.For(99));
        Assert.Empty(Titles.Patches(catalog, new Dictionary<uint, string> { [20] = "2.0", [21] = "2.1" }));
    }

    [Fact]
    [Trait("Spec", "R-291")]
    public void Legacy_achievements_make_legacy_titles()
    {
        var catalog = Titles.Build([new TitleRow(1, "Sir", "Sir", true, 1)], [TitleData.Reward(1, 20, SourceCategories.Legacy)], Language.English);
        Assert.True(new ContentExclusion(false, false, true).Excludes(catalog.Sources.For(1)));
    }

    [Fact]
    [Trait("Spec", "R-292")]
    public void No_patch_when_no_achievement_has_one()
    {
        var catalog = Titles.Build([new TitleRow(1, "Sir", "Sir", true, 1)], [TitleData.Reward(1, 20)], Language.English);
        Assert.Empty(Titles.Patches(catalog, new Dictionary<uint, string>()));
    }

    [Fact]
    [Trait("Spec", "R-290")]
    public void No_description_in_any_language()
    {
        var catalog = Titles.Build([new TitleRow(1, "Sir", "Dame", false, 1)], [], Language.French);
        Assert.Null(Assert.Single(catalog.Rows).Description); // R-322
    }

    [Fact]
    [Trait("Spec", "R-293")]
    public void Title_warning_in_the_banner()
    {
        var view = new CollectibleView([], true, 0, 0, []);
        Assert.Equal([new Notice(Loc.Get(Language.English, Text.TitlesNotLoaded), true)],
            DisplayRows.Notices(view, listLoaded: false, Language.English, Text.TitlesNotLoaded));
    }
}

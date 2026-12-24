using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F26")]
public sealed class AchievementTests
{
    [Theory]
    [Trait("Spec", "R-251")]
    [InlineData("Battle", "Dungeons", "Battle")]
    [InlineData("Quests", "Seasonal Events", SourceCategories.Event)]
    [InlineData("Legacy", "Seasonal Events", SourceCategories.Legacy)]
    [InlineData("Legacy", "Battle", SourceCategories.Legacy)]
    [InlineData("Crafting & Gathering", "Carpenter", "Crafting & Gathering")]
    public void Category_follows_kind_with_legacy_and_events_first(string kind, string category, string expected)
        => Assert.Equal(expected, AchievementSources.Category(kind, category));

    [Fact]
    [Trait("Spec", "R-250")]
    public void Order_sorts_by_kind_then_category_then_order()
    {
        Assert.True(AchievementSources.Order(1, 999, 9999) < AchievementSources.Order(2, 0, 0));
        Assert.True(AchievementSources.Order(1, 1, 9999) < AchievementSources.Order(1, 2, 0));
    }

    [Fact]
    [Trait("Spec", "R-253")]
    public void Legacy_achievements_are_excluded_by_the_legacy_setting_only()
    {
        IReadOnlyList<SetSource> legacy = [new(SourceCategories.Legacy, "Battle")];
        Assert.True(new ContentExclusion(false, false, Legacy: true).Excludes(legacy));
        Assert.False(new ContentExclusion(true, true).Excludes(legacy));
    }

    [Fact]
    [Trait("Spec", "R-250")]
    public void Catalog_keeps_points_and_description()
    {
        var item = Assert.Single(CollectibleCatalogBuilder.Build(CollectibleKind.Achievement, [new RawCollectible(5, "To Crush Your Enemies I", 1, 3, 10, null, "Defeat 100 enemies.")]));
        Assert.Equal(10, item.Rarity);
        Assert.Equal("Defeat 100 enemies.", item.Description);
    }

    [Property]
    [Trait("Spec", "R-250")]
    public bool Order_is_monotonic(byte k1, byte c1, ushort o1, byte k2, byte c2, ushort o2)
    {
        var a = AchievementSources.Order(k1 % 214, c1, o1 % 10_000);
        var b = AchievementSources.Order(k2 % 214, c2, o2 % 10_000);
        var lexicographic = (k1 % 214, (int)c1, o1 % 10_000).CompareTo((k2 % 214, (int)c2, o2 % 10_000));
        return Math.Sign(a.CompareTo(b)) == Math.Sign(lexicographic);
    }
}

[Trait("Feature", "F26")]
[Trait("Category", "Adversarial")]
public sealed class AchievementAdversarialTests
{
    [Theory]
    [Trait("Spec", "R-251")]
    [InlineData(null, null, SourceCategories.Unknown)]
    [InlineData("", "", SourceCategories.Unknown)]
    [InlineData("   ", "Seasonal Events", SourceCategories.Event)]
    [InlineData("legacy", "x", SourceCategories.Legacy)]
    [InlineData(" Legacy ", "x", SourceCategories.Legacy)]
    [InlineData("Quests", "seasonal events", SourceCategories.Event)]
    [InlineData(" Battle ", "x", "Battle")]
    public void Names_are_trimmed_and_compared_without_case(string? kind, string? category, string expected)
        => Assert.Equal(expected, AchievementSources.Category(kind, category));

    [Fact]
    [Trait("Spec", "R-251")]
    public void Similar_names_are_not_mistaken_for_special_ones()
    {
        Assert.Equal("Legacy Items", AchievementSources.Category("Legacy Items", "x"));
        Assert.Equal("Quests", AchievementSources.Category("Quests", "Seasonal Events 2"));
    }

    [Theory]
    [Trait("Spec", "R-250")]
    [InlineData(-1, 0, 0)]
    [InlineData(0, -1, 0)]
    [InlineData(0, 0, -1)]
    [InlineData(0, 1000, 0)]
    [InlineData(0, 0, 10_000)]
    [InlineData(214, 0, 0)]
    public void Out_of_range_orders_are_rejected(int kind, int category, int order)
        => Assert.Throws<ArgumentOutOfRangeException>(() => AchievementSources.Order(kind, category, order));

    [Fact]
    [Trait("Spec", "R-250")]
    public void Largest_allowed_order_does_not_overflow()
        => Assert.Equal(2_139_999_999, AchievementSources.Order(213, 999, 9999));

    [Fact]
    [Trait("Spec", "R-250")]
    public void Achievements_without_icon_or_name_are_dropped()
        => Assert.Empty(CollectibleCatalogBuilder.Build(CollectibleKind.Achievement, [new RawCollectible(1, "", 1, 0), new RawCollectible(2, "x", 0, 0)]));

    [Fact]
    [Trait("Spec", "R-253")]
    public void Legacy_exclusion_ignores_case_and_needs_every_source()
    {
        var legacy = new ContentExclusion(false, false, Legacy: true);
        Assert.True(legacy.Excludes([new SetSource("LEGACY", "")]));
        Assert.False(legacy.Excludes([new SetSource("Legacy", ""), new SetSource("Battle", "")]));
    }
}

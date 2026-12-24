using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Tests.Localization;

[Trait("Feature", "F19")]
public sealed class CategoryLabelsTests
{
    private static readonly Dictionary<string, string> GeneratedFr = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Quest"] = "Quête",
        ["Premium"] = "Premium",
        ["Dungeon"] = "Donjon",
    };

    [Theory]
    [Trait("Spec", "R-183")]
    [InlineData(Language.French, "Quest", "Quête")]
    [InlineData(Language.French, "Premium", "Boutique en ligne")]
    [InlineData(Language.Japanese, "Dungeon", "ダンジョン")]
    [InlineData(Language.English, "Dungeon", "Dungeon")]
    [InlineData(Language.French, "Unknown", "Source inconnue")]
    public void Names_follow_the_priority(Language language, string category, string expected)
        => Assert.Equal(expected, CategoryLabels.Name(language, category, language == Language.French ? GeneratedFr : null));
}

[Trait("Feature", "F19")]
[Trait("Category", "Adversarial")]
public sealed class CategoryLabelsAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-183")]
    public void Lookup_ignores_case()
        => Assert.Equal("ダンジョン", CategoryLabels.Name(Language.Japanese, "DUNGEON", null));

    [Fact]
    [Trait("Spec", "R-183")]
    public void Unknown_categories_show_the_key()
        => Assert.Equal("Glamour Chest", CategoryLabels.Name(Language.German, "Glamour Chest", new Dictionary<string, string>()));

    [Theory]
    [Trait("Spec", "R-183")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_categories_are_unknown(string? category)
        => Assert.Equal(Loc.Get(Language.German, Text.CategoryUnknown), CategoryLabels.Name(Language.German, category, null));

    [Fact]
    [Trait("Spec", "R-183")]
    public void Generated_names_equal_to_the_key_are_not_used_over_the_key_but_change_nothing()
        => Assert.Equal("Bozja", CategoryLabels.Name(Language.French, "Bozja", new Dictionary<string, string> { ["Bozja"] = "Bozja" }));

    [Fact]
    [Trait("Spec", "R-183")]
    public void Game_localized_categories_pass_through()
        => Assert.Equal("Classes/Jobs", CategoryLabels.Name(Language.French, "Classes/Jobs", null));

    [Fact]
    [Trait("Spec", "R-183")]
    public void Every_reviewed_japanese_name_is_non_blank()
        => Assert.All(CategoryLabels.Reviewed(Language.Japanese), kv => Assert.False(string.IsNullOrWhiteSpace(kv.Value)));

    [Fact]
    [Trait("Spec", "R-183")]
    public void Unknown_language_uses_english()
        => Assert.Equal("Dungeon", CategoryLabels.Name((Language)99, "Dungeon", null));
}

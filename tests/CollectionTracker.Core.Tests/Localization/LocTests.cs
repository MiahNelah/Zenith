using System.Globalization;
using System.Text.RegularExpressions;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Tests.Localization;

[Trait("Feature", "F19")]
public sealed partial class LocTests
{
    [GeneratedRegex(@"\{(\d+)\}")]
    private static partial Regex Placeholder();

    [Theory]
    [Trait("Spec", "R-180")]
    [InlineData(Language.English, "Minions")]
    [InlineData(Language.French, "Mascottes")]
    [InlineData(Language.German, "Begleiter")]
    [InlineData(Language.Japanese, "ミニオン")]
    public void Texts_follow_the_language(Language language, string expected) => Assert.Equal(expected, Loc.Get(language, Text.TabMinions));

    [Fact]
    [Trait("Spec", "R-181")]
    public void Every_text_exists_in_the_four_languages()
    {
        foreach (var key in Enum.GetValues<Text>())
        {
            Assert.True(Loc.Entries.TryGetValue(key, out var values), $"{key} has no translation");
            Assert.Equal(Enum.GetValues<Language>().Length, values.Length);
            Assert.All(values, v => Assert.False(string.IsNullOrWhiteSpace(v), $"{key} has an empty translation"));
        }
    }

    [Fact]
    [Trait("Spec", "R-181")]
    public void Placeholders_are_the_same_in_every_language()
    {
        foreach (var (key, values) in Loc.Entries)
        {
            var expected = Placeholder().Matches(values[0]).Select(m => m.Value).Order().Distinct().ToList();
            Assert.All(values, v => Assert.Equal(expected, Placeholder().Matches(v).Select(m => m.Value).Order().Distinct()));
        }
    }

    [Fact]
    [Trait("Spec", "R-181")]
    public void Every_text_can_be_formatted()
    {
        foreach (var (key, values) in Loc.Entries)
        {
            for (var i = 0; i < values.Length; i++)
            {
                var text = Loc.Format((Language)i, key, 1, 2, 3, 4, 5);
                Assert.DoesNotContain("{", text.Replace("{{", "", StringComparison.Ordinal), StringComparison.Ordinal);
            }
        }
    }
}

[Trait("Feature", "F19")]
[Trait("Category", "Adversarial")]
public sealed class LocAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-180")]
    public void Unknown_language_falls_back_to_english()
        => Assert.Equal("Mounts", Loc.Get((Language)42, Text.TabMounts));

    [Fact]
    [Trait("Spec", "R-180")]
    public void Unknown_key_gives_its_name_instead_of_throwing()
        => Assert.Equal("12345", Loc.Get(Language.French, (Text)12345));

    [Fact]
    [Trait("Spec", "R-181")]
    public void No_text_contains_an_imgui_id_separator()
        => Assert.All(Loc.Entries, kv => Assert.All(kv.Value, v => Assert.DoesNotContain("#", v, StringComparison.Ordinal)));

    [Fact]
    [Trait("Spec", "R-181")]
    public void No_text_has_stray_braces()
        => Assert.All(Loc.Entries, kv => Assert.All(kv.Value, v =>
            Assert.Matches(@"^([^{}]|\{\d+\})*$", v)));

    [Fact]
    [Trait("Spec", "R-184")]
    public void Formatting_ignores_the_machine_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
            Assert.Equal("Obtained: 1234 / 5678", Loc.Format(Language.English, Text.CollectibleSummary, 1234, 5678));
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("Erhalten: 1.5 / 2", Loc.Format(Language.German, Text.CollectibleSummary, 1.5, 2));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    [Trait("Spec", "R-181")]
    public void Missing_arguments_throw_format_exception_rather_than_show_garbage()
        => Assert.Throws<FormatException>(() => Loc.Format(Language.Japanese, Text.OutfitSummary, 1));

    [Fact]
    [Trait("Spec", "R-181")]
    public void Translations_are_trimmed()
        => Assert.All(Loc.Entries, kv => Assert.All(kv.Value, v => Assert.Equal(v.Trim(), v)));
}

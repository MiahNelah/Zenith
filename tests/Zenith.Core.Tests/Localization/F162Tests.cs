using System.Globalization;
using System.Text.RegularExpressions;
using Zenith.Core.Localization;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Localization;

[Trait("Feature", "F162")]
public sealed partial class F162Tests
{
    private const long Mega = 1024 * 1024;

    [GeneratedRegex(@"\d+")]
    private static partial Regex Number();

    private static NameTable Table(int lines, bool all)
        => new(Language.French, Enumerable.Range(1, lines).Select(i => new NameLine(new NameKey("Item", (uint)i), new LanguageNames($"Sword {i}", $"Épée {i}", all ? $"Schwert {i}" : null, all ? $"剣 {i}" : null))));

    [Fact]
    [Trait("Spec", "R-1520")]
    public void Each_language_the_search_and_the_total_are_told()
        => Assert.Equal("Langues en mémoire : Deutsch 48 Mo, 日本語 49 Mo, recherche 17 Mo (environ 114 Mo au total)",
            new LanguageUse([(Language.German, 48 * Mega), (Language.Japanese, 49 * Mega)], null, 17 * Mega).Tell(Language.French));

    [Fact]
    [Trait("Spec", "R-1520")]
    [Trait("Category", "Adversarial")]
    public void Nothing_in_memory_is_said_so()
    {
        Assert.Equal("Langues en mémoire : rien pour le moment", new LanguageUse([], null, 0).Tell(Language.French));
        Assert.All(Enum.GetValues<Language>(), l => Assert.DoesNotMatch(Number(), new LanguageUse([], null, 0).Tell(l)));
    }

    [Fact]
    [Trait("Spec", "R-1520")]
    [Trait("Category", "Adversarial")]
    public void What_is_being_read_has_no_size_yet()
    {
        Assert.Equal("Langues en mémoire : English (lecture…)", new LanguageUse([], Language.English, 0).Tell(Language.French));
        Assert.Equal("Langues en mémoire : Deutsch 48 Mo, English (lecture…) (environ 48 Mo au total)", new LanguageUse([(Language.German, 48 * Mega)], Language.English, 0).Tell(Language.French));
    }

    [Fact]
    [Trait("Spec", "R-1521")]
    [Trait("Category", "Adversarial")]
    public void A_small_table_is_never_told_as_nothing()
        => Assert.Equal("Langues en mémoire : recherche 1 Mo (environ 1 Mo au total)", new LanguageUse([], null, 1).Tell(Language.French));

    [Fact]
    [Trait("Spec", "R-1521")]
    [Trait("Category", "Adversarial")]
    public void A_shared_table_is_counted_once()
    {
        var (all, pair) = (Table(1000, true), Table(1000, false));
        Assert.Equal(LanguageUse.SheetBytes, LanguageUse.Of(all, all));
        Assert.Equal(LanguageUse.SheetBytes + pair.Size, LanguageUse.Of(pair, all));
        Assert.Equal(LanguageUse.SheetBytes + pair.Size, LanguageUse.Of(pair, null));
        Assert.Equal(LanguageUse.SheetBytes, LanguageUse.Of(null, null)); // its names could not be read
    }

    [Fact]
    [Trait("Spec", "R-1521")]
    [Trait("Category", "Adversarial")]
    public void The_size_of_a_table_is_that_of_what_it_keeps()
    {
        Assert.InRange(Table(0, true).Size, 1, 1000);
        Assert.InRange(Table(10_000, false).Size, 10_000 * 24, 10_000 * 120); // two texts of some ten letters, and their numbers
        Assert.True(Table(10_000, true).Size > Table(10_000, false).Size);
    }

    [Fact]
    [Trait("Spec", "R-1520")]
    public void The_most_that_was_taken_is_remembered()
    {
        var (small, big) = (new LanguageUse([(Language.German, 48 * Mega)], null, 0), new LanguageUse([(Language.German, 48 * Mega)], null, 17 * Mega));
        Assert.Same(big, LanguageUse.Most(LanguageUse.Most(small, big), small));
        Assert.Equal("Au plus haut depuis le lancement : Deutsch 48 Mo, recherche 17 Mo (environ 65 Mo au total)", big.TellMost(Language.French));
        Assert.Equal(string.Empty, new LanguageUse([], Language.English, 0).TellMost(Language.French)); // nothing yet
    }

    [Property]
    [Trait("Spec", "R-1521")]
    [Trait("Category", "Adversarial")]
    public bool The_total_is_the_sum_of_what_is_shown(uint english, uint german, uint search)
    {
        var use = new LanguageUse([(Language.English, english), (Language.German, german)], null, search);
        return Enum.GetValues<Language>().All(l =>
        {
            var numbers = Number().Matches(use.Tell(l)).Select(m => long.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
            return numbers[^1] == numbers[..^1].Sum() && numbers.Count == (search == 0 ? 3 : 4);
        });
    }
}

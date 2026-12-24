using CollectionTracker.Core.Collectibles;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F15")]
public sealed class ItemTitleTests
{
    [Theory]
    [Trait("Spec", "R-142")]
    [InlineData("Méthode de coiffure “Carré avec demi-chignon”", "Carré avec demi-chignon")]
    [InlineData("Méthode de coiffure “Lightning et Snow”", "Lightning et Snow")]
    [InlineData("Modern Aesthetics - Form and Function", "Form and Function")]
    [InlineData("Modern Aesthetics - Curls", "Curls")]
    [InlineData("Magazin „Moderne Ästhetik - Locken“", "Locken")]
    [InlineData("ヘアカタログ:カーリー", "カーリー")]
    [InlineData("ヘアカタログ：カーリー", "カーリー")]
    [InlineData("髪型「ボブ」", "ボブ")]
    [InlineData("L'Art du portrait : Frappe fatale", "Frappe fatale")]
    [InlineData("Rouleau « Answers »", "Answers")]
    [InlineData("Peut être choisie chez l'esthéticien.", "Peut être choisie chez l'esthéticien.")]
    public void Extracts_the_title(string name, string expected) => Assert.Equal(expected, ItemTitle.Extract(name));

    [Property]
    [Trait("Spec", "R-142")]
    public bool Never_throws_and_is_trimmed(string? name)
    {
        var title = ItemTitle.Extract(name);
        return title == title.Trim();
    }

    [Property]
    [Trait("Spec", "R-142")]
    public bool Quoted_titles_round_trip(string? inner, string? prefix)
    {
        static string Plain(string? s) => new([.. (s ?? "").Where(c => !char.IsControl(c) && !char.IsSurrogate(c) && "“”„«»\":：「」『』".IndexOf(c, StringComparison.Ordinal) < 0)]);
        var title = Plain(inner).Replace(" - ", " ", StringComparison.Ordinal).Trim();
        return title.Length == 0 || ItemTitle.Extract($"{Plain(prefix)} “{title}”") == title;
    }
}

[Trait("Feature", "F15")]
[Trait("Category", "Adversarial")]
public sealed class ItemTitleAdversarialTests
{
    [Theory]
    [Trait("Spec", "R-142")]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    public void Missing_names_give_an_empty_title(string? name, string expected) => Assert.Equal(expected, ItemTitle.Extract(name));

    [Theory]
    [Trait("Spec", "R-142")]
    [InlineData("Méthode “”", "Méthode “”")]
    [InlineData("Méthode “   ”", "Méthode “   ”")]
    [InlineData("Rouleau :  ", "Rouleau :")]
    public void Empty_titles_fall_back_to_the_whole_name(string name, string expected) => Assert.Equal(expected, ItemTitle.Extract(name));

    [Theory]
    [Trait("Spec", "R-142")]
    [InlineData("Méthode “Ouvert", "Méthode “Ouvert")]
    [InlineData("Méthode ”Fermé“", "Méthode ”Fermé“")]
    public void Unbalanced_quotes_are_not_titles(string name, string expected) => Assert.Equal(expected, ItemTitle.Extract(name));

    [Fact]
    [Trait("Spec", "R-142")]
    public void Nested_quotes_keep_the_outermost_pair()
        => Assert.Equal("Le “petit” chignon", ItemTitle.Extract("Méthode de coiffure “Le “petit” chignon”"));

    [Fact]
    [Trait("Spec", "R-142")]
    public void Quotes_win_over_colons()
        => Assert.Equal("A : B", ItemTitle.Extract("Rouleau : “A : B”"));

    [Fact]
    [Trait("Spec", "R-142")]
    public void Non_breaking_spaces_are_trimmed()
        => Assert.Equal("Frappe fatale", ItemTitle.Extract("L'Art du portrait\u00a0:\u00a0Frappe fatale\u202f"));

    [Fact]
    [Trait("Spec", "R-142")]
    public void Lone_surrogates_do_not_throw()
        => Assert.Equal("\ud800x", ItemTitle.Extract("Méthode “\ud800x”"));

    [Fact]
    [Trait("Spec", "R-142")]
    public void Empty_part_after_dash_keeps_the_previous_step()
    {
        Assert.Equal("Modern Aesthetics -", ItemTitle.Extract("Modern Aesthetics - "));
        Assert.Equal("A - B", ItemTitle.Extract("Modern Aesthetics - A - B"));
    }

    [Fact]
    [Trait("Spec", "R-142")]
    public void Mixed_quote_kinds_use_the_first_opening_one()
        => Assert.Equal("Lightning „et“ Snow", ItemTitle.Extract("Méthode “Lightning „et“ Snow”"));
}

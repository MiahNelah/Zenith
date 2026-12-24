using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F31")]
public sealed class NativePolish2Tests
{
    private static readonly CompletionState[] States = [CompletionState.NotStarted, CompletionState.InProgress, CompletionState.Complete];

    [Theory]
    [InlineData(Gender.Male, "The Hero")]
    [InlineData(Gender.Female, "The Heroine")]
    [InlineData(null, "The Hero / The Heroine")]
    [Trait("Spec", "R-295")]
    public void Title_name_follows_the_character_gender(Gender? gender, string expected)
        => Assert.Equal(expected, Titles.Name("the Hero", "the Heroine", gender));

    [Fact]
    [Trait("Spec", "R-295")]
    public void Catalog_names_by_gender_and_has_no_icons()
    {
        var catalog = Titles.Build([new TitleRow(1, "Sir", "Dame", true, 1)], [new TitleReward(1, 20, "Ach", 9020, new Core.Sources.SetSource("Battle", "b"))], Language.English);
        Assert.Equal(0u, Assert.Single(catalog.Rows).Icon);
        Assert.Equal("Dame", Titles.NameFor(catalog, 1, Gender.Female));
        Assert.Equal("Sir", Titles.NameFor(catalog, 1, Gender.Male));
        Assert.Equal("Sir / Dame", Titles.NameFor(catalog, 1, null));
        Assert.False(DisplayRows.ShowsIcon(CollectibleKind.Title));
    }

    [Fact]
    [Trait("Spec", "R-295")]
    public void Rows_use_the_display_name()
    {
        var view = DisplayData.View(true, DisplayData.Entry(1, false, "Sir / Dame"));
        var row = Assert.Single(DisplayRows.Items(view, CollectibleQuery.Neutral, DisplayData.Describe, Language.English, new ItemRowOptions(NameOf: _ => "Dame")));
        Assert.Equal("Dame", row.Name);
    }

    [Fact]
    [Trait("Spec", "R-312")]
    public void Status_choice_of_the_shown_states()
    {
        Assert.Equal(StateChoice.Every, StateChoices.Of(States, _ => true));
        Assert.Equal(StateChoice.Of(CompletionState.InProgress), StateChoices.Of(States, s => s == CompletionState.InProgress));
        Assert.Equal(StateChoice.Custom, StateChoices.Of(States, s => s != CompletionState.Complete));
    }

    [Fact]
    [Trait("Spec", "R-312")]
    public void Status_options_offer_custom_only_when_current()
    {
        Assert.Equal([StateChoice.Every, .. States.Select(StateChoice.Of)], StateChoices.Options(States, StateChoice.Every));
        Assert.Equal([StateChoice.Every, .. States.Select(StateChoice.Of), StateChoice.Custom], StateChoices.Options(States, StateChoice.Custom));
    }

    [Fact]
    [Trait("Spec", "R-312")]
    public void Choosing_a_status_shows_only_it()
    {
        var shown = StateChoices.Apply(States, StateChoice.Of(CompletionState.Complete))!;
        Assert.Equal([false, false, true], States.Select(shown));
        Assert.All(States, s => Assert.True(StateChoices.Apply(States, StateChoice.Every)!(s)));
    }

    [Theory]
    [InlineData(false, false, FilterChoice.Any)]
    [InlineData(true, false, FilterChoice.Include)]
    [InlineData(false, true, FilterChoice.Exclude)]
    [Trait("Spec", "R-313")]
    public void Source_choice_of_a_category(bool included, bool excluded, FilterChoice expected)
        => Assert.Equal(expected, FilterChoices.Of(new CategoryRow("Quest", "Quest", included, excluded)));

    [Fact]
    [Trait("Spec", "R-310")]
    public void Filters_are_active_when_one_differs_from_its_default()
    {
        Assert.False(FilterChoices.Active(true, ExpansionChoice.Any, 0, 0));
        Assert.True(FilterChoices.Active(false, ExpansionChoice.Any, 0, 0));
        Assert.True(FilterChoices.Active(true, ExpansionChoice.Of(2), 0, 0));
        Assert.True(FilterChoices.Active(true, ExpansionChoice.Any, 0, 1));
    }

    [Property]
    [Trait("Spec", "R-312")]
    public bool Applying_a_choice_gives_it_back(byte pick)
    {
        var options = StateChoices.Options(States, StateChoice.Every);
        var choice = options[pick % options.Count];
        var shown = StateChoices.Apply(States, choice)!;
        return StateChoices.Of(States, shown) == choice;
    }
}

[Trait("Feature", "F31")]
[Trait("Category", "Adversarial")]
public sealed class NativePolish2AdversarialTests
{
    private static readonly CompletionState[] States = [CompletionState.NotStarted, CompletionState.InProgress, CompletionState.Complete];

    [Theory]
    [InlineData("", "the Heroine", Gender.Male, "The Heroine")]
    [InlineData("the Hero", " ", Gender.Female, "The Hero")]
    [InlineData("", "", Gender.Female, null)]
    [Trait("Spec", "R-295")]
    public void Empty_form_falls_back_to_the_other(string masculine, string feminine, Gender gender, string? expected)
        => Assert.Equal(expected, Titles.Name(masculine, feminine, gender));

    [Fact]
    [Trait("Spec", "R-295")]
    public void Unknown_title_has_no_gendered_name()
        => Assert.Null(Titles.NameFor(Titles.Build([], [], Language.English), 5, Gender.Male));

    [Fact]
    [Trait("Spec", "R-312")]
    public void Choosing_custom_changes_nothing()
        => Assert.Null(StateChoices.Apply(States, StateChoice.Custom));

    [Fact]
    [Trait("Spec", "R-312")]
    public void No_state_shown_is_custom()
        => Assert.Equal(StateChoice.Custom, StateChoices.Of(States, _ => false));

    [Fact]
    [Trait("Spec", "R-312")]
    public void A_single_state_list_is_every_state()
        => Assert.Equal(StateChoice.Every, StateChoices.Of([CompletionState.Complete], s => s == CompletionState.Complete));

    [Fact]
    [Trait("Spec", "R-313")]
    public void Inconsistent_category_counts_as_excluded()
        => Assert.Equal(FilterChoice.Exclude, FilterChoices.Of(new CategoryRow("Quest", "Quest", true, true)));

    [Fact]
    [Trait("Spec", "R-310")]
    public void Unknown_expansion_choice_is_active()
        => Assert.True(FilterChoices.Active(true, ExpansionChoice.Of(null), 0, 0));
}

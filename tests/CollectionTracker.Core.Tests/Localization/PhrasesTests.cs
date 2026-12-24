using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Localization;

[Trait("Feature", "F157")]
[Trait("Spec", "R-1473")]
public sealed class PhrasesTests
{
    private static Phrases Make(params (string?, string?)[] pairs) => new(
    [
        ("Noscea centrale", "Middle La Noscea"), ("Limsa Lominsa", "Limsa Lominsa"), ("dodo", "dodo hen"), ("Marque de loup", "Wolf Mark"), ("Le Manoir des Haukke", "Haukke Manor"),
        .. pairs,
    ], Language.English);

    [Theory]
    [InlineData("Noscea centrale", "Middle La Noscea")]
    [InlineData("Dodo", "Dodo hen")] // the capital of a line
    [InlineData("dodo", "dodo hen")]
    [InlineData("Noscea centrale (Dodo)", "Middle La Noscea (Dodo hen)")]
    [InlineData("Dodo, Noscea centrale : Le Manoir des Haukke", "Dodo hen, Middle La Noscea : Haukke Manor")]
    [InlineData("3x Marque de loup", "3x Wolf Mark")]
    [InlineData("1\u202F000x Marque de loup", "1\u202F000x Wolf Mark")]
    public void A_name_or_each_part_of_a_line(string text, string expected) => Assert.Equal(expected, Make().Of(text));

    [Theory]
    [Trait("Category", "Adversarial")]
    [InlineData("")]
    [InlineData("12,5 / 30")]
    [InlineData("Inconnu au bataillon")]
    [InlineData(" (")]
    [InlineData("3x")]
    [InlineData("3x ")]
    [InlineData("x")]
    [InlineData(")")]
    [InlineData(" : a")]
    [InlineData("a : ")]
    public void What_is_not_known_stays(string text) => Assert.Equal(text, Make().Of(text));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void What_is_already_told_in_the_other_language_stays()
    {
        var phrases = Make(("Raids", "Instanced Raids"), ("Duties", "Raids"), ("Obtained", "wrong"));
        Assert.Equal("Raids", phrases.Of("Raids"));
        Assert.Equal("Obtained", phrases.Of(Loc.Get(Language.English, Text.Owned)));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void The_first_of_two_same_names_wins() => Assert.Equal("The Peaks", Make(("Les Pics", "The Peaks"), ("Les Pics", "Peaks Gate")).Of("Les Pics"));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Empty_names_and_German_endings()
    {
        var phrases = new Phrases([(null, "x"), ("a[p]", null), ("", ""), ("Loup", ""), ("wild[a] Dodo", "wilder Dodo"), ("Marchand", "fliegend[a] Händler[p]")], Language.German);
        Assert.Equal(("Loup", "Wilder Dodo", "Fliegend Händler"), (phrases.Of("Loup"), phrases.Of("Wild Dodo"), phrases.Of("Marchand")));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void The_number_of_a_line_is_surer_than_its_text()
    {
        var phrases = new Phrases([("Soldat", "Private")], Language.English)
        {
            Exact = (page, quest) => page?.Id == 5 ? ("soldat", "storm soldier") : page?.Id == 6 ? ("soldat", "") : quest == 7 ? ("Soldat", "The Soldier") : null,
        };
        string Told(uint id) => phrases.Row(new QuestInfoRow("Rien", "Soldat") { Inside = new InfoTarget(InfoKind.Merchant, id) }).Value;
        Assert.Equal(("Storm soldier", "Private", "Private"), (Told(5), Told(6), Told(8))); // 6: no name in the other language
        Assert.Equal(("The Soldier", "Rien"), (phrases.Row(new QuestInfoRow("Rien", "Soldat") { Quest = 7 }).Value, phrases.Row(new QuestInfoRow("Rien") { Quest = 7 }).Label));
        Assert.Equal("Storm soldier", phrases.Title(new InfoTarget(InfoKind.Merchant, 5), "Soldat"));
    }

    [Theory]
    [Trait("Category", "Adversarial")]
    [InlineData("mechanisch[a] Dullahan", 0, "mechanischer Dullahan")]
    [InlineData("klein[a] Leanan", 1, "kleine Leanan")]
    [InlineData("artistisch[a] Gürteltier", 2, "artistisches Gürteltier")]
    [InlineData("alt[a] X", 9, "alt X")]
    [InlineData(null, 0, "")]
    public void German_adjectives_have_their_ending(string? text, int gender, string expected) => Assert.Equal(expected, Phrases.German(text!, gender));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void The_name_of_someone_hides_nothing()
        => Assert.Equal("Wildwood", new Phrases([("Sylvestre", "Wildwood")], Language.English, [("Quelqu'un", "Sylvestre"), ("Sylvestre", "Other")]).Of("Sylvestre"));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_line_keeps_where_it_leads()
    {
        var link = new WishLink("quests", 0, "Dodo") { Item = 7 };
        var place = new QuestPlace("Dodo", "Noscea centrale", 1, 2, 3, 134, 15);
        var row = Make().Row(new QuestInfoRow("Dodo", "Noscea centrale")
        {
            ItemId = 5, Quest = 6, Inside = new InfoTarget(InfoKind.Fate, 8), Place = place, State = new QuestState(RowStatus.Owned, "Obtained", link), Beside = new QuestInfoRow("x", "Dodo"),
            Cells = [new InfoCell("Dodo", 9) { Tags = [new PriceTag(3, "Marque de loup", 4, "2")] }],
        });
        Assert.Equal(("Dodo hen", "Middle La Noscea", 5u, 6u, new InfoTarget(InfoKind.Fate, 8)), (row.Label, row.Value, row.ItemId, row.Quest, row.Inside));
        Assert.Same(link, row.State!.Link); // R-1446: the main window keeps its language
        Assert.Equal((RowStatus.Owned, "Obtained", "Dodo hen"), (row.Status, row.StatusText, row.Beside!.Value));
        Assert.Equal(place with { Giver = "Dodo hen", Zone = "Middle La Noscea" }, row.Place);
        Assert.Equal(("Dodo hen", 9u, "Wolf Mark"), (row.Cells![0].Text, row.Cells[0].Icon, row.Cells[0].Tags[0].Name));
    }

    [Fact]
    public void Quests_and_their_chain()
    {
        var chain = Quests.Chain(new QuestGraph([new QuestRow(1, "Dodo", 0, 1, 1, 0)]), 1, null, null, Language.English);
        Assert.Equal("Dodo hen", Assert.Single(Make().Chain(chain)!.Rows).Name);
        Assert.Null(Make().Chain(null));
        Assert.Null(Make().Card(null));
        Assert.Equal("Dodo hen", Make().Card(new QuestCard([new QuestInfoRow("Dodo")], null))!.Rows[0].Label);
    }

    [Property]
    [Trait("Category", "Adversarial")]
    public bool Never_fails_and_always_says_the_same(string text)
    {
        var phrases = Make();
        return text is null || (phrases.Of(text) is { } once && once == phrases.Of(text) && Make().Of(text) == once);
    }
}

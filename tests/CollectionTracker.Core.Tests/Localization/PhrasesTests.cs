using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Localization;

[Trait("Feature", "F157")]
[Trait("Spec", "R-1473")]
public sealed class PhrasesTests
{
    private static LanguageNames English(string? from, string? to) => new(to, from, null, null);

    private static Phrases Told(params NameLine[] lines) => new(new NameTable(Language.French, lines), Language.English);

    /// <summary>Lines without a number that a page has.</summary>
    private static NameLine[] Named(params (string?, string?)[] pairs) => [.. pairs.Select((p, i) => new NameLine(new NameKey("PlaceName", (uint)i + 1), English(p.Item1, p.Item2)))];

    private static Phrases Make(params (string?, string?)[] pairs) => Told(Named(
    [
        ("Noscea centrale", "Middle La Noscea"), ("Limsa Lominsa", "Limsa Lominsa"), ("dodo", "dodo hen"), ("Marque de loup", "Wolf Mark"), ("Le Manoir des Haukke", "Haukke Manor"),
        .. pairs,
    ]));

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
        var phrases = Make(("Raids", "Instanced Raids"), ("Duties", "Raids"), (Loc.Get(Language.French, Text.Owned), "wrong"));
        Assert.Equal("Raids", phrases.Of("Raids"));
        var label = Loc.Get(Language.French, Text.Owned);
        Assert.Equal((label, $"{label} : Middle La Noscea"), (phrases.Of(label), phrases.Of($"{label} : Noscea centrale"))); // R-1491
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void The_first_of_two_same_names_wins() => Assert.Equal("The Peaks", Make(("Les Pics", "The Peaks"), ("Les Pics", "Peaks Gate")).Of("Les Pics"));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Empty_names_and_German_endings()
    {
        static NameLine Line(uint id, string? from, string? to) => new(new NameKey("x", id), new LanguageNames(null, from, to, null));
        var phrases = new Phrases(new NameTable(Language.French, [Line(1, null, "x"), Line(2, "a[p]", null), Line(3, "", ""), Line(4, "Loup", ""), Line(5, "wild[a] Dodo", "wilder Dodo"), Line(6, "Colporteur", "fliegend[a] Händler[p]")]), Language.German);
        Assert.Equal(("Loup", "Wilder Dodo", "Fliegend Händler"), (phrases.Of("Loup"), phrases.Of("Wild Dodo"), phrases.Of("Colporteur")));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void The_number_of_a_line_is_surer_than_its_text()
    {
        var phrases = Told(
            new NameLine(new NameKey("PlaceName", 1), English("Soldat", "Private")),
            new NameLine(new NameKey(NameKeys.Person, 5), English("soldat", "storm soldier"), true),
            new NameLine(new NameKey(NameKeys.Person, 6), English("soldat", "")),
            new NameLine(new NameKey(NameKeys.Quest, 7), English("\uE0BE Soldat", "The Soldier")),
            new NameLine(new NameKey(NameKeys.Item, 5), English("Soldat", "Toy Soldier")),
            new NameLine(new NameKey(NameKeys.Zone, 9), English("Soldat", "Soldier Field")));
        string Value(QuestInfoRow row) => phrases.Row(row with { Value = "Soldat" }).Value;
        var row = new QuestInfoRow("Rien");
        QuestInfoRow Of(uint id) => row with { Inside = new InfoTarget(InfoKind.Merchant, id) };
        Assert.Equal(("Storm soldier", "Private", "Private"), (Value(Of(5)), Value(Of(6)), Value(Of(8)))); // 6: no name in the other language
        Assert.Equal(("The Soldier", "Toy Soldier", "Soldier Field"), (Value(row with { Quest = 7 }), Value(row with { ItemId = 5 }), Value(row with { Place = new QuestPlace(null, "Soldat", 0, 0, 0, 9, 1) })));
        Assert.Equal("Rien", phrases.Row(row with { Quest = 7 }).Label); // the number is that of another text of the line
        Assert.Equal("Storm soldier", phrases.Title(new InfoTarget(InfoKind.Merchant, 5), "Soldat"));
        Assert.Equal(("Storm soldier", "Private"), (phrases.Rows([new QuestInfoRow("Soldat")], new InfoTarget(InfoKind.Merchant, 5))[0].Label, phrases.Rows([new QuestInfoRow("Soldat")])[0].Label));
        Assert.Equal("Toy Soldier", phrases.Line(CollectibleKind.Weapon, 5, "Soldat"));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void What_someone_does_is_told_by_their_number()
    {
        NameLine Work(uint id, string english) => new(new NameKey(NameKeys.Person, id, 1), English("Tenancière", english), true);
        var phrases = Told(Work(1, "Carline Canopy Proprietress"), Work(2, "Quicksand Proprietress"));
        string Of(uint id) => phrases.Row(new QuestInfoRow("Tenancière") { Inside = new InfoTarget(InfoKind.Merchant, id) }).Label;
        Assert.Equal(("Carline Canopy Proprietress", "Quicksand Proprietress"), (Of(1), Of(2)));
        Assert.Equal("Quicksand Proprietress", phrases.Title(new InfoTarget(InfoKind.Merchant, 2), "Tenancière"));
    }

    [Theory]
    [Trait("Category", "Adversarial")]
    [InlineData("mechanisch[a] Dullahan", 0, "mechanischer Dullahan")]
    [InlineData("klein[a] Leanan", 1, "kleine Leanan")]
    [InlineData("artistisch[a] Gürteltier", 2, "artistisches Gürteltier")]
    [InlineData("alt[a] X", 9, "alt X")]
    [InlineData(null, 0, "")]
    public void German_adjectives_have_their_ending(string? text, int gender, string expected) => Assert.Equal(expected, NameTable.German(text!, gender));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void The_name_of_someone_hides_nothing()
        => Assert.Equal("Wildwood", Told([.. Named(("Sylvestre", "Wildwood")), new(new NameKey(NameKeys.Person, 1), English("Quelqu'un", "Sylvestre"), true), new(new NameKey(NameKeys.Person, 2), English("Sylvestre", "Other"), true)]).Of("Sylvestre"));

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

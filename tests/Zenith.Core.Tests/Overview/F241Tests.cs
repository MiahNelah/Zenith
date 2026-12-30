using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Search;
using Zenith.Core.Sources;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F241")]
public sealed class F241Tests
{
    private static readonly InfoTarget Ifrit = new(InfoKind.Duty, 9, CollectibleKind.Trial);

    private static SearchTab Tab(CollectibleKind kind, params (uint Id, string Name, uint Item, string? Source)[] lines)
        => new(Sections.Of(kind), kind, [.. lines.Select(l => new SearchLine(l.Id, l.Name, l.Item, l.Source is null ? [] : [new SetSource("Trial", l.Source)]))]);

    private static readonly SearchTab[] Tabs =
    [
        Tab(CollectibleKind.Mount, (1, "Griffon", 101, null), (2, "Étalon du brasier", 102, "Le Bûcher d'Ifrit"), (3, "Éclat", 103, null)),
        Tab(CollectibleKind.Trial, (9, "Le Bûcher d'Ifrit", 0, null)),
        Tab(CollectibleKind.Material, (201, "Griffe d'Ifrit", 201, null), (202, "Une griffe", 202, null), (203, "Griffe", 203, null), (204, "Agriffe", 204, null)),
    ];

    private static OriginIndex Index() => OriginIndex.Build([101, 103, 204], i => i switch
    {
        101 => [new Origin(OriginKind.Exchange, "3x Mémoquartz") { Paid = [new PriceTag(28, "Mémoquartz", 1, "3")], Second = "Rowena", Third = "Mor Dhona", Seller = new InfoTarget(InfoKind.Merchant, 7) }],
        103 => [new Origin(OriginKind.Duty, "Le Bûcher d'Ifrit") { Inside = Ifrit }],
        _ => [new Origin(OriginKind.Craft, "Forgeron") { Second = "50" }],
    }, TestContext.Current.CancellationToken);

    private static IReadOnlyList<SearchGroup> Find(string text, OtherNames? others = null, OriginIndex? index = null)
        => GlobalSearch.Find(Tabs, text, others ?? OtherNames.None, index, TestContext.Current.CancellationToken);

    private static uint[] Ids(IReadOnlyList<SearchGroup> groups, CollectibleKind kind, bool related = false)
        => [.. groups.Where(g => g.Section == Sections.Of(kind) && g.Related == related).SelectMany(g => g.Hits).Select(h => h.Id)];

    [Theory]
    [Trait("Spec", "R-2311")]
    [InlineData("", false)]
    [InlineData(" a ", false)]
    [InlineData("ab", true)]
    [InlineData("馬", true)]
    [InlineData(null, false)]
    public void A_search_needs_two_letters_or_one_word(string? text, bool enough)
    {
        Assert.Equal(enough, GlobalSearch.IsEnough(text));
        Assert.Equal(enough, GlobalSearch.Find([Tab(CollectibleKind.Mount, (1, "abc 馬", 0, null))], text, OtherNames.None, null, TestContext.Current.CancellationToken).Count > 0 );
    }

    [Theory]
    [InlineData("102", 2u)]
    [InlineData(" #102 ", 2u)]
    [InlineData("10", 0u)] // the whole number
    [InlineData("-102", 0u)]
    [InlineData("99999999999", 0u)]
    [Trait("Spec", "R-2324")]
    public void An_item_is_found_by_its_number(string text, uint expected)
        => Assert.Equal(expected == 0 ? [] : [expected], Ids(Find(text), CollectibleKind.Mount));

    [Fact]
    [Trait("Spec", "R-2324")]
    public void The_number_of_an_item_comes_before_the_names_that_have_it()
        => Assert.Equal([8u, 7], Ids(GlobalSearch.Find([Tab(CollectibleKind.Mount, (7, "24", 1, null), (8, "Zu", 24, null), (24, "Autre", 0, null))], "24", OtherNames.None, null, TestContext.Current.CancellationToken), CollectibleKind.Mount));

    [Fact]
    [Trait("Spec", "R-2312")]
    public void The_very_name_comes_first_then_the_start_then_a_word()
        => Assert.Equal([203u, 201, 202, 204], Ids(Find("GRIFFE"), CollectibleKind.Material));

    [Fact]
    [Trait("Spec", "R-2313")]
    public void What_comes_from_a_duty_a_seller_a_zone_or_a_currency_is_found()
    {
        Assert.Equal([2u, 3], Ids(Find("bucher", index: Index()), CollectibleKind.Mount, true));
        foreach (var text in (string[])["rowena", "mor dhona", "memoquartz"])
        {
            Assert.Equal([1u], Ids(Find(text, index: Index()), CollectibleKind.Mount, true));
        }

        Assert.Empty(Find("forgeron", index: Index())); // too many recipes to tell anything
        Assert.Equal([2u], Ids(Find("bucher"), CollectibleKind.Mount, true)); // while the origins are being read
    }

    [Fact]
    [Trait("Spec", "R-2313")]
    public void A_line_found_by_its_name_is_not_told_again()
    {
        var tab = Tab(CollectibleKind.Mount, (1, "Ifrit", 0, "Le Bûcher d'Ifrit"));
        Assert.False(Assert.Single(GlobalSearch.Find([tab], "ifrit", OtherNames.None, null, TestContext.Current.CancellationToken)).Related);
    }

    [Fact]
    [Trait("Spec", "R-2315")]
    public void Another_language_finds_a_name_and_what_comes_from_it()
    {
        var others = new OtherNames(i => i == 201 ? ["Ifrit's Claw"] : [], k => k == new NameKey(NameKeys.Duty, 9) ? ["The Bowl of Embers"] : [])
            .With((kind, id) => (kind, id) switch { (CollectibleKind.Trial, 9) => "The Bowl of Embers", (CollectibleKind.Mount, 1) => "Gryphon", _ => null });
        Assert.Equal([1u], Ids(Find("gryphon", others), CollectibleKind.Mount));
        var found = Find("bowl of embers", others, Index());
        Assert.Equal([9u], Ids(found, CollectibleKind.Trial));
        Assert.Equal([2u, 3], Ids(found, CollectibleKind.Mount, true)); // told by the tab, then by the index
        Assert.Empty(Find("bowl of embers", index: Index()));
    }

    [Fact]
    [Trait("Spec", "R-2310")]
    public void Names_come_before_origins_and_hidden_tabs_last()
    {
        static SearchGroup Group(string section, bool related, int rank) => new(section, related, [new SearchHit(1, rank, [])]);
        var arranged = GlobalSearch.Arrange(
            [Group("A", false, 3), Group("B", false, 0), Group("C", false, 0), Group("A", true, 0), Group("C", true, 0)], ["A", "B", "C"], s => s == "C");
        Assert.Equal(["B", "A", "A~", "C", "C~"], arranged.Select(g => g.Key));
    }

    [Fact]
    [Trait("Spec", "R-2314")]
    public void A_group_shows_a_few_lines_until_it_is_opened()
    {
        Assert.Equal(5, GlobalSearch.Shown(7, false, false));
        Assert.Equal(6, GlobalSearch.Shown(6, false, false));
        Assert.Equal(7, GlobalSearch.Shown(7, true, false));
        Assert.Equal(7, GlobalSearch.Shown(7, false, true));
    }
}

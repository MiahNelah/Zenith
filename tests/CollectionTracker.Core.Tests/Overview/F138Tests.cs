using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F138")]
[Trait("Spec", "R-1350")]
public sealed class F138Tests
{
    [Fact]
    public void Numbers_are_in_the_order_of_their_value()
    {
        var facet = FacetBuilder.Numbers("hp", Text.MinionHp, [(1, 455), (2, 90), (3, 455)]);
        Assert.Equal(["90", "455"], facet.Options.Select(o => o.Label));
        Assert.True(facet.Narrow);
        Assert.False(facet.FilterOnly); // it groups too
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Zero_is_no_value() => Assert.Empty(FacetBuilder.Numbers("hp", Text.MinionHp, [(1, 0)]).Of(1));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void The_same_name_is_one_option_and_an_empty_one_is_none()
    {
        var facet = FacetBuilder.Names("a", Text.BeastTrick, [(1, "Zèle"), (2, " Aile "), (3, "Zèle"), (4, " "), (5, null)]);
        Assert.Equal(["Aile", "Zèle"], facet.Options.Select(o => o.Label));
        Assert.Equal(facet.Of(1), facet.Of(3));
        Assert.Empty(facet.Of(4));
        Assert.Empty(facet.Of(5));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_line_with_several_answers_matches_each()
    {
        var facet = FacetBuilder.Several("s", Text.StrongAgainst, ["A", "B", "C"], [(1, [0, 2]), (2, [])]);
        bool Kept(uint id, string key) => Facets.Matches([facet], new Dictionary<string, string> { ["s"] = key }, id);
        Assert.Equal([true, false, true], new[] { "0", "1", "2" }.Select(k => Kept(1, k)));
        Assert.False(Kept(2, "0"));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_line_told_twice_does_not_break() => Assert.Single(FacetBuilder.Several("s", Text.StrongAgainst, ["A"], [(1, [0]), (1, [0])]).Values);

    [Fact]
    [Trait("Spec", "R-1352")]
    public void The_pictures_of_a_facet_go_to_its_column()
    {
        var pictures = new Dictionary<uint, CellPicture> { [1] = new(405, 44935) };
        var facet = FacetBuilder.Names("a", Text.BeastTrick, [(1, "Griffure")]) with { Shown = true, Pictures = pictures };
        ListColumn Column(Facet of) => Assert.Single(ColumnChoices.Optional(CollectibleKind.Beast, [], new OptionalFacts([of], _ => null, _ => null, _ => null, System.Globalization.CultureInfo.InvariantCulture), [1])).Column;
        Assert.Same(pictures, Column(facet).Pictures);
        Assert.False(Column(facet).Optional);
        Assert.Null(Column(facet with { Pictures = null, Shown = false }).Pictures);
        Assert.True(Column(facet with { Shown = false }).Optional);
    }

    [Theory]
    [InlineData("bclass", Language.French, "Par classe")]
    [InlineData("vhp", Language.French, "Par PV")]
    [InlineData("bclass", Language.German, "Nach Gattung")]
    [InlineData("", Language.French, "Aucun")]
    [InlineData("type", Language.French, "Par type")]
    [InlineData("unknown", Language.French, "Aucun")]
    [Trait("Spec", "R-1353")]
    [Trait("Category", "Adversarial")]
    public void Only_no_grouping_is_called_none(string grouping, Language language, string expected)
    {
        Facet[] facets = [FacetBuilder.Names("bclass", Text.BeastClass, []), FacetBuilder.Numbers("vhp", Text.MinionHp, []), FacetBuilder.Names("type", Text.FacetType, [])];
        Assert.Equal(expected, Groupings.Name(grouping, false, facets, language));
    }

    [Theory]
    [InlineData(CollectibleKind.Beast, "")]
    [InlineData(CollectibleKind.TripleTriadCard, "")]
    [InlineData(CollectibleKind.Achievement, "ColumnCondition")]
    [InlineData(CollectibleKind.Mount, "ColumnSource,ColumnDetail")]
    [Trait("Spec", "R-1355")]
    [Trait("Category", "Adversarial")]
    public void What_tells_little_is_hidden_until_asked_for(CollectibleKind kind, string shown)
    {
        static string Ids(IEnumerable<ListCell> cells) => string.Join(',', cells.Select(c => c.Column.Id));
        var own = RowCells.Of(kind);
        Assert.Equal(shown, Ids(ColumnChoices.Chosen(own, null)));
        Assert.Equal(Ids(own), Ids(ColumnChoices.Chosen(own, own.ToDictionary(c => c.Column.Id, _ => true)))); // still offered
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void No_line_no_option() => Assert.Empty(FacetBuilder.Names("a", Text.BeastTrick, []).Options);
}

using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F54Data
{
    public const uint Gridania = 65575;
    public const uint Limsa = 65643;

    public static QuestRow Named(uint id, string name, params uint[] previous) => F52Data.Quest(id, previous) with { Name = name };

    /// <summary>Two cities, "visit" twice in the first and once in the second, then one story.</summary>
    public static QuestCatalog Cities() => Quests.Build(
    [
        Named(Gridania, "Gridania"), Named(Limsa, "Limsa"),
        Named(11, "Visite", Gridania), Named(12, "Visite", Gridania), Named(13, "Visite", Limsa),
        Named(21, "Bannock", 11, 12) with { AnyPrevious = true }, Named(22, "Vergers", 13),
        Named(31, "Suite", 21, 22) with { AnyPrevious = true },
    ], [], Language.French);

    public static ItemRow Row(uint id, RowStatus status) => new(id, 1, $"r{id}", status, "", "");
}

[Trait("Feature", "F54")]
public sealed class F54Tests
{
    [Fact]
    [Trait("Spec", "R-580")]
    public void One_line_for_the_variants()
    {
        var c = F54Data.Cities();
        Assert.Single(c.Rows, r => r.Name == "Visite");
        Assert.Equal([11u, 12u, 13u], c.Variants[11].Order());
        Assert.True(c.Done(11, F52Data.Done(13)));
        Assert.Contains(11u, c.Available(F52Data.Progress([F54Data.Limsa])));
        Assert.DoesNotContain(11u, c.Available(F52Data.Progress([F54Data.Limsa, 13])));
    }

    [Property]
    [Trait("Spec", "I-580")]
    public bool Merging_loses_nothing(byte[] names)
    {
        var rows = (names ?? []).Select((n, i) => F54Data.Named((uint)i + 1, $"q{n % 5}")).ToList();
        var c = Quests.Build(rows, [], Language.French);
        return c.Variants.Values.SelectMany(v => v).Order().SequenceEqual(rows.Select(r => r.Id)) && c.Rows.Count == rows.Select(r => r.Name).Distinct().Count();
    }

    [Fact]
    [Trait("Spec", "R-581")]
    public void The_other_city_is_impossible()
    {
        var c = F54Data.Cities();
        var done = F52Data.Done(F54Data.Gridania);
        Assert.Equal([11u, 21u, 31u, F54Data.Gridania], c.Rows.Select(r => r.Id).Where(id => c.Possible(id, done)).Order());
        Assert.False(c.Counted(22, done));
        Assert.True(c.Counted(21, done));
        Assert.All(c.Rows, r => Assert.True(c.Possible(r.Id, F52Data.Done())));
    }

    [Fact]
    [Trait("Spec", "R-582")]
    public void The_path_goes_through_what_is_possible()
    {
        var c = F54Data.Cities();
        var done = F52Data.Done(F54Data.Limsa);
        bool Done(uint id) => c.Done(id, done);
        var view = Quests.Chain(c.Graph, 31, Done, null, Language.French, id => c.Possible(id, done))!;
        Assert.Contains(22u, view.Rows.Select(r => r.Id));
        var needs = Quests.Needs(c.Graph, 31, Done, null, Language.French, id => c.Possible(id, done));
        Assert.Equal(2, needs.Remaining);
        Assert.True(needs.Possible);
        Assert.False(Quests.Needs(c.Graph, 21, Done, null, Language.French, id => c.Possible(id, done)).Possible);
    }

    [Theory]
    [InlineData(0u, 1u, false, false, QuestType.Main)]
    [InlineData(1u, 13u, false, false, QuestType.Main)]
    [InlineData(2u, 16u, true, false, QuestType.Chronicles)]
    [InlineData(3u, 59u, true, false, QuestType.Unlock)]
    [InlineData(3u, 59u, false, false, QuestType.Side)]
    [InlineData(5u, 32u, true, false, QuestType.Tribal)]
    [InlineData(6u, 86u, true, false, QuestType.Job)]
    [InlineData(7u, 96u, true, false, QuestType.Company)]
    [InlineData(7u, 97u, false, false, QuestType.Event)]
    [InlineData(3u, 59u, true, true, QuestType.Event)]
    [Trait("Spec", "R-583")]
    public void Types(uint section, uint category, bool blue, bool happening, QuestType expected)
        => Assert.Equal(expected, Quests.TypeOf(F52Data.Quest(1) with { Section = section, Category = category, Unlocks = blue, Event = happening }));

    [Fact]
    [Trait("Spec", "R-583")]
    public void Filter_and_grouping_by_type()
    {
        var facet = Quests.Build([F52Data.Side(2), F52Data.Quest(1)], [], Language.French).Facets.Single(f => f.Id == FacetBuilder.TypeFacet);
        Assert.Equal(["Épopée", "Quêtes annexes"], facet.Options.Select(o => o.Label));
        Assert.False(facet.GroupOnly);
    }

    [Theory]
    [InlineData(RowStatus.Owned, RowStatus.Owned, RowStatus.Owned)]
    [InlineData(RowStatus.Owned, RowStatus.Available, RowStatus.Available)]
    [InlineData(RowStatus.Missing, RowStatus.Available, RowStatus.Available)]
    [InlineData(RowStatus.Owned, RowStatus.Missing, RowStatus.Missing)]
    [InlineData(RowStatus.Unknown, RowStatus.Unknown, RowStatus.Unknown)]
    [Trait("Spec", "R-584")]
    public void Colour_of_a_group(RowStatus a, RowStatus b, RowStatus expected)
        => Assert.Equal(expected, GroupFolds.State([F54Data.Row(1, a), F54Data.Row(2, b)], null));
}

[Trait("Feature", "F54")]
[Trait("Category", "Adversarial")]
public sealed class F54AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-580")]
    public void Same_name_in_another_genre_stays_apart()
        => Assert.Equal(2, Quests.Build([F54Data.Named(1, "Suite"), F52Data.Side(2) with { Name = "Suite" }], [], Language.French).Rows.Count);

    [Fact]
    [Trait("Spec", "R-580")]
    public void Two_same_names_that_follow_each_other_are_two_quests()
    {
        var c = Quests.Build([F54Data.Named(1, "Partie"), F54Data.Named(2, "Partie", 1)], [], Language.French);
        Assert.Equal(2, c.Rows.Count);
        Assert.Contains(2u, c.Available(F52Data.Progress([1])));
        Assert.True(c.Possible(2, F52Data.Done(1)));
    }

    [Fact]
    [Trait("Spec", "R-581")]
    public void The_path_of_the_other_class_start_is_impossible()
    {
        // 1: the starting class; 2: the same quest when joining later, after 9, then 3 only for those.
        var c = Quests.Build([F54Data.Named(1, "Voie"), F54Data.Named(9, "Guilde"), F54Data.Named(2, "Voie", 9), F54Data.Named(3, "Arc", 2), F54Data.Named(4, "Regard", 1, 3) with { AnyPrevious = true }], [], Language.French);
        Assert.False(c.Possible(3, F52Data.Done(1)));
        Assert.True(c.Possible(3, F52Data.Done(9, 2)));
        Assert.True(c.Possible(4, F52Data.Done(1)));
        Assert.Contains(4u, c.Available(F52Data.Progress([1])));
        Assert.Contains(3u, c.Available(F52Data.Progress([9, 2])));
    }

    [Fact]
    [Trait("Spec", "R-581")]
    public void What_is_done_is_never_impossible()
    {
        var c = F54Data.Cities();
        Assert.All(c.Rows, r => Assert.True(c.Possible(r.Id, _ => true)));
    }

    [Fact]
    [Trait("Spec", "R-582")]
    public void Another_company_is_not_counted_unless_done()
    {
        var c = Quests.Build([F54Data.Named(1, "Val d'Aurum") with { Company = 2 }], [], Language.French);
        Assert.False(c.Counted(1, F52Data.Done(), 1));
        Assert.True(c.Counted(1, F52Data.Done(1), 1));
        Assert.True(c.Counted(1, F52Data.Done(), 2));
        Assert.True(c.Counted(1, F52Data.Done(), 0));
        Assert.True(c.Possible(1, F52Data.Done()));
    }

    [Fact]
    [Trait("Spec", "R-584")]
    public void What_does_not_count_does_not_hold_back_the_green()
    {
        ItemRow[] rows = [F54Data.Row(1, RowStatus.Owned), F54Data.Row(2, RowStatus.Available)];
        Assert.Equal(RowStatus.Owned, GroupFolds.State(rows, id => id == 1));
        Assert.Equal(RowStatus.Available, GroupFolds.State(rows, _ => false));
        Assert.Equal(RowStatus.Unknown, GroupFolds.State([], null));
    }

    [Fact]
    [Trait("Spec", "R-584")]
    public void A_filter_does_not_change_the_colour()
    {
        var header = F54Data.Row(0, RowStatus.Unknown) with { Name = "Noscea (2)", IsHeader = true };
        var states = GroupFolds.States([header, F54Data.Row(1, RowStatus.Owned), F54Data.Row(2, RowStatus.Missing)], null);
        var shown = GroupFolds.Apply([header with { Name = "Noscea (1)" }, F54Data.Row(1, RowStatus.Owned)], new HashSet<string>(), false, false, null, states);
        Assert.Equal((RowStatus.Missing, "+ Noscea (1)"), (shown[0].Status, shown[0].Name));
    }

    [Fact]
    [Trait("Spec", "R-564")]
    public void The_header_counts_only_what_counts()
    {
        var header = F54Data.Row(0, RowStatus.Unknown) with { Name = "Noscea (3)", IsHeader = true };
        ItemRow[] rows = [header, F54Data.Row(1, RowStatus.Owned), F54Data.Row(2, RowStatus.Missing), F54Data.Row(3, RowStatus.Missing)];
        Assert.Equal("+ Noscea (1 / 2)", GroupFolds.Apply(rows, new HashSet<string>(), false, true, id => id != 3)[0].Name);
    }
}

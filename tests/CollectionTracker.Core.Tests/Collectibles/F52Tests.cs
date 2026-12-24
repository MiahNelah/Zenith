using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F52Data
{
    public static QuestRow Quest(uint id, params uint[] previous) => new(id, $"quête {id}", 61411, (int)id, 1, 0)
    {
        Previous = previous, Section = 1, SectionKey = "Main Scenario", SectionName = "Épopée", Category = 1, CategoryName = "Chroniques", Genre = 1, GenreName = "Septième ère",
    };

    public static QuestRow Side(uint id, params uint[] previous) => Quest(id, previous) with { Section = 3, SectionKey = "Sidequests", Category = 9, CategoryName = "Noscea", Genre = 90, GenreName = "La Noscea" };

    /// <summary>1 → 2 → … → n.</summary>
    public static QuestGraph Line(uint n) => new(Enumerable.Range(1, (int)n).Select(i => i == 1 ? Quest(1) : Quest((uint)i, (uint)i - 1)));

    public static Func<uint, bool> Done(params uint[] ids) => ids.Contains;

    public static QuestProgress Progress(uint[] done, int level = 100, uint company = 0, params uint[] instances)
        => new(done.Contains, _ => level, company, instances.Contains);

    public static uint[] Ids(QuestGraph g, uint id, Func<uint, bool>? done = null) => [.. Quests.Chain(g, id, done ?? Done(), null, Language.French)!.Rows.Select(r => r.Id)];
}

[Trait("Feature", "F52")]
public sealed class F52Tests
{
    [Fact]
    [Trait("Spec", "R-560")]
    public void The_tab_follows_the_journal()
    {
        var c = Quests.Build([F52Data.Side(5), F52Data.Quest(2, 1), F52Data.Quest(1), F52Data.Quest(9) with { SectionKey = null }], [], Language.French);
        Assert.Equal([1u, 2u, 5u], c.Rows.OrderBy(r => r.Order).Select(r => r.Id));
        Assert.Equal("Septième ère, Niv. 1", c.Sources.For(1).Single().Label);
        Assert.Equal(["Chroniques", "Noscea"], c.Facets.Single(f => f.Id == Quests.JournalFacet).Options.Select(o => o.Label));
        Assert.Contains(9u, c.Graph.Rows.Keys);
        Assert.Equal(22, (int)CollectibleKind.Quest);
        Assert.Equal("Quest", Sections.DefaultOrder[Sections.DefaultOrder.ToList().IndexOf("Leve") + 1]);
    }

    [Fact]
    [Trait("Spec", "R-562")]
    public void A_quest_is_available_once_its_requirements_are_done()
    {
        var g = F52Data.Line(3);
        Assert.Equal([1u], Quests.Available(g, F52Data.Progress([])));
        Assert.Equal([3u], Quests.Available(g, F52Data.Progress([1, 2])));
        Assert.Empty(Quests.Available(g, F52Data.Progress([1, 2, 3])));
    }

    [Fact]
    [Trait("Spec", "R-561")]
    public void All_or_one_requirement()
    {
        var all = new QuestGraph([F52Data.Quest(1), F52Data.Quest(2), F52Data.Quest(3, 1, 2)]);
        var any = new QuestGraph([F52Data.Quest(1), F52Data.Quest(2), F52Data.Quest(3, 1, 2) with { AnyPrevious = true }]);
        Assert.DoesNotContain(3u, Quests.Available(all, F52Data.Progress([1])));
        Assert.Contains(3u, Quests.Available(any, F52Data.Progress([1])));
    }

    [Theory]
    [InlineData(5u, new uint[] { 3, 4, 5, 6, 7 })]
    [InlineData(9u, new uint[] { 5, 6, 7, 8, 9 })]
    [InlineData(8u, new uint[] { 5, 6, 7, 8, 9 })]
    [InlineData(1u, new uint[] { 1, 2, 3, 4, 5 })]
    [InlineData(2u, new uint[] { 1, 2, 3, 4, 5 })]
    [Trait("Spec", "R-565")]
    public void Five_quests_around_the_chosen_one(uint id, uint[] expected)
    {
        Assert.Equal(expected, F52Data.Ids(F52Data.Line(9), id));
        Assert.Equal(id, Quests.Chain(F52Data.Line(9), id, null, null, Language.French)!.Rows.Single(r => r.Current).Id);
    }

    [Property]
    [Trait("Spec", "I-560")]
    public bool The_window_is_full_when_the_chain_is_long_enough(byte before, byte after)
    {
        var (b, a) = Quests.Slide(before, after);
        return b >= 0 && a >= 0 && b <= before && a <= after && b + a + 1 == Math.Min(Quests.Window, before + after + 1)
               && (before < 2 || b >= 2) && (after < 2 || a >= 2);
    }

    [Fact]
    [Trait("Spec", "R-566")]
    public void The_same_story_is_followed_and_the_others_are_counted()
    {
        var g = new QuestGraph([F52Data.Side(1), F52Data.Quest(2), F52Data.Quest(3, 1, 2), F52Data.Side(4, 3), F52Data.Side(5, 4), F52Data.Quest(6, 3)]);
        Assert.Equal([2u, 3u, 6u], F52Data.Ids(g, 3));
        var row = Quests.Chain(g, 3, F52Data.Done(), null, Language.French)!.Rows[1];
        Assert.Equal("Septième ère, Niv. 1, Autres prérequis : 1, Autres suites : 1", row.Detail);
        Assert.Contains("Quête 1", row.Tooltip, StringComparison.Ordinal);
        Assert.Contains("Quête 4", row.Tooltip, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Spec", "R-567")]
    public void What_is_left_before_a_quest()
    {
        QuestNeeds Of(uint id) => Quests.Needs(F52Data.Line(9), id, F52Data.Done(1, 2, 3), null, Language.French);
        var needs = Of(8);
        Assert.Equal(4, needs.Remaining);
        Assert.Equal([4u, 5u, 6u, 7u], needs.Way.Select(w => w.Id));
        Assert.Equal(7u, Assert.Single(needs.Direct).Id);
        Assert.Equal((0, 3u), (Of(4).Remaining, Assert.Single(Of(4).Way).Id)); // done, still shown
        Assert.Equal((0, 2u), (Of(3).Remaining, Assert.Single(Of(3).Way).Id));
    }

    [Fact]
    [Trait("Spec", "R-564")]
    public void Events_and_repeatable_quests_are_not_counted()
    {
        var g = new QuestGraph([F52Data.Quest(1), F52Data.Quest(2) with { Event = true }, F52Data.Quest(3) with { Repeatable = true }, F52Data.Quest(4) with { Locks = [1] }]);
        Assert.Equal([1u, 4u], g.Rows.Keys.Where(id => Quests.Counted(g, id, null)));
        Assert.Equal([1u], g.Rows.Keys.Where(id => Quests.Counted(g, id, F52Data.Done(1))));
    }

    [Fact]
    [Trait("Spec", "R-568")]
    public void Groups_open_on_demand()
    {
        ItemRow[] rows = [Header("Bahamut (ARR) (2)"), Row(1, RowStatus.Owned), Row(2), Header("Noscea (1)"), Row(3)];
        Assert.Equal(["+ Bahamut (ARR) (1 / 2)", "- Noscea (0 / 1)", "r3"], GroupFolds.Apply(rows, new HashSet<string> { "Noscea" }, false, true).Select(r => r.Name));
        Assert.Equal(5, GroupFolds.Apply(rows, new HashSet<string>(), true, false).Count);
        Assert.All(GroupFolds.Apply(rows, new HashSet<string>(), false, true), h => Assert.Contains(GroupFolds.Key(h), new[] { "Bahamut (ARR)", "Noscea" }));

        static ItemRow Header(string name) => new(0, 0, name, RowStatus.Unknown, "", "") { IsHeader = true };
        static ItemRow Row(uint id, RowStatus status = RowStatus.Missing) => new(id, 1, $"r{id}", status, "", "");
    }

    [Fact]
    [Trait("Spec", "R-562")]
    public void States_and_menu()
    {
        Assert.Equal(["Tous", "Verrouillée", "Disponible", "Terminée"], F50Data.States(CollectibleKind.Quest));
        Assert.Equal(Text.QuestAvailable, DisplayRows.StatusLabel(CollectibleKind.Quest, RowStatus.Available));
        Assert.Equal([ItemAction.Chain, ItemAction.CopyName], ItemMenus.KindActions(CollectibleKind.Quest, RowStatus.Missing));
        Assert.Equal("Par catégorie du journal", Loc.Get(Language.French, Groupings.Label(Quests.JournalFacet, false)));
    }
}

[Trait("Feature", "F52")]
[Trait("Category", "Adversarial")]
public sealed class F52AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-565")]
    public void A_loop_in_the_data_does_not_hang()
    {
        var g = new QuestGraph([F52Data.Quest(1, 3), F52Data.Quest(2, 1), F52Data.Quest(3, 2), F52Data.Quest(4, 4)]);
        Assert.Equal(3, F52Data.Ids(g, 2).Distinct().Count());
        Assert.Equal(2, g.Remaining(2, F52Data.Done()).Count);
        Assert.Equal(2, Quests.Needs(g, 2, F52Data.Done(), null, Language.French).Way.Count);
        Assert.Equal([4u], F52Data.Ids(g, 4));
    }

    [Fact]
    [Trait("Spec", "R-567")]
    public void A_very_long_chain_is_fine()
    {
        var g = F52Data.Line(20000);
        Assert.Equal(19999, g.Remaining(20000, F52Data.Done()).Count);
        Assert.Equal(Enumerable.Range(1, 19999), Quests.Needs(g, 20000, F52Data.Done(), null, Language.French).Way.Select(w => (int)w.Id));
    }

    [Fact]
    [Trait("Spec", "R-561")]
    public void Unknown_requirements_are_ignored()
    {
        var g = new QuestGraph([F52Data.Quest(2, 77, 0), F52Data.Quest(3) with { Name = " " }, F52Data.Quest(4, 3) with { AnyPrevious = true }]);
        Assert.Equal([2u, 4u], Quests.Available(g, F52Data.Progress([])).Order());
        Assert.Null(Quests.Chain(g, 77, null, null, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-562")]
    public void Every_checked_condition_blocks()
    {
        QuestRow q = F52Data.Quest(1);
        bool Free(QuestRow row, QuestProgress p) => Quests.Available(new QuestGraph([row]), p).Count == 1;
        Assert.False(Free(q with { Level = 50 }, F52Data.Progress([], 49)));
        Assert.True(Free(q with { Level = 50 }, F52Data.Progress([], 50)));
        Assert.False(Free(q with { Company = 2 }, F52Data.Progress([], company: 1)));
        Assert.True(Free(q with { Company = 2 }, F52Data.Progress([], company: 2)));
        Assert.False(Free(q with { Locks = [9] }, F52Data.Progress([9])));
        Assert.False(Free(q with { Instances = [5] }, F52Data.Progress([])));
        Assert.True(Free(q with { Instances = [5] }, F52Data.Progress([], instances: 5)));
        Assert.False(Free(q with { Event = true }, F52Data.Progress([])));
    }

    [Fact]
    [Trait("Spec", "R-566")]
    public void With_one_requirement_enough_the_done_one_is_shown()
    {
        var g = new QuestGraph([F52Data.Quest(1), F52Data.Side(2), F52Data.Quest(3, 1, 2) with { AnyPrevious = true }]);
        Assert.Equal([2u, 3u], F52Data.Ids(g, 3, F52Data.Done(2)));
        Assert.Equal([1u, 3u], F52Data.Ids(g, 3));
        Assert.Empty(g.Remaining(3, F52Data.Done(2)));
        Assert.Equal([1u], g.Remaining(3, F52Data.Done()));
    }

    [Fact]
    [Trait("Spec", "R-565")]
    public void Without_character_nothing_is_claimed()
    {
        var view = Quests.Chain(F52Data.Line(3), 2, null, null, Language.French)!;
        Assert.All(view.Rows, r => Assert.Equal((RowStatus.Unknown, null), (r.Status, r.StatusText)));
    }

    [Fact]
    [Trait("Spec", "R-563")]
    public void Unchecked_conditions_are_told()
    {
        var c = Quests.Build([F52Data.Quest(1) with { Reputation = "Sylphes", Company = 1, CompanyName = "Maelstrom", InstanceNames = ["Ifrit"] }], [], Language.French);
        Assert.Equal("Grande Compagnie : Maelstrom\nMission à terminer : Ifrit\nRéputation : Sylphes", c.Rows[0].Description);
    }

    [Fact]
    [Trait("Spec", "R-568")]
    public void Folding_nothing_or_twice_is_safe()
    {
        Assert.Empty(GroupFolds.Apply([], new HashSet<string>(), false, true));
        ItemRow[] rows = [new(0, 0, "A (1)", RowStatus.Unknown, "", "") { IsHeader = true }, new(1, 1, "r1", RowStatus.Missing, "", "")];
        var once = GroupFolds.Apply(rows, new HashSet<string> { "A" }, false, false);
        Assert.Equal(once, GroupFolds.Apply(once, new HashSet<string> { "A" }, false, false));
    }
}

using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F93")]
public sealed class F93Tests
{
    private static readonly EpicQuest[] Story =
    [
        new(1, 0, "2.0"), new(2, 0, "2.0"), new(3, 0, "2.0"), new(4, 0, "2.1"), new(5, 1, "3.0"), new(6, 1, "3.0"), new(7, 1, "3.1"),
    ];

    private static EpicView View(uint last, params uint[] available) => Epic.Build(Story, id => id <= last, available.Contains);

    [Fact]
    [Trait("Spec", "R-940")]
    public void One_step_per_patch_in_order()
    {
        var view = Epic.Build(Story.Reverse(), id => id <= 2, id => id == 3);
        Assert.Equal([new EpicStep(0, "2.0", 2, 3), new EpicStep(0, "2.1", 0, 1), new EpicStep(1, "3.0", 0, 2), new EpicStep(1, "3.1", 0, 1)], view.Steps);
        Assert.Equal((0, 2, 7, false), (view.Current, view.Done, view.Total, view.Finished));
    }

    [Fact]
    [Trait("Spec", "R-941")]
    public void A_finished_step_leads_to_the_next()
    {
        var view = View(4); // the level for the next one is missing: nothing is available
        Assert.Equal(2, view.Current);
    }

    [Fact]
    [Trait("Spec", "R-941")]
    [Trait("Category", "Adversarial")]
    public void Quests_added_since_do_not_hold_back()
    {
        var view = Epic.Build(Story, id => id is 1 or 3 or 5, id => id == 6); // 2 and 4 came later
        Assert.Equal(2, view.Current);
        Assert.Equal([3, 1, 1, 0], view.Steps.Select(s => s.Done));
    }

    [Fact]
    [Trait("Spec", "R-941")]
    public void The_end()
    {
        var view = View(7);
        Assert.True(view.Finished);
        Assert.Equal((4, 7, Epic.Ranks - 1), (view.Current, view.Done, view.Rank));
    }

    [Fact]
    [Trait("Spec", "R-941")]
    [Trait("Category", "Adversarial")]
    public void Nothing_at_all()
    {
        var view = Epic.Build([], _ => true, _ => true);
        Assert.Equal((0, 0, 0), (view.Current, view.Total, view.Rank));
        Assert.False(view.Finished);
        Assert.Empty(view.Chapters);
        Assert.Empty(Epic.Rows(view, _ => "x", _ => false, Language.French, CultureInfo.InvariantCulture));
    }

    [Property]
    [Trait("Spec", "R-941")]
    [Trait("Category", "Adversarial")]
    public bool Always_consistent(byte done, byte available)
    {
        var view = Epic.Build(Story, id => (done >> (int)id & 1) == 1, id => (available >> (int)id & 1) == 1);
        return view.Done == view.Steps.Sum(s => s.Done) && view.Total == 7 && view.Steps.All(s => s.Done >= 0 && s.Done <= s.Total)
               && view.Finished == (view.Done == view.Total)
               && view.Steps.Take(view.Current).All(s => s.Done == s.Total)
               && view.Rank is >= 0 and < Epic.Ranks;
    }

    [Fact]
    [Trait("Spec", "R-942")]
    public void One_bar_per_expansion()
    {
        Assert.Equal([new EpicChapter(0, 4, 4, ChapterState.Done), new EpicChapter(1, 1, 3, ChapterState.Current)], View(5).Chapters);
        Assert.Equal([ChapterState.Current, ChapterState.Later], View(0).Chapters.Select(c => c.State));
        Assert.Equal([ChapterState.Done, ChapterState.Done], View(7).Chapters.Select(c => c.State));
    }

    [Fact]
    [Trait("Spec", "R-942")]
    [Trait("Category", "Adversarial")]
    public void An_expansion_just_finished_leaves_the_next_one_current()
        => Assert.Equal([ChapterState.Done, ChapterState.Current], View(4).Chapters.Select(c => c.State)); // nothing done nor available there

    [Property]
    [Trait("Spec", "R-942")]
    public bool The_bars_add_up(byte done, byte available)
    {
        var view = Epic.Build(Story, id => (done >> (int)id & 1) == 1, id => (available >> (int)id & 1) == 1);
        return view.Chapters.Sum(c => c.Done) == view.Done && view.Chapters.Sum(c => c.Total) == view.Total
               && view.Chapters.Count(c => c.State == ChapterState.Current) == (view.Finished ? 0 : 1)
               && view.Chapters.All(c => c.Ratio is >= 0f and <= 1f && (c.State != ChapterState.Done || c.Done == c.Total));
    }

    private static readonly EpicQuest[] Levels = [.. Story.Select(q => q with { Level = (int)q.Id * 10 })];

    [Fact]
    [Trait("Spec", "R-946")]
    public void A_simulation_arrives_at_a_patch()
    {
        Assert.Equal([(0, "2.0"), (0, "2.1"), (1, "3.0"), (1, "3.1")], Epic.Stages(Levels.Reverse()));
        var simulated = Epic.Simulate(Levels.Reverse(), 2)!;
        Assert.Equal([1u, 2u, 3u, 4u], Levels.Select(q => q.Id).Where(simulated.Done));
        Assert.Equal([5u], Levels.Select(q => q.Id).Where(simulated.Available));
        Assert.Equal(new StoryProgress(1, 60), simulated.Story); // the end of the patch
    }

    [Theory]
    [Trait("Spec", "R-946")]
    [Trait("Category", "Adversarial")]
    [InlineData(-5, 0, 0, 30)]
    [InlineData(0, 0, 0, 30)]
    [InlineData(4, 7, 1, 70)]
    [InlineData(99, 7, 1, 70)]
    public void A_simulation_out_of_the_story(int stage, int done, int expansion, int level)
    {
        var simulated = Epic.Simulate(Levels, stage)!;
        Assert.Equal((done, new StoryProgress(expansion, level)), (Levels.Count(q => simulated.Done(q.Id)), simulated.Story));
    }

    [Fact]
    [Trait("Spec", "R-946")]
    [Trait("Category", "Adversarial")]
    public void No_simulation()
    {
        Assert.Null(Epic.Simulate(Levels, null));
        Assert.Null(Epic.Simulate([], 1));
    }

    [Property]
    [Trait("Spec", "R-946")]
    public bool The_page_shows_the_simulated_stage(byte chosen, bool counted)
    {
        var stage = chosen % 5;
        var simulated = Epic.Simulate(Levels, stage)!;
        // the available quest may be one the character does not count
        var view = Epic.Build(Levels.Where(q => counted || q.Id != 1 && q.Id != 5), simulated.Done, simulated.Available);
        return view.Current == stage && view.Finished == (stage == 4);
    }

    private static readonly SpoilerSubject Got = new(CollectibleKind.Dungeon, true, false, 0, 1);

    [Theory]
    [Trait("Spec", "R-947")]
    [InlineData(4u, true, false)] // done
    [InlineData(5u, false, false)] // available
    [InlineData(6u, false, true)]
    public void Story_quests_follow_the_simulation(uint quest, bool owned, bool locked)
    {
        var told = Epic.Simulate(Levels, 2)!.Tell(Got with { Kind = CollectibleKind.Quest }, quest);
        Assert.Equal((owned, locked), (told.Owned, told.Locked));
    }

    [Theory]
    [Trait("Spec", "R-947")]
    [Trait("Category", "Adversarial")]
    [InlineData(4u, true, false)]
    [InlineData(5u, false, true)] // its quest is not done yet
    [InlineData(6u, false, true)]
    public void A_duty_needs_its_quest_done(uint quest, bool owned, bool locked)
    {
        var told = Epic.Simulate(Levels, 2)!.Tell(Got, quest);
        Assert.Equal((owned, locked), (told.Owned, told.Locked));
    }

    [Theory]
    [Trait("Spec", "R-947")]
    [Trait("Category", "Adversarial")]
    [InlineData(1, 60, true)]
    [InlineData(2, 1, false)]
    [InlineData(null, 61, false)]
    [InlineData(null, 0, true)]
    public void What_is_beyond_is_not_obtained(int? expansion, int level, bool kept)
    {
        var subject = new SpoilerSubject(CollectibleKind.Mount, true, false, expansion, level);
        var told = Epic.Simulate(Levels, 2)!.Tell(subject, 99);
        Assert.Equal(kept ? subject : subject with { Owned = false, Locked = true }, told);
        Assert.Equal(!kept, Spoilers.Hidden(new SpoilerRules(), new StoryProgress(1, 60), told));
    }

    [Theory]
    [Trait("Spec", "R-947")]
    [Trait("Category", "Adversarial")]
    [InlineData(2, true, false)]
    [InlineData(1, true, true)]
    [InlineData(null, true, true)]
    [InlineData(2, null, null)] // no aetheryte there
    public void A_zone_beyond_is_not_visited(int? expansion, bool? visited, bool? told)
        => Assert.Equal(told, Epic.Simulate(Levels, 2)!.Visited(expansion, visited));

    [Fact]
    [Trait("Spec", "R-943")]
    public void A_rank_per_expansion()
    {
        Assert.Equal([0, 0, 1, 1, 6], new uint[] { 0, 3, 4, 6, 7 }.Select(n => View(n).Rank));
        Assert.Equal(Epic.Ranks, Enumerable.Range(0, Epic.Ranks).Select(Epic.RankLabel).Distinct().Count());
    }

    [Fact]
    [Trait("Spec", "R-943")]
    [Trait("Category", "Adversarial")]
    public void More_expansions_than_ranks()
    {
        var view = Epic.Build(Enumerable.Range(0, 10).Select(e => new EpicQuest((uint)e, e, Expansions.Patch(e))), id => id < 9, _ => false);
        Assert.Equal(Epic.Ranks - 2, view.Rank); // the last one is for the end
    }

    [Fact]
    [Trait("Spec", "R-942")]
    public void Every_expansion_then_its_steps()
    {
        var rows = Epic.Rows(View(5), e => $"E{e}", _ => false, Language.French, CultureInfo.InvariantCulture);
        Assert.Equal(["E0", "★ Patch 2.0", "★ Patch 2.1", "E1", "▶ Patch 3.0", "☆ Patch 3.1"], rows.Select(r => r.Label.Trim()));
        Assert.Equal(["4 / 4", "3 / 3", "1 / 1", "1 / 3", "1 / 2", "0 / 1"], rows.Select(r => r.Count));
    }

    [Fact]
    [Trait("Spec", "R-944")]
    [Trait("Category", "Adversarial")]
    public void A_hidden_expansion_says_nothing()
        => Assert.Equal(["E0", "▶ Patch 2.0", "☆ Patch 2.1", "???"], Epic.Rows(View(1), e => $"E{e}", e => e == 1, Language.French, CultureInfo.InvariantCulture).Select(r => r.Label.Trim()));

    private const string Known = "{\"version\":1,\"ranges\":[[10,12,20],[13,13,43],[50,60,44]]}";
    private const string Patches = "[{\"ID\":1,\"Version\":\"4.31\"},{\"ID\":2,\"Version\":\"4.4\"},{\"ID\":3,\"Version\":\"4.56\"},{\"ID\":4,\"Version\":\"7.0\"},{\"ID\":5}]";

    [Fact]
    [Trait("Spec", "R-945")]
    public void Later_quests_come_from_the_data_mining()
    {
        var made = QuestPatches.FromDatamining("{\"10\":3,\"14\":1,\"20\":2,\"21\":3,\"22\":3,\"30\":4,\"x\":4,\"31\":5,\"32\":99}", Patches, QuestPatches.Parse(Known));
        var patches = QuestPatches.Parse(made.Serialize());
        Assert.Equal(5, patches.Count); // 10-12, 13, 20, 21-22, 30
        Assert.Equal(["2.0", "4.3", "4.4", "4.5", "7.0"], new (uint, int)[] { (10, 0), (13, 2), (20, 2), (22, 2), (30, 5) }.Select(q => patches.Of(q.Item1, q.Item2)));
    }

    [Theory]
    [Trait("Spec", "R-945")]
    [Trait("Category", "Adversarial")]
    [InlineData(99, 2, "4.4")]
    [InlineData(10, 2, "4.4")]
    [InlineData(99, 0, "2.0")]
    [InlineData(99, 6, "8.0")]
    public void An_unknown_quest_belongs_to_the_last_patch_of_its_expansion(uint quest, int expansion, string patch)
        => Assert.Equal(patch, QuestPatches.Parse(Known).Of(quest, expansion));

    [Theory]
    [Trait("Spec", "R-945")]
    [Trait("Category", "Adversarial")]
    [InlineData("", "[]")]
    [InlineData("[]", "{}")]
    [InlineData("{", "[")]
    public void Broken_sources_keep_what_is_known(string quests, string patches)
        => Assert.Equal("2.0", QuestPatches.FromDatamining(quests, patches, QuestPatches.Parse(Known)).Of(11, 0));
}

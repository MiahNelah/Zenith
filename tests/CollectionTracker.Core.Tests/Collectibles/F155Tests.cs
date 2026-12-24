using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F155")]
public sealed class F155Tests
{
    private static readonly DateOnly Today = new(2026, 12, 24);

    private static QuestCatalog Of(params QuestRow[] quests) => Quests.Build(quests, [], Language.French);

    private static QuestRow Held(uint id, DateOnly? last) => F52Data.Side(id) with { Event = true, LastDay = last };

    [Fact]
    [Trait("Spec", "R-1450")]
    public void A_retired_quest_is_not_available()
    {
        var c = Of(F52Data.Side(1), F52Data.Side(2, 1) with { Retired = true }, F52Data.Side(3, 1));
        Assert.Equal([3u], c.Available(F52Data.Progress([1])));
        Assert.False(c.Possible(2, F52Data.Done(1)));
        Assert.False(c.Counted(2, F52Data.Done(1)));
    }

    [Fact]
    [Trait("Spec", "R-1450")]
    [Trait("Category", "Adversarial")]
    public void A_retired_quest_that_was_done_stays()
    {
        var c = Of(F52Data.Side(2) with { Retired = true });
        Assert.True(c.Possible(2, F52Data.Done(2)));
        Assert.True(c.Counted(2, F52Data.Done(2)));
        Assert.False(c.Counted(2, null)); // without character: it is no longer to be done
    }

    [Fact]
    [Trait("Spec", "R-1450")]
    [Trait("Category", "Adversarial")]
    public void One_version_still_in_the_game_is_enough()
    {
        var c = Of(F52Data.Side(4) with { Name = "Même nom", Retired = true }, F52Data.Side(5) with { Name = "Même nom" });
        var line = Assert.Single(c.Rows).Id;
        Assert.Equal([line], c.Available(F52Data.Progress([])));
        Assert.True(c.Possible(line, F52Data.Done()));
    }

    [Fact]
    [Trait("Spec", "R-1450")]
    [Trait("Category", "Adversarial")]
    public void A_retired_quest_blocks_nothing()
    {
        var c = Of(F52Data.Side(1) with { Retired = true }, F52Data.Side(2, 1), F52Data.Side(3, 2));
        Assert.Equal([2u], c.Available(F52Data.Progress([])));
        Assert.Equal([2u], Quests.Needs(c.Graph, 3, F52Data.Done(), null, Language.French).Way.Select(n => n.Id));
    }

    [Theory]
    [Trait("Spec", "R-1451")]
    [Trait("Category", "Adversarial")]
    [InlineData(-1, true)]
    [InlineData(0, false)] // its last day
    [InlineData(1, false)]
    [InlineData(null, false)]
    public void An_event_is_over_the_day_after_its_last_one(int? days, bool gone)
        => Assert.Equal(gone, Of(Held(7, days is { } d ? Today.AddDays(d) : null)).Gone(7, Today));

    [Fact]
    [Trait("Spec", "R-1451")]
    [Trait("Category", "Adversarial")]
    public void Only_events_end()
    {
        var c = Of(F52Data.Side(1) with { LastDay = Today.AddYears(-1) }, F52Data.Side(2));
        Assert.False(c.Gone(1, Today));
        Assert.False(c.Gone(2, Today));
        Assert.False(c.Gone(99, Today)); // unknown
    }

    [Theory]
    [Trait("Spec", "R-1451")]
    [InlineData(RowStatus.Missing, true, Text.QuestGone)]
    [InlineData(RowStatus.Missing, false, Text.QuestLocked)]
    [InlineData(RowStatus.Owned, true, Text.QuestDone)]
    public void What_is_over_is_said(RowStatus status, bool gone, Text said) => Assert.Equal(said, DisplayRows.StatusLabel(CollectibleKind.Quest, status, gone));

    [Fact]
    [Trait("Spec", "R-1451")]
    public void The_chain_and_the_requirements_say_it_too()
    {
        var graph = new QuestGraph([Held(1, Today.AddDays(-9)), Held(2, Today.AddDays(-9)) with { Previous = [1] }]);
        Assert.All(Quests.Chain(graph, 1, F52Data.Done(), null, Language.French, null, _ => true)!.Rows, r => Assert.Equal("Plus accessible", r.StatusText));
        Assert.Equal("Plus accessible", Quests.Needs(graph, 2, F52Data.Done(), null, Language.French, null, _ => true).Direct[0].StatusText);
        Assert.Equal("Terminée", Quests.Needs(graph, 2, F52Data.Done(1), null, Language.French, null, _ => true).Direct[0].StatusText);
    }

    [Property]
    [Trait("Spec", "R-1450")]
    [Trait("Category", "Adversarial")]
    public bool Nothing_retired_is_ever_available(byte[] retired, byte[] done)
    {
        var gone = (retired ?? []).Select(r => (uint)(r % 20) + 1).ToHashSet();
        var made = (done ?? []).Select(d => (uint)(d % 20) + 1).ToArray();
        var c = Of([.. Enumerable.Range(1, 20).Select(i => (i == 1 ? F52Data.Side(1) : F52Data.Side((uint)i, (uint)i - 1)) with { Retired = gone.Contains((uint)i) })]);
        return !c.Available(F52Data.Progress(made)).Overlaps(gone);
    }
}

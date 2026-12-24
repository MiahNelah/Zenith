using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F149")]
public sealed class F149Tests
{
    private static LogPage Page(uint id, int position, int log = 0, bool company = false, params LogTarget[] targets)
        => new(id, $"Gladiateur {position + 1:00}", log, position, company ? "Maelstrom" : "Gladiateur", company, targets.Length > 0 ? targets : [new(49, "coccinelle", 63036, 3, "Thanalan occidental", "Martelterre")]);

    private static readonly LogPage First = Page(10001, 0);
    private static readonly LogPage Two = Page(10012, 11, 0, false, new LogTarget(288, "cactuar nopal", 5, 3, "Thanalan central"), new LogTarget(277, "coblyn", 6, 2));

    private static LogProgress At(int rank, params (int Slot, int[] Counts)[] slain)
        => new(rank, [.. Enumerable.Range(0, 10).Select(i => (IReadOnlyList<int>)(slain.FirstOrDefault(s => s.Slot == i).Counts ?? [0, 0, 0, 0]))]);

    private static bool Done(LogPage page, LogProgress progress) => HuntingLogs.Done(HuntingLogs.Build([page]), new Dictionary<int, LogProgress> { [page.Log] = progress }).Contains(page.Id);

    [Fact]
    [Trait("Spec", "R-1415")]
    public void A_line_for_each_page()
    {
        var catalog = HuntingLogs.Build([Two, First, First, Page(5, 1) with { Targets = [] }, Page(6, 1) with { Name = " " }]);
        Assert.Equal([10001u, 10012u], catalog.Rows.Select(r => r.Id));
        Assert.Equal(("Gladiateur", "Thanalan occidental"), (catalog.Sources.For(10001)[0].Category, catalog.Sources.For(10001)[0].Label));
        Assert.Equal(["1"], catalog.Facets.Single(f => f.Id == HuntingLogs.RankFacet).Of(10001));
        Assert.Equal(["2"], catalog.Facets.Single(f => f.Id == HuntingLogs.RankFacet).Of(10012));
    }

    [Fact]
    [Trait("Spec", "R-1416")]
    public void A_passed_rank_is_done_whatever_its_counts()
    {
        Assert.True(Done(First, At(1)));
        Assert.True(Done(Two, At(5))); // the log is over
        Assert.False(Done(Two, At(0, (1, [3, 2, 0, 0])))); // the counts are those of the first rank
    }

    [Fact]
    [Trait("Spec", "R-1416")]
    [Trait("Category", "Adversarial")]
    public void Every_target_must_have_its_count()
    {
        Assert.False(Done(Two, At(1, (1, [3, 1, 0, 0]))));
        Assert.True(Done(Two, At(1, (1, [3, 2, 0, 0]))));
        Assert.False(Done(Two, At(1, (0, [3, 2, 0, 0])))); // another page
    }

    [Theory]
    [Trait("Spec", "R-1416")]
    [Trait("Category", "Adversarial")]
    [InlineData(-1)]
    [InlineData(6)]
    [InlineData(int.MaxValue)]
    public void An_impossible_rank_says_nothing(int rank)
    {
        Assert.False(Done(First, At(rank)));
        Assert.Null(HuntingLogs.Slain(First, 0, At(rank)));
    }

    [Fact]
    [Trait("Spec", "R-1416")]
    [Trait("Category", "Adversarial")]
    public void Missing_readings_are_no_crash()
    {
        Assert.False(Done(First, new LogProgress(0, [])));
        Assert.Equal(0, HuntingLogs.Slain(First, 0, new LogProgress(0, [])));
        Assert.Null(HuntingLogs.Slain(First, 4, At(0)));
        Assert.Empty(HuntingLogs.Done(HuntingLogs.Build([First]), new Dictionary<int, LogProgress>()));
    }

    [Fact]
    [Trait("Spec", "R-1417")]
    public void The_sheet_counts_what_is_slain()
    {
        var rows = HuntingLogs.Rows(Two, At(1, (1, [3, 1, 0, 0])), false, Language.French).Where(r => !r.IsHeader).ToList();
        Assert.Equal(["3 / 3", "1 / 2"], rows.Select(r => r.Cells![1].Text));
        Assert.Equal([RowStatus.Owned, null], rows.Select(r => r.Tint));
        Assert.Equal(new InfoTarget(InfoKind.Monster, 288), rows[0].Inside);
        Assert.Equal(["Gladiateur", "2"], HuntingLogs.Fixed(Two, Language.French).Select(r => r.Value));
    }

    [Fact]
    [Trait("Spec", "R-1417")]
    [Trait("Category", "Adversarial")]
    public void Without_a_character_only_what_is_asked()
    {
        Assert.Equal(["x3", "x2"], HuntingLogs.Rows(Two, At(1), null, Language.French).Where(r => !r.IsHeader).Select(r => r.Cells![1].Text));
        Assert.Equal(["3 / 3", "2 / 2"], HuntingLogs.Rows(Two, null, true, Language.French).Where(r => !r.IsHeader).Select(r => r.Cells![1].Text)); // kept by the cache
    }

    [Fact]
    [Trait("Spec", "R-1417")]
    [Trait("Category", "Adversarial")]
    public void The_map_keeps_to_the_zone_asked_for()
    {
        QuestPlace Place(uint map) => new(null, null, 1, 0, 1, map, map);
        IReadOnlyList<MonsterZone> Zones(uint id) => id == 288 ? [new("Thanalan central", null, 0, Place(1)), new("Ailleurs", null, 0, Place(2))] : [new("Partout", null, 0, Place(3))];
        var spots = HuntingLogs.Spots(Two, At(1, (1, [3, 0, 0, 0])), false, Zones, Language.French).Where(r => !r.IsHeader).ToList();
        Assert.Equal([1u, 3u], spots.Select(s => s.Place!.Map)); // the second one asks for no zone
        Assert.Equal([SpotMap.Done, SpotMap.Monster], spots.Select(s => s.Icon));
    }

    [Property]
    [Trait("Spec", "R-1416")]
    [Trait("Category", "Adversarial")]
    public bool Slain_never_leaves_its_bounds(int rank, byte a, byte b)
        => HuntingLogs.Slain(Two, 0, At(rank % 8, (1, [a, b, 0, 0]))) is null or (>= 0 and <= 3);
}

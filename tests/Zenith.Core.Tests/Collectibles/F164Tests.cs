using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F164")]
public sealed class F164Tests
{
    private static readonly QuestPlace Idyllshire = new(null, "Idyllée", 1, 0, 1, 478, 257);

    private static readonly StandingRow Zhloe = new(1019615, "Zhloe Aliapoh", 61661, 0,
    [
        new(1, null, 90) { Rewards = [(5703, 1, false), (12868, 2, true), (0, 1, false)] }, new(2, null, 480), new(3, null, 780), new(4, null, 1080), new(5, null, 0),
    ])
    {
        Level = 55, Expansion = 1, ExpansionName = "Heavensward", Region = "Dravania", Place = Idyllshire, Unlock = new NpcQuest(67087, "Zhloe et ses commandes", 55), Npc = 1019615, Weekly = 6,
    };

    private static readonly StandingCatalog Catalog = Standings.Build([Zhloe, Zhloe, Zhloe with { Id = 2, Index = 1 }, Zhloe with { Id = 3, Name = " " }, Zhloe with { Id = 4, Ranks = [] }, Zhloe with { Id = 0 }]);

    private static (string Name, uint Icon)? Item(uint id) => id == 5703 ? ("Matéria", 9u) : id == 12868 ? ("Jeton", 8u) : null;

    private static Dictionary<int, Standing> At(int rank, int points = 0) => new Dictionary<int, Standing> { [0] = new(rank, points) };

    [Fact]
    [Trait("Spec", "R-1540")]
    public void A_line_for_each_person()
    {
        Assert.Equal([Zhloe.Id, 2u], Catalog.Rows.Select(r => r.Id));
        var source = Catalog.Sources.For(Zhloe.Id)[0];
        Assert.Equal(("Dravania", "Idyllée", "Heavensward"), (source.Category, source.Facts!.Place, source.Facts.Expansion));
        Assert.Equal("3.0", Catalog.Patches[Zhloe.Id]);
        Assert.Contains(nameof(CollectibleKind.Delivery), Sections.DefaultOrder);
    }

    [Theory]
    [Trait("Spec", "R-1540")]
    [InlineData(0, 0, "0 / 5")]
    [InlineData(3, 120, "3 / 5 · 120 / 780")]
    [InlineData(5, 40, "5 / 5")]
    public void The_note_tells_the_rank_then_the_points(int rank, int points, string expected)
    {
        Assert.Equal(expected, Standings.Note(Zhloe, new Standing(rank, points)));
        var facts = new RowFacts(Catalog.Sources.For(Zhloe.Id), expected, c => c, s => s.Label);
        var cells = RowCells.Values(RowCells.Of(CollectibleKind.Delivery), facts);
        Assert.Equal(["Dravania", "Heavensward", $"{rank} / 5", expected.Contains('·') ? "120 / 780" : string.Empty], cells);
    }

    [Fact]
    [Trait("Spec", "R-1540")]
    [Trait("Category", "Adversarial")]
    public void The_rank_sorts_by_its_value_then_by_its_points()
    {
        double? Order(string? note) => RowCells.Of(CollectibleKind.Delivery)[2].Order!(new RowFacts([], note, c => c, s => s.Label));
        Assert.True(Order("2 / 5 · 470 / 480") < Order("3 / 5 · 0 / 780"));
        Assert.True(Order("3 / 5 · 10 / 780") < Order("3 / 5 · 700 / 780"));
        Assert.True(Order("4 / 5 · 1080 / 1080") <= Order("5 / 5"));
        Assert.Null(Order(null));
    }

    [Fact]
    [Trait("Spec", "R-1541")]
    public void Only_the_last_rank_is_obtained()
    {
        Assert.Equal([Zhloe.Id], Standings.States(Catalog, At(5)).Done);
        Assert.Empty(Standings.States(Catalog, At(5)).Begun);
        Assert.Equal([Zhloe.Id], Standings.States(Catalog, At(4, 1080)).Begun);
        Assert.Empty(Standings.States(Catalog, At(4, 1080)).Done);
        Assert.Empty(Standings.States(Catalog, At(0)).Begun);
    }

    [Fact]
    [Trait("Spec", "R-1541")]
    public void The_three_states_have_their_words()
    {
        Assert.Equal([OwnershipFilter.All, OwnershipFilter.Locked, OwnershipFilter.Available, OwnershipFilter.Owned], StateFilters.For(CollectibleKind.Delivery, false, false));
        Assert.Equal((Text.StatusLocked, Text.CompletionInProgress, Text.StatusMax), (StateFilters.Label(OwnershipFilter.Locked, CollectibleKind.Delivery, false), StateFilters.Label(OwnershipFilter.Available, CollectibleKind.Delivery, false), StateFilters.Label(OwnershipFilter.Owned, CollectibleKind.Delivery, false)));
        Assert.Equal((Text.StatusLocked, Text.CompletionInProgress, Text.StatusMax), (DisplayRows.StatusLabel(CollectibleKind.Delivery, RowStatus.Missing), DisplayRows.StatusLabel(CollectibleKind.Delivery, RowStatus.Available), DisplayRows.StatusLabel(CollectibleKind.Delivery, RowStatus.Owned)));
    }

    [Fact]
    [Trait("Spec", "R-1542")]
    [Trait("Category", "Adversarial")]
    public void A_new_rank_reopens_a_line()
    {
        static Dictionary<CollectibleKind, IReadOnlySet<uint>> Of(CollectibleKind kind, params uint[] ids) => new() { [kind] = ids.ToHashSet() };
        var full = UnlockCache.Empty.Merge(Of(CollectibleKind.Delivery, 1, 2), Of(CollectibleKind.Delivery, 3));
        var reopened = full.Merge(Of(CollectibleKind.Delivery, 2), Of(CollectibleKind.Delivery, 1));
        Assert.Equal([2u], reopened.For(CollectibleKind.Delivery));
        Assert.Equal([1u], reopened.AvailableFor(CollectibleKind.Delivery));
        Assert.True(full.Merge(Of(CollectibleKind.Mount, 5)).For(CollectibleKind.Delivery).SetEquals([1u, 2u])); // not read: kept
        Assert.True(UnlockCache.Empty.Merge(Of(CollectibleKind.Mount, 5)).Merge(Of(CollectibleKind.Mount, 6)).For(CollectibleKind.Mount).SetEquals([5u, 6u])); // R-160 for the others
    }

    [Fact]
    [Trait("Spec", "R-1543")]
    public void The_sheet_tells_the_ranks()
    {
        var rows = Standings.Rows(Zhloe, new Standing(2, 100), Item, Language.French);
        var ranks = rows.Where(r => r.Cells is not null && !r.IsHeader).ToList();
        Assert.Equal(["1", "2", "3", "4", "5"], ranks.Select(r => r.Cells![0].Text));
        Assert.Equal([string.Empty, "90", "100 / 480", "780"], ranks.Take(4).Select(r => r.Cells![1].Text));
        Assert.Equal([RowStatus.Owned, RowStatus.Owned, null, null, null], ranks.Select(r => r.Tint));
        Assert.Equal([(5703u, "x1"), (12868u, "x2")], ranks[1].Cells![2].Tags.Select(t => (t.Item, t.Count))); // given on the way to the second
        Assert.Equal(new InfoTarget(InfoKind.Merchant, Zhloe.Npc), rows[^1].Inside);
    }

    [Fact]
    [Trait("Spec", "R-1543")]
    public void The_top_tells_where_the_character_is()
    {
        var state = new QuestState(RowStatus.Owned, "Faite", new WishLink("Quest", 0, null));
        var rows = Standings.Fixed(Zhloe, new Standing(3, 120, 4), _ => state, Language.French);
        Assert.Equal(["3 / 5", "120 / 780", "4 / 6", "55", "Zhloe et ses commandes", "Idyllée"], rows.Select(r => r.Value));
        Assert.Equal((67087u, state), (rows[4].Quest, rows[4].State));
        Assert.Equal(Idyllshire, rows[5].Place);
        Assert.Equal(Idyllshire, Standings.Spots(Zhloe, Language.French).Single(r => !r.IsHeader).Place);
    }

    [Fact]
    [Trait("Spec", "R-1543")]
    [Trait("Category", "Adversarial")]
    public void Without_a_character_only_what_everyone_sees()
    {
        Assert.Equal(["55", "Zhloe et ses commandes", "Idyllée"], Standings.Fixed(Zhloe, null, _ => null, Language.French).Select(r => r.Value));
        Assert.All(Standings.Rows(Zhloe, null, Item, Language.French), r => Assert.Null(r.Tint));
        Assert.Null(Standings.Note(Zhloe, null));
    }

    [Fact]
    [Trait("Spec", "R-1543")]
    [Trait("Category", "Adversarial")]
    public void Missing_facts_are_no_crash()
    {
        var bare = new StandingRow(9, "X", 0, 0, [new(2, null, 0)]);
        Assert.Empty(Standings.Fixed(bare, null, _ => null, Language.French));
        Assert.Equal("1 / 2", Standings.Note(bare, new Standing(1, 5))); // the first rank is not told
        Assert.DoesNotContain(Standings.Rows(bare, new Standing(1, 5), Item, Language.French), r => r.Inside is not null);
        Assert.DoesNotContain(Standings.Spots(bare, Language.French), r => !r.IsHeader);
    }

    [Theory]
    [Trait("Spec", "R-1544")]
    [Trait("Category", "Adversarial")]
    [InlineData(-1, 10, null)]
    [InlineData(6, 10, "5 / 5")]
    [InlineData(255, 0, "5 / 5")]
    [InlineData(2, 9999, "2 / 5 · 480 / 480")]
    [InlineData(2, -4, "2 / 5 · 0 / 480")]
    public void Impossible_readings_stay_in_their_bounds(int rank, int points, string? expected) => Assert.Equal(expected, Standings.Note(Zhloe, new Standing(rank, points)));

    [Fact]
    [Trait("Spec", "R-1545")]
    [Trait("Category", "Adversarial")]
    public void Only_zeros_is_no_reading()
    {
        Assert.False(Standings.IsRead(new Dictionary<int, Standing> { [0] = new(0, 0), [1] = new(0, 0, 3) }));
        Assert.False(Standings.IsRead(new Dictionary<int, Standing>()));
        Assert.True(Standings.IsRead(new Dictionary<int, Standing> { [0] = new(0, 0), [1] = new(1, 0) }));
    }

    [Property]
    [Trait("Spec", "I-1540")]
    [Trait("Category", "Adversarial")]
    public bool A_line_has_one_state(int rank, int points)
    {
        var (done, begun) = Standings.States(Catalog, At(rank, points));
        return !done.Overlaps(begun) && (!done.Contains(Zhloe.Id) || Standings.Next(Zhloe, new Standing(rank, points)) is null);
    }
}

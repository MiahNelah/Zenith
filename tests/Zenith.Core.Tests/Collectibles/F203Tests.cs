using System.Numerics;
using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F203")]
public sealed class F203Tests
{
    private static readonly Vector2 Screen = new(1920f, 1080f);
    private static readonly Vector2 Own = new(340f, 400f);

    private static DutyRow Duty(uint id, params uint[] contents) => new(id, id, $"Duty {id}", 0, 50, 2, null, 0, 0) { Contents = contents };

    private static LootItem Item(uint id, bool gear, RowStatus? status) => new(id, $"Item {id}", 0, gear, status is { } known ? new QuestState(known, string.Empty, new WishLink(string.Empty, 0, null)) : null);

    // 1-9: gear, odd ones owned; 10-19: collected, odd ones owned; 20-29: not followed; 99: hidden
    private static LootItem? ItemOf(uint id) => id switch
    {
        99 => null,
        >= 20 => Item(id, false, null),
        _ => Item(id, id < 10, id % 2 == 1 ? RowStatus.Owned : RowStatus.Missing),
    };

    private static IReadOnlyList<LootSection> Sections(params LootGroup[] groups) => DutyLoots.Sections(Duty(4), groups, [], ItemOf, id => id == 7 ? "le Béhémoth" : null, Language.French);

    private static readonly HashSet<string> Open = [];

    private static IEnumerable<uint> Ids(QuestInfoRow row) => (row.Slots ?? []).Select(i => i.Id);

    [Fact]
    [Trait("Spec", "R-1931")]
    public void What_is_collected_comes_first_and_once()
    {
        var sections = Sections(new(0, [7], [1, 2, 11, 99]), new(1, [], [2, 10]), new(Loot.Coffers, [], [20, 11]), new(Loot.Elsewhere, [], [3]));
        Assert.Equal(["À collectionner", "Le Béhémoth", "Boss 2", "Coffres du parcours", "Récompenses de fin d'instance"], sections.Select(s => s.Title)); // the game names no second boss
        Assert.Equal([10u, 11u], sections[0].Items.Select(i => i.Id)); // what is missing first
        Assert.Equal([2u, 1u], sections[1].Items.Select(i => i.Id));
        Assert.Equal([20u], sections[3].Items.Select(i => i.Id));
        Assert.Equal((1, 2), (sections[0].Owned, sections[0].Known));
        Assert.Equal((0, 0), (sections[3].Owned, sections[3].Known));
    }

    [Fact]
    [Trait("Spec", "R-1931")]
    public void A_single_list_has_no_boss()
    {
        Assert.Equal(["Butin"], Sections(new LootGroup(0, [], [1, 2])).Select(s => s.Title));
        Assert.Equal(["À collectionner", "Autre butin"], Sections(new LootGroup(0, [], [1, 10])).Select(s => s.Title));
    }

    [Fact]
    [Trait("Spec", "R-1931")]
    public void What_the_sacks_hold_is_collected_too()
        => Assert.Equal([12u], Assert.Single(DutyLoots.Sections(Duty(4), [], [12], ItemOf, _ => null, Language.English)).Items.Select(i => i.Id));

    [Fact]
    [Trait("Spec", "R-1932")]
    public void Hiding_changes_neither_the_counts_nor_what_is_not_followed()
    {
        var sections = Sections(new LootGroup(0, [], [1, 2, 3, 11, 20]));
        Assert.Equal(["- À collectionner (1 / 1)", "", "- Autre butin (2 / 3)", ""], DutyLoots.Rows(sections, false, Open, 8, Language.French).Select(l => l.Label));
        var left = DutyLoots.Rows(sections, true, Open, 8, Language.French);
        Assert.Equal(["- Autre butin (2 / 3)", ""], left.Select(l => l.Label));
        Assert.Equal([2u, 20u], Ids(left[1]));
    }

    [Fact]
    [Trait("Spec", "R-1932")]
    [Trait("Category", "Adversarial")]
    public void With_everything_hidden_it_is_said()
    {
        Assert.Equal("Vous avez tout", Assert.Single(DutyLoots.Rows(Sections(new LootGroup(0, [], [1, 11])), true, Open, 8, Language.French)).Value);
        Assert.Empty(DutyLoots.Rows([], true, Open, 8, Language.French));
    }

    [Property]
    [Trait("Spec", "R-1931")]
    [Trait("Category", "Adversarial")]
    public bool No_item_is_lost(byte[] ids, bool hide)
    {
        var given = ids.Select(i => (uint)(i % 30) + 1).Distinct().ToList();
        var lines = DutyLoots.Rows(Sections(new LootGroup(0, [], given)), hide, Open, 3, Language.English);
        return lines.All(l => Ids(l).Count() <= 3) && lines.SelectMany(Ids).Order().SequenceEqual(given.Where(i => !hide || !DutyLoots.IsOwned(ItemOf(i)!)).Order());
    }

    [Theory]
    [Trait("Spec", "R-1933")]
    [InlineData(LootWindowMode.Missing, new uint[] { 2, 10 }, true)]
    [InlineData(LootWindowMode.Missing, new uint[] { 2, 11, 20 }, false)] // only gear is missing
    [InlineData(LootWindowMode.Always, new uint[] { 1 }, true)]
    [InlineData(LootWindowMode.Always, new uint[] { 99 }, false)]
    [InlineData(LootWindowMode.Always, new uint[0], false)]
    [InlineData(LootWindowMode.Never, new uint[] { 10 }, false)]
    [InlineData((LootWindowMode)9, new uint[] { 10 }, false)]
    public void When_it_opens(LootWindowMode mode, uint[] items, bool opens) => Assert.Equal(opens, DutyLoots.Opens(mode, Sections(new LootGroup(0, [], items))));

    [Fact]
    [Trait("Spec", "R-1933")]
    [Trait("Category", "Adversarial")]
    public void What_cannot_be_read_counts_as_missing()
        => Assert.True(DutyLoots.Opens(LootWindowMode.Missing, [new LootSection("x", true, [Item(1, false, RowStatus.Unknown)])]));

    [Fact]
    [Trait("Spec", "R-1930")]
    public void A_duty_is_found_by_its_own_row_first()
    {
        var duties = new[] { Duty(1, 1, 5), Duty(5), Duty(8, 8, 9) };
        Assert.Equal(5u, DutyLoots.Find(duties, 5)?.Id);
        Assert.Equal(8u, DutyLoots.Find(duties, 9)?.Id);
        Assert.Null(DutyLoots.Find(duties, 77));
        Assert.Null(DutyLoots.Find([Duty(0)], 0));
    }

    [Fact]
    [Trait("Spec", "R-1930")]
    public void Each_entry_is_told_once()
    {
        var visit = new DutyVisit();
        Assert.False(visit.Moves(0, true));
        Assert.False(visit.Moves(4, false)); // loading
        Assert.True(visit.Moves(4, true));
        Assert.False(visit.Moves(4, true)); // closed by the player: nothing opens it again
        Assert.False(visit.Moves(0, false));
        Assert.True(visit.Moves(0, true));
        Assert.True(visit.Moves(4, true));
    }

    [Property]
    [Trait("Spec", "R-1934")]
    [Trait("Category", "Adversarial")]
    public bool It_is_always_against_a_side(bool right, float top)
    {
        var at = new ScreenSide(right, top).Place(Own, Screen);
        return (at.X == 0f || at.X == Screen.X - Own.X) && at.Y >= 0f && at.Y + Own.Y <= Screen.Y;
    }

    [Fact]
    [Trait("Spec", "R-1934")]
    public void Let_go_in_the_middle_it_joins_the_nearest_side()
    {
        var keeper = new SideKeeper(ScreenSide.Default);
        var at = keeper.Start(Own, Screen);
        Assert.Equal(new Vector2(0f, 432f), at);
        Assert.Null(keeper.Next(at, Own, Screen, false, 0));
        Assert.Null(keeper.Next(at, Own, Screen, false, 1000));
        var middle = new Vector2(1000f, 216f);
        Assert.Null(keeper.Next(middle, Own, Screen, true, 1100));
        Assert.Null(keeper.Next(middle, Own, Screen, true, 9000)); // still held
        Assert.Null(keeper.Next(middle, Own, Screen, false, 9100));
        Assert.Equal(new Vector2(1580f, 216f), keeper.Next(middle, Own, Screen, false, 9400));
        Assert.Equal(new ScreenSide(true, 0.2f), keeper.Side);
        Assert.Null(keeper.Next(middle, Own, Screen, false, 9410)); // the position is told one update late
        Assert.Null(keeper.Next(new Vector2(1580f, 216f), Own, Screen, false, 9420));
        Assert.Null(keeper.Next(new Vector2(1580f, 216f), Own, Screen, false, 9900));
        Assert.Equal(new ScreenSide(true, 0.2f), keeper.Side);
    }

    [Fact]
    [Trait("Spec", "R-1934")]
    [Trait("Category", "Adversarial")]
    public void Another_height_does_not_change_its_place()
    {
        var keeper = new SideKeeper(new ScreenSide(false, 0.6f));
        var at = keeper.Start(new Vector2(340f, 600f), Screen);
        Assert.Equal(480f, at.Y); // no room lower
        keeper.Next(at, Own, Screen, false, 0);
        Assert.Equal(new Vector2(0f, 648f), keeper.Next(at, Own, Screen, false, 400));
        Assert.Equal(0.6f, keeper.Side.Top);
    }
}

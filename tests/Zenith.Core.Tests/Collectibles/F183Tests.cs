using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F183")]
public sealed class F183Tests
{
    private static StandingQuest Quest(uint id, bool daily = false) => new(new NpcQuest(id, $"q{id}", 1), 1, daily) { Picture = 100 + id };

    private static readonly StandingRow Tribe = new(1, "Pixies", 5, 0, [new(1, "Neutre", 150), new(2, "Reconnu", 360), new(3, "Assermenté", 0)])
    {
        Quests = [Quest(1), Quest(2), Quest(3), Quest(9, true)],
        Goods = [new(7, 40, 1, null), new(7, 41, 2, null), new(7, 42, 99, null), new(7, 43, 0, new NpcQuest(8, "x", 1)), new(8, 40, 0, null)],
        Currency = (30, "Coin", 3),
    };

    private static readonly StandingRow Client = new(2, "Zhloe", 6, 0, [new(1, null, 90) { Rewards = [(60, 2, false), (0, 1, false), (61, 0, false)] }, new(2, null, 0)])
    {
        Weekly = 6,
        Requests = [new(1, 50, RequestKind.Fishing, default, default, []), new(1, 51, RequestKind.Craft, default, default, []), new(2, 52, RequestKind.Craft, default, default, [])],
    };

    private static LootItem Item(uint id, RowStatus status = RowStatus.Missing) => new(id, $"i{id}", 1, false, new QuestState(status, "", new WishLink("Mount", 0, null)));

    private static StandingCard Card(StandingRow row, Standing? standing, Func<uint, RowStatus?>? state = null, bool masked = false, Func<uint, bool>? hides = null, IEnumerable<LootItem>? goods = null)
        => StandingCards.Card(CollectibleKind.Tribe, row, standing, masked, state ?? (_ => RowStatus.Missing), hides ?? (_ => false), goods ?? [], Language.French);

    [Theory]
    [Trait("Spec", "R-1731")]
    [InlineData(0, 0, "Rang", 0, 3)]
    [InlineData(2, 120, "2 - Reconnu", 120, 360)]
    [InlineData(3, 0, "3 - Assermenté", 3, 3)]
    [InlineData(200, 9, "3 - Assermenté", 3, 3)]
    [InlineData(2, 5000, "2 - Reconnu", 360, 360)]
    public void The_first_bar_tells_the_rank_and_the_way_to_the_next(int rank, int points, string label, int owned, int total)
        => Assert.Equal(new SideCount(label, owned, total), Card(Tribe, new Standing(rank, points)).Counts[0]);

    [Fact]
    [Trait("Spec", "R-1730")]
    public void The_story_leaves_the_daily_quests_out_and_gives_the_picture()
    {
        var card = Card(Tribe, new Standing(2, 0), id => id <= 2 ? RowStatus.Owned : RowStatus.Missing);
        Assert.Equal(new SideCount("Histoire", 2, 3), card.Counts[1]);
        Assert.Equal(102u, card.Image);
        Assert.Equal(101u, Card(Tribe, new Standing(1, 0)).Image);
    }

    [Fact]
    [Trait("Spec", "R-1730")]
    [Trait("Category", "Adversarial")]
    public void The_last_rank_alone_is_not_everything()
    {
        Assert.False(Card(Tribe, new Standing(3, 0)).Done);
        Assert.False(Card(Tribe, new Standing(3, 0), _ => RowStatus.Owned, goods: [Item(40)]).Done);
        Assert.True(Card(Tribe, new Standing(3, 0), _ => RowStatus.Owned, goods: [Item(40, RowStatus.Owned)]).Done);
        Assert.False(Card(Tribe, null, _ => RowStatus.Owned).Done);
    }

    [Fact]
    [Trait("Spec", "R-1730")]
    [Trait("Category", "Adversarial")]
    public void Quests_that_are_not_followed_are_not_counted_as_missing()
        => Assert.Single(Card(Tribe, new Standing(1, 0), _ => null).Counts);

    [Fact]
    [Trait("Spec", "R-1732")]
    public void Each_rank_has_its_goods_and_the_last_line_the_others()
    {
        var lines = StandingCards.Lines(Tribe, new Standing(2, 120), i => Item(i), Language.French);
        Assert.Equal([(1, "40"), (2, "41"), (3, "42"), (0, "43")], lines.Select(l => (l.Rank, string.Join(',', l.Items.Select(i => i.Id)))));
        Assert.Equal([string.Empty, string.Empty, "120 / 360", string.Empty], lines.Select(l => l.Needs));
        Assert.Equal([true, true, false, null], lines.Select(l => l.Reached));
        Assert.Equal(2, lines.Single(l => l.Current).Rank);
    }

    [Fact]
    [Trait("Spec", "R-1732")]
    public void A_client_asks_by_kind_then_rewards()
    {
        var lines = StandingCards.Lines(Client, null, i => Item(i), Language.French);
        Assert.Equal([51u, 50u, 60u], lines[0].Items.Select(i => i.Id));
        Assert.Equal("Rang 1", lines[0].Name);
        Assert.Null(lines[0].Reached);
    }

    [Fact]
    [Trait("Spec", "R-1733")]
    [Trait("Category", "Adversarial")]
    public void Requests_are_those_of_the_rank_even_out_of_bounds()
    {
        static IEnumerable<uint> Ids(Standing? s) => StandingCards.Asked(Card(Client, s), i => Item(i)).SelectMany(a => a.Items).Select(i => i.Id);
        Assert.Equal([51u, 50u], Ids(null));
        Assert.Equal([51u, 50u], Ids(new Standing(0, 0)));
        Assert.Equal([52u], Ids(new Standing(77, 0)));
        Assert.Empty(StandingCards.Asked(Card(Client, new Standing(1, 0)), _ => null));
    }

    [Fact]
    [Trait("Spec", "R-1734")]
    [Trait("Category", "Adversarial")]
    public void The_week_is_counted_for_all_the_clients()
    {
        Assert.Null(StandingCards.UsedInWeek([Card(Client, null), Card(Tribe, new Standing(1, 0))]));
        Assert.Equal(5, StandingCards.UsedInWeek([Card(Client, new Standing(1, 0, 2)), Card(Client, new Standing(1, 0, 3))]));
        Assert.Equal(12, StandingCards.UsedInWeek([.. Enumerable.Repeat(Card(Client, new Standing(1, 0, 250)), 5)]));
    }

    [Fact]
    [Trait("Spec", "I-1730")]
    [Trait("Category", "Adversarial")]
    public void What_is_hidden_has_no_picture()
    {
        var card = Card(Tribe, new Standing(1, 0), masked: true);
        Assert.Equal((Spoilers.Mask, 0u), (card.Title, card.Image));
        Assert.All(card.Steps, s => Assert.Equal((Spoilers.Mask, 0u), (s.Name, s.Image)));
        Assert.Empty(StandingCards.Asked(Card(Client, new Standing(1, 0), masked: true), i => Item(i)));
        Assert.Equal(102u, Card(Tribe, new Standing(1, 0), hides: q => q == 1).Image);
    }

    [Property]
    [Trait("Spec", "R-1731")]
    [Trait("Category", "Adversarial")]
    public bool Bars_never_overflow(int rank, int points, int used)
        => Card(Client, new Standing(rank, points, used)) is var card && card.Counts.Append(card.Week!).All(c => c.Owned >= 0 && c.Owned <= c.Total);
}

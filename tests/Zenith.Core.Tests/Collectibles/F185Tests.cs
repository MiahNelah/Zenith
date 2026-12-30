using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F185")]
public sealed class F185Tests
{
    private const uint Dungeon = 2;
    private const uint Treasure = 9;

    private static DutyRow Row(uint id, uint type = Dungeon, uint image = 9, int expansion = 5) => F45Data.Duty(id, type, "") with { Expansion = expansion, Image = image };

    private static RaidCard Card(IEnumerable<DutyRow> rows, params uint[] done)
        => RaidCards.Card(
            RaidCards.BuildByType(CollectibleKind.Dungeon, rows, Language.French)[0], "Dawntrail", true, RaidMode.All,
            d => new QuestState(done.Contains(d.Id) ? RowStatus.Owned : RowStatus.Missing, string.Empty, new WishLink("Dungeon", 0, null)), _ => false, _ => [], Language.French)!;

    [Fact]
    [Trait("Spec", "R-1750")]
    public void One_series_for_each_expansion()
    {
        var all = RaidCards.BuildByType(CollectibleKind.Dungeon, [Row(1, expansion: 5), Row(2, expansion: 0), Row(3, 4), Row(4, expansion: 5)], Language.French);
        Assert.Equal([0, 5], all.Select(s => s.Expansion));
        Assert.All(all, s => Assert.True(s is { ByType: true, Kind: CollectibleKind.Dungeon }));
        Assert.Equal([1u, 4u], all[1].Floors.Select(f => f.Normal.Id).Order());
    }

    [Fact]
    [Trait("Spec", "R-1750")]
    public void A_treasure_dungeon_is_not_among_them()
    {
        var card = Card([Row(1), Row(2), Row(3, Treasure)], 1);
        Assert.Equal((1, 2), card.Progress);
        Assert.Equal(2, card.Tiles.Count); // R-2210
    }

    [Fact]
    [Trait("Spec", "R-1751")]
    public void The_card_draws_only_what_has_a_picture()
    {
        var card = Card([Row(1), Row(2, image: 0)]);
        Assert.Equal([1u], card.Pictures.Select(t => t.Versions[0].Duty.Id));
        Assert.Equal((0, 2), card.Progress);
    }

    [Fact]
    [Trait("Spec", "R-1751")]
    [Trait("Category", "Adversarial")]
    public void Never_more_pictures_than_the_card_has_room_for()
        => Assert.Equal(RaidCards.MostTiles, Card(Enumerable.Range(1, 90).Select(i => Row((uint)i))).Pictures.Count);

    [Fact]
    [Trait("Spec", "R-1752")]
    public void The_filter_also_changes_the_pictures()
    {
        var card = Card([Row(1), Row(2), Row(3, Treasure)], 1);
        Assert.Equal([1u], RaidCards.Only(card, StandingFilter.Finished)!.Pictures.Select(t => t.Versions[0].Duty.Id));
        Assert.Equal([2u], RaidCards.Only(card, StandingFilter.Unfinished)!.Pictures.Select(t => t.Versions[0].Duty.Id));
        Assert.Null(RaidCards.Only(Card([Row(1)]), StandingFilter.Finished));
        Assert.Equal((1, 2), RaidCards.Only(card, StandingFilter.Finished)!.Progress);
    }

    [Theory]
    [Trait("Spec", "R-1751")]
    [Trait("Category", "Adversarial")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(17)]
    [InlineData(40)]
    public void The_grid_stays_in_its_room(int count)
    {
        var (columns, width, height) = RaidCards.Grid(count, 400f, 120f, 4f);
        var rows = (Math.Max(1, count) + columns - 1) / columns;
        Assert.True((columns * width) + ((columns - 1) * 4f) <= 400f);
        Assert.True((rows * height) + ((rows - 1) * 4f) <= 120f);
    }
}

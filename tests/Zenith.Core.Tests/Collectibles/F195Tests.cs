using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F195")]
public sealed class F195Tests
{
    [Fact]
    [Trait("Spec", "R-1850")]
    public void The_currencies_of_a_dungeon_whatever_the_row_that_gathers_it()
    {
        var duty = F45Data.Duty(868);
        Assert.Equal([38533u, 38534u, 38535u], DungeonRewards.Of(duty)!.Currencies);
        Assert.Same(DungeonRewards.Of(duty), DungeonRewards.Of(duty with { Id = 5, Contents = [868, 878] }));
        Assert.Null(DungeonRewards.Of(F45Data.Duty(1)));
        var all = DungeonRewards.All.SelectMany(d => d.Currencies.Concat(d.Sacks)).ToList();
        Assert.Equal(all.Count, all.Distinct().Count()); // each in one dungeon
    }

    [Fact]
    [Trait("Spec", "R-1850")]
    [Trait("Category", "Adversarial")]
    public void Only_a_whole_outfit()
        => Assert.Equal([1u], DungeonRewards.Whole([(1, [10, 11]), (2, [10, 99]), (3, [])], new HashSet<uint> { 10, 11, 12 }));

    [Fact]
    [Trait("Spec", "R-1851")]
    public void The_goods_have_their_own_part_even_alone()
    {
        LootGroup[] alone = [new(Loot.Bought, [], [1])];
        LootGroup[] both = [new(Loot.Elsewhere, [], [2]), .. alone];
        Assert.Equal([Loot.Bought], Loot.Slots(Loot.Parts(alone, id => F63Data.Item(id))));
        Assert.Equal([Loot.Coffers, Loot.Elsewhere, Loot.Bought], Loot.Slots(Loot.Parts(both, id => F63Data.Item(id))));
        Assert.Contains(Loot.Rows("x", alone, _ => null, id => F63Data.Item(id), Language.French), r => r.IsHeader && r.Label == "Contre les monnaies du donjon");
        Assert.Equal("Articles", Loot.PartLabel(Loot.Bought, Language.French));
    }

    [Theory]
    [Trait("Spec", "R-1852")]
    [InlineData("Deep Dungeon", "Eureka Orthos - Bronze Sack", true)]
    [InlineData("Deep Dungeon", "Heaven-on-High - Silver Sack", false)]
    [InlineData("Achievement", "Dig Deep: Eureka Orthos", false)]
    public void What_a_text_says(string category, string label, bool given)
        => Assert.Equal(given, DungeonRewards.Gives(DungeonRewards.Of(F45Data.Duty(897))!, new SetSource(category, label)));

    [Fact]
    [Trait("Spec", "R-1852")]
    [Trait("Category", "Adversarial")]
    public void Each_item_once_and_not_beside_its_sack()
    {
        var all = DungeonRewards.Merge([new(Loot.Coffers, [], [1]), new(Loot.Elsewhere, [], [10])], [10, 11, 20, 30, 0], [1, 40, 40], i => i == 11 ? [20] : []);
        Assert.Equal([Loot.Coffers, Loot.Elsewhere, Loot.Bought], all.Select(g => g.Fight));
        Assert.Equal([[1u], [10u, 11u, 30u], [40u]], all.Select(g => g.Items.ToArray()));
        Assert.Empty(DungeonRewards.Merge([], [], [], _ => []));
    }

    [Fact]
    [Trait("Spec", "R-1852")]
    public void The_rare_collections_come_first()
    {
        LootItem Of(uint id, string section, RowStatus status = RowStatus.Missing) => new(id, $"o{id}", 1, false, new QuestState(status, string.Empty, new WishLink(section, 0, null)));
        LootItem[] loot = [Of(1, "Orchestrion"), Of(2, "Orchestrion"), Of(3, "Mount", RowStatus.Owned), Of(4, "FashionAccessory")];
        var card = RaidCards.Card(RaidCards.BuildAlone(CollectibleKind.DeepDungeon, [F53Data.Deep])[0], "Donjon", true, RaidMode.All, _ => null, _ => false, _ => loot, Language.French)!;
        Assert.Equal([4u, 1u, 2u, 3u], card.Loot.Select(l => l.Id));
    }

    [Fact]
    [Trait("Spec", "R-1853")]
    public void An_outfit_opens_its_own_sheet()
    {
        var item = F63Data.Item(7, RowStatus.Missing);
        Assert.Equal(new InfoTarget(InfoKind.Item, 7), item.Page);
        Assert.Equal(new InfoTarget(InfoKind.Outfit, 7), (item with { Kind = InfoKind.Outfit }).Page);
        Assert.Equal(new InfoTarget(InfoKind.Outfit, 7), Loot.Line(item with { Kind = InfoKind.Outfit }).Inside);
    }
}

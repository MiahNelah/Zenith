using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F150")]
public sealed class F150Tests
{
    [Fact]
    [Trait("Spec", "R-1420")]
    [Trait("Category", "Adversarial")]
    public void The_rewards_have_their_title_once_and_before_everything()
    {
        LootGroup[] groups = [new(0, [], [1]), new(1, [], [2]), new(Loot.Coffers, [], [3])];
        foreach (int? part in new int?[] { null, 0, 1, Loot.Coffers })
        {
            var rows = Loot.Rows("x", groups, _ => null, id => F63Data.Item(id, RowStatus.Owned), Language.French, part);
            Assert.Equal(("Récompenses", true), (rows[1].Label, rows[1].IsHeader));
            Assert.Single(rows, r => r.Label == "Récompenses");
        }
    }

    [Fact]
    [Trait("Spec", "R-1420")]
    [Trait("Category", "Adversarial")]
    public void Nothing_to_win_has_no_title() => Assert.Single(Loot.Rows("x", [new(0, [], [1])], _ => null, _ => null, Language.French));

    [Fact]
    [Trait("Spec", "R-1421")]
    [Trait("Category", "Adversarial")]
    public void The_prizes_of_eureka_and_bozja_are_their_fates()
    {
        Assert.All(new[] { Areas.Eureka, Areas.Bozja }, g => Assert.Equal(Text.TabFates, Areas.LabelOf(AreaPage.Prizes, g)));
        Assert.Equal(Text.PagePrizes, Areas.LabelOf(AreaPage.Prizes, Areas.Diadem));
        Assert.Equal(Text.PagePrizes, Areas.LabelOf(AreaPage.Prizes, null));
        Assert.Equal(Text.PageGoods, Areas.LabelOf(AreaPage.Goods, Areas.Eureka));
    }

    [Fact]
    [Trait("Spec", "R-1422")]
    [Trait("Category", "Adversarial")]
    public void Each_kind_of_mark_has_its_own_icon()
    {
        Assert.Equal((60403u, 60401u), (SpotMap.Person, SpotMap.Monster));
        uint[] all = [SpotMap.Person, SpotMap.Monster, SpotMap.Merchant, SpotMap.Spot, SpotMap.Fishing, SpotMap.Fate, SpotMap.Quest, SpotMap.Current, SpotMap.Done];
        Assert.Equal(all.Length, all.Distinct().Count());
    }
}

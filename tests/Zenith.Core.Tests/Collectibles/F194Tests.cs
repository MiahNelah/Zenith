using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F194")]
public sealed class F194Tests
{
    private static RaidCard Card(int loot, bool masked = false) => RaidCards.Card(
        RaidCards.BuildAlone(CollectibleKind.VariantDungeon, [F53Data.Variant])[0], "Donjon", true, RaidMode.All, _ => null, _ => masked,
        _ => Enumerable.Range(1, loot).Select(i => new LootItem((uint)i, $"o{i}", 1, false, new QuestState(i == 1 ? RowStatus.Owned : RowStatus.Missing, string.Empty, new WishLink("Mount", (uint)i, null)))),
        Language.French)!;

    [Fact]
    [Trait("Spec", "R-1840")]
    public void What_has_no_place_is_counted()
    {
        Assert.Equal((36, 0), (Card(36).Loot.Count, Card(36).More));
        Assert.Equal(4, Card(40).More);
        Assert.Equal(1u, Card(40).Loot[^1].Id); // what is missing first
    }

    [Fact]
    [Trait("Spec", "R-1840")]
    [Trait("Category", "Adversarial")]
    public void Nothing_of_a_hidden_dungeon()
    {
        var card = Card(40, true);
        Assert.Equal((0, 0), (card.Loot.Count, card.More));
        Assert.True(card.Shown.Masked);
    }

    [Fact]
    [Trait("Spec", "R-1840")]
    public void A_card_without_loot_is_small()
    {
        const float Highest = 200f;
        static float HeightOf(RaidCard c) => EventCards.HeightOf(c.Counts.Count, c.Loot.Count, c.More > 0, Highest);
        Assert.True(HeightOf(Card(0)) < HeightOf(Card(40)));
    }
}

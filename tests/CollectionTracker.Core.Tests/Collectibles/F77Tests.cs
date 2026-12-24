using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F77")]
public sealed class F77Tests
{
    private static readonly QuestPlace Place = new("lanverlais", "Forêt centrale", 1, 0, 2, 148, 4);

    private static LeveFacts Leve(params LeveItem[] wanted) => new("arcs courts", 35, "Armurier") { Giver = Place, Start = Place, Gil = 5, Wanted = wanted };

    private static IReadOnlyList<QuestInfoRow> Rows(LeveFacts leve, LevePage page) => LeveInfo.Rows(leve, page, Language.French);

    [Fact]
    [Trait("Spec", "R-790")]
    public void The_rewards_come_first() => Assert.Equal([LevePage.Rewards, LevePage.Delivery], Enum.GetValues<LevePage>());

    [Fact]
    [Trait("Spec", "R-790")]
    public void What_is_general_stays_above()
        => Assert.Equal(["Niveau", "PNJ", "Lieu", "Départ"], LeveInfo.Fixed(Leve(), Language.French).Select(r => r.Label));

    [Fact]
    [Trait("Spec", "R-790")]
    public void The_delivery_has_only_its_items()
        => Assert.Equal(["Arcs courts|", "|Objet 9"], Rows(Leve(new LeveItem(F63Data.Item(9), 3)), LevePage.Delivery).Select(r => $"{r.Label}|{r.Value}"));

    [Theory]
    [Trait("Spec", "R-791")]
    [Trait("Category", "Adversarial")]
    [InlineData(RowStatus.Owned)]
    [InlineData(RowStatus.Missing)]
    [InlineData(RowStatus.Available)]
    public void An_item_to_deliver_has_no_state(RowStatus status)
    {
        var row = Rows(Leve(new LeveItem(F63Data.Item(9, status), 3)), LevePage.Delivery)[1];
        Assert.Null(row.State);
        Assert.Null(row.Status);
        Assert.Null(row.StatusText);
        Assert.Equal(new InfoTarget(InfoKind.Item, 9), row.Inside);
    }

    [Fact]
    [Trait("Spec", "R-791")]
    [Trait("Category", "Adversarial")]
    public void A_coffer_to_deliver_does_not_count_its_contents()
    {
        var coffer = F63Data.Item(5) with { Contents = [F63Data.Item(6, RowStatus.Owned)] };
        var row = Rows(Leve(new LeveItem(coffer, 1)), LevePage.Delivery)[1];
        Assert.Null(row.Status);
        Assert.Null(row.StatusText);
        Assert.Equal(InfoKind.Item, row.Inside!.Kind);
    }

    [Fact]
    [Trait("Spec", "R-791")]
    [Trait("Category", "Adversarial")]
    public void A_reward_keeps_its_state()
        => Assert.NotNull(Rows(Leve() with { Lots = [new LeveLot(1, [new LeveItem(F63Data.Item(9, RowStatus.Owned), 1)])] }, LevePage.Rewards)[^1].State);

    [Fact]
    [Trait("Spec", "R-790")]
    [Trait("Category", "Adversarial")]
    public void Nothing_to_deliver_is_an_empty_page() => Assert.False(InfoPages.Useful(Rows(Leve(), LevePage.Delivery)));

    [Fact]
    [Trait("Spec", "R-790")]
    [Trait("Category", "Adversarial")]
    public void Nothing_to_win_is_an_empty_page() => Assert.False(InfoPages.Useful(Rows(Leve() with { Gil = 0 }, LevePage.Rewards)));

    [Fact]
    [Trait("Spec", "R-790")]
    [Trait("Category", "Adversarial")]
    public void Nothing_general_leaves_nothing_above() => Assert.Empty(LeveInfo.Fixed(new LeveFacts("x", 0, " "), Language.French));

    [Property]
    [Trait("Spec", "R-790")]
    public bool Every_item_to_deliver_is_there_and_only_there(byte[] items)
    {
        var leve = Leve([.. items.Select(i => new LeveItem(F63Data.Item((uint)i + 1), i % 4))]);
        return Rows(leve, LevePage.Delivery).Skip(1).Select(r => r.ItemId).SequenceEqual(items.Select(i => (uint)i + 1)) && Rows(leve, LevePage.Rewards).All(r => r.ItemId == 0);
    }
}

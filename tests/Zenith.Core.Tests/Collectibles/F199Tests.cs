using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F199")]
public sealed class F199Tests
{
    private static QuestState State(bool done) => new(done ? RowStatus.Owned : RowStatus.Missing, string.Empty, new WishLink("Raid", 0, null));

    private static DutyRow Raid(uint id, string english, string category) => new(id, id, english, 0, 80, 5, category, (int)id, 3, english) { Image = id };

    private static readonly RaidSeries Eden = RaidCards.Build(
    [
        Raid(1, "Eden's Gate: Resurrection", "Normal Raids (Shadowbringers)"),
        Raid(2, "Eden's Gate: Descent", "Normal Raids (Shadowbringers)"),
        Raid(11, "Eden's Gate: Resurrection (Savage)", "Savage Raids (Shadowbringers)"),
    ])[0];

    private static RaidCard? Card(RaidMode mode) => RaidCards.Card(Eden, "title", true, mode, d => State(d.Id == 1), _ => false, _ => [], Language.French);

    [Fact]
    [Trait("Spec", "R-1892")]
    public void A_link_knows_what_the_page_leaves_out()
    {
        Assert.True(RaidCards.Shows(Card(RaidMode.All), 11));
        Assert.False(RaidCards.Shows(Card(RaidMode.Normal), 11));
        Assert.True(RaidCards.Shows(RaidCards.Only(Card(RaidMode.Normal), StandingFilter.Unfinished), 2));
        Assert.False(RaidCards.Shows(RaidCards.Only(Card(RaidMode.Normal), StandingFilter.Unfinished), 1));
        Assert.False(RaidCards.Shows(null, 1));
    }

    [Fact]
    [Trait("Spec", "R-1891")]
    public void An_unread_floor_is_not_told_and_hides_nothing()
    {
        var duty = new DutyRow(5, 5, "Palais des morts", 0, 60, 21, "Deep Dungeons", 5, 0, "the Palace of the Dead") { Floors = [new DutyFloor(200, 7)] };
        Assert.Empty(Duties.Steps(duty, false, null, null, null, Language.French));
        Assert.Equal((0, 200), (Duties.Steps(duty, false, null, _ => false, null, Language.French)[0].Owned, 200));
        var series = Assert.Single(RaidCards.BuildAlone(CollectibleKind.DeepDungeon, [duty]));
        var card = RaidCards.Card(series, "title", true, RaidMode.All, _ => State(false), _ => false, _ => [], Language.French, (_, _) => []);
        Assert.Equal(0, card!.Progress.Total);
        Assert.All(Enum.GetValues<StandingFilter>(), f => Assert.NotNull(RaidCards.Only(card, f)));
    }

    [Fact]
    [Trait("Spec", "R-1893")]
    public void Gemstone_shops_open_from_the_first_rank()
        => Assert.Equal([10u, 20u], Purchases.OpenShops([[10, 11, 11], [20, 21, 22], [30, 0, 0], [0, 0, 0], []]).Order());

    [Fact]
    [Trait("Spec", "R-1893")]
    [Trait("Category", "Adversarial")]
    public void A_rank_that_cannot_be_read_is_no_advice()
    {
        var offer = new ShopOffer("8x", [(Purchases.Gemstone, 8)], "Marchand", "Zone");
        IReadOnlyList<Advice> Of(params ShopOffer[] offers) => Purchases.Of([new WishedItem(5, new UnlockTarget(CollectibleKind.Minion, 7, "Pixie", false), null)], _ => offers, i => i == 5 ? 0 : 100, _ => true, new HashSet<uint>());
        Assert.Empty(Of(offer with { Ranked = true }));
        Assert.Equal(offer, Assert.Single(Of(offer with { Ranked = true }, offer)).Offer); // another shop sells it at once
    }
}

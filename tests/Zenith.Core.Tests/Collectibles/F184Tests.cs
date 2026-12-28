using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F184")]
public sealed class F184Tests
{
    private static readonly StandingRow Row = new(1, "Pixies", 5, 0, [new(1, "Neutre", 150), new(2, "Reconnu", 0)]);

    private static StandingCard Card(int? rank)
        => StandingCards.Card(CollectibleKind.Tribe, Row, rank is { } known ? new Standing(known, 0) : null, false, _ => null, _ => false, [], Language.French);

    [Theory]
    [Trait("Spec", "R-1740")]
    [InlineData(5u, "Alliance Raids (Dawntrail)", CollectibleKind.AllianceRaid)]
    [InlineData(37u, "", CollectibleKind.AllianceRaid)]
    [InlineData(5u, "Normal Raids (Dawntrail)", CollectibleKind.Raid)]
    [InlineData(5u, "Savage Raids (Dawntrail)", CollectibleKind.Raid)]
    [InlineData(5u, null, CollectibleKind.Raid)]
    [InlineData(29u, "", CollectibleKind.Raid)]
    [InlineData(28u, "", CollectibleKind.Trial)]
    public void A_raid_is_in_the_tab_of_its_size(uint type, string? category, CollectibleKind expected) => Assert.Equal(expected, Duties.KindOf(type, category));

    [Fact]
    [Trait("Spec", "R-1740")]
    public void Each_tab_lists_its_own()
    {
        DutyRow[] rows = [F45Data.Duty(1, 5, "Normal Raids (Dawntrail)"), F45Data.Duty(2, 5, "Alliance Raids (Dawntrail)"), F45Data.Duty(3, 37, "")];
        Assert.Equal([1u], Duties.Build(CollectibleKind.Raid, rows, Language.French).Rows.Select(r => r.Id));
        Assert.Equal([2u, 3u], Duties.Build(CollectibleKind.AllianceRaid, rows, Language.French).Rows.Select(r => r.Id));
        Assert.All(RaidCards.Build([.. rows.Select(r => r with { Expansion = 5 })]), s => Assert.Equal(Duties.KindOf(s.Tiers[0].Floors[0].Normal), s.Kind));
    }

    [Fact]
    [Trait("Spec", "R-1741")]
    [Trait("Category", "Adversarial")]
    public void Only_the_wishes_of_an_alliance_move()
    {
        var list = new HashSet<string> { "Raid:2", "Raid:1", "Trial:2", "Raid:x" };
        Assert.True(Wishlist.Move(list, "Raid", "AllianceRaid", id => id == 2));
        Assert.Equal(["AllianceRaid:2", "Raid:1", "Raid:x", "Trial:2"], list.Order(StringComparer.Ordinal));
        Assert.False(Wishlist.Move(list, "Raid", "AllianceRaid", id => id == 2));
    }

    [Fact]
    [Trait("Spec", "R-1742")]
    public void A_single_tier_has_no_tabs()
    {
        RaidTier tier = new("a", []);
        Assert.False(new RaidSeries(5, true, [tier]).Tiered);
        Assert.True(new RaidSeries(5, false, [tier, tier]).Tiered);
    }

    [Fact]
    [Trait("Spec", "R-1743")]
    public void Finished_and_unfinished_share_all_the_cards()
    {
        StandingCard[] all = [Card(1), Card(2), Card(null)];
        Assert.Equal([all[1]], StandingCards.Filter(all, StandingFilter.Finished));
        Assert.Equal([all[0], all[2]], StandingCards.Filter(all, StandingFilter.Unfinished));
        Assert.Equal(all, StandingCards.Filter(all, StandingFilter.All));
    }

    [Theory]
    [Trait("Spec", "R-1743")]
    [Trait("Category", "Adversarial")]
    [InlineData(StandingFilter.Finished)]
    [InlineData(StandingFilter.Unfinished)]
    public void Nothing_known_hides_nothing(StandingFilter filter) => Assert.Equal(2, StandingCards.Filter([Card(null), Card(null)], filter).Count);
}

using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F232: the dungeons of the treasure maps in a tab of their own.</summary>
public sealed class F232Tests
{
    private static readonly DutyRow Aquapole = new(179, 55001, "l'Aquapole", 61808, 60, 9, null, 0, 1, "The Aquapolis");

    private static LootItem Item(uint id, RowStatus status) => new(id, $"i{id}", 1, false, new QuestState(status, string.Empty, new WishLink("Minion", id, null)));

    private static RaidCard Card(bool known, params LootItem[] loot)
        => RaidCards.Card(RaidCards.BuildAlone(CollectibleKind.TreasureDungeon, [Aquapole, F45Data.Duty(1)])[0], "Aquapole", known, RaidMode.All, _ => null, _ => false, _ => loot, Language.French, (_, _) => [])!;

    [Fact]
    [Trait("Spec", "R-2210")]
    public void It_is_beside_the_other_sorts_of_dungeons()
    {
        Assert.Equal("Instance", SubTabs.LeaderOf("TreasureDungeon"));
        Assert.True(TabFamilies.IsFirstLevel("TreasureDungeon"));
        Assert.Equal(TabFamilies.Duties, TabFamilies.Of("TreasureDungeon")!.Id);
        Assert.True(Duties.IsDuty(CollectibleKind.TreasureDungeon));
    }

    [Theory]
    [Trait("Spec", "R-2213")]
    [InlineData(true, "ui/loadingimage/-nowloading_base05.tex")]
    [InlineData(false, null)]
    public void Its_card_has_the_loading_screen_of_its_zone_unless_masked(bool known, string? path)
    {
        var duty = Aquapole with { Image = ZonePicture.Of("-nowloading_base05") };
        var card = RaidCards.Card(RaidCards.BuildAlone(CollectibleKind.TreasureDungeon, [duty])[0], "Aquapole", true, RaidMode.All, _ => null, _ => !known, _ => [], Language.French, (_, _) => [])!;
        Assert.Equal(path, ZonePicture.PathOf(card.Shown.Image));
    }

    [Fact]
    [Trait("Spec", "R-2211")]
    public void Its_loot_tells_how_far_it_is()
    {
        var part = Card(true, Item(1, RowStatus.Owned), Item(2, RowStatus.Missing));
        Assert.Equal((1, 2), part.Progress);
        Assert.NotNull(RaidCards.Only(part, StandingFilter.Unfinished));
        Assert.Null(RaidCards.Only(part, StandingFilter.Finished));
        Assert.NotNull(RaidCards.Only(Card(true, Item(1, RowStatus.Owned)), StandingFilter.Finished));
    }

    [Fact]
    [Trait("Spec", "R-2211")]
    [Trait("Category", "Adversarial")]
    public void Without_anything_to_collect_it_is_never_hidden()
        => Assert.All(Enum.GetValues<StandingFilter>(), f => Assert.NotNull(RaidCards.Only(Card(true), f)));
}

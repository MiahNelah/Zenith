using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F188")]
public sealed class F188Tests
{
    private static readonly DutyRow[] Rows = [F53Data.Variant, F53Data.Deep, F45Data.Duty(1)];

    private static RaidCard Card(CollectibleKind kind, params SideCount[] steps)
        => RaidCards.Card(RaidCards.BuildAlone(kind, Rows)[0], "Donjon", true, RaidMode.All, _ => null, _ => false, _ => [], Language.French, (_, _) => steps)!;

    [Fact]
    [Trait("Spec", "R-1780")]
    public void Each_sort_of_dungeon_has_its_tab()
    {
        Assert.Equal([F53Data.Variant.Id], Duties.Build(CollectibleKind.VariantDungeon, Rows, Language.French).Rows.Select(r => r.Id));
        Assert.Equal([F53Data.Deep.Id], Duties.Build(CollectibleKind.DeepDungeon, Rows, Language.French).Rows.Select(r => r.Id));
        Assert.Equal([1u], Duties.Build(CollectibleKind.Dungeon, Rows, Language.French).Rows.Select(r => r.Id));
        Assert.Equal(3, Duties.Build(CollectibleKind.Instance, Rows, Language.French).Rows.Count);
    }

    [Fact]
    [Trait("Spec", "R-1781")]
    public void A_card_for_each_dungeon()
    {
        var all = RaidCards.BuildAlone(CollectibleKind.VariantDungeon, [F53Data.Variant, F53Data.Variant with { Id = 900 }, F53Data.Deep]);
        Assert.Equal([F53Data.Variant.Id, 900u], all.Select(s => s.Key.Duty));
        Assert.Equal(2, all.Select(s => s.Key).Distinct().Count());
        Assert.All(all, s => Assert.True(s is { Alone: true, ByType: false, Tiered: false }));
    }

    [Fact]
    [Trait("Spec", "R-1781")]
    public void The_steps_of_a_dungeon()
    {
        var variant = Duties.Steps(F53Data.Variant, true, _ => true, null, _ => false, Language.French);
        Assert.Equal((F53Data.Variant.Routes.Count, F53Data.Variant.Routes.Count), (variant[0].Owned, variant[0].Total));
        Assert.Equal((1, F53Data.Variant.Versions.Count + 1), (variant[1].Owned, variant[1].Total));
        var last = F53Data.Deep.Floors.Max(f => f.Floor);
        var deep = Assert.Single(Duties.Steps(F53Data.Deep, false, null, _ => true, null, Language.French));
        Assert.Equal((last, last), (deep.Owned, deep.Total));
        Assert.Equal(0, Assert.Single(Duties.Steps(F53Data.Deep, false, null, _ => false, null, Language.French)).Owned);
    }

    [Fact]
    [Trait("Spec", "R-1781")]
    [Trait("Category", "Adversarial")]
    public void What_cannot_be_read_is_not_told()
    {
        Assert.Empty(Duties.Steps(F53Data.Variant, false, null, null, null, Language.French));
        Assert.Empty(Duties.Steps(F53Data.Deep, false, null, null, null, Language.French));
        Assert.Empty(Card(CollectibleKind.DeepDungeon).Pictures);
    }

    [Fact]
    [Trait("Spec", "R-1784")]
    public void Finished_when_every_step_is()
    {
        var part = Card(CollectibleKind.DeepDungeon, new SideCount("Étages", 50, 200));
        var whole = Card(CollectibleKind.VariantDungeon, new SideCount("Voies", 12, 12), new SideCount("Difficultés", 3, 3));
        Assert.Equal((50, 200), part.Progress);
        Assert.NotNull(RaidCards.Only(part, StandingFilter.Unfinished));
        Assert.Null(RaidCards.Only(part, StandingFilter.Finished));
        Assert.NotNull(RaidCards.Only(whole, StandingFilter.Finished));
        Assert.Null(RaidCards.Only(whole, StandingFilter.Unfinished));
    }
}

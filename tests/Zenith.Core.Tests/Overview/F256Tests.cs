using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

/// <summary>Spec F256: the shortcut over what is in the world.</summary>
[Trait("Feature", "F256")]
public sealed class F256Tests
{
    [Theory]
    [Trait("Spec", "R-2450")]
    [InlineData(0, 0, WorldKind.Other)]
    [InlineData(1, 4, WorldKind.Player)]
    [InlineData(2, 5, WorldKind.Monster)]
    [InlineData(2, 1, WorldKind.Monster)] // a part of one
    [InlineData(2, 2, WorldKind.Other)] // a pet
    [InlineData(2, 3, WorldKind.Other)] // a chocobo
    [InlineData(2, 9, WorldKind.Other)] // a companion of a duty
    [InlineData(3, 0, WorldKind.Person)]
    [InlineData(4, 0, WorldKind.Coffer)]
    [InlineData(5, 0, WorldKind.Other)] // an aetheryte
    [InlineData(6, 0, WorldKind.Node)]
    [InlineData(8, 0, WorldKind.Other)] // a mount
    [InlineData(9, 0, WorldKind.Minion)]
    [InlineData(10, 0, WorldKind.Other)] // a retainer
    [InlineData(12, 0, WorldKind.Other)] // furniture
    public void Only_these_have_something_to_show(byte kind, byte sub, WorldKind expected) => Assert.Equal(expected, WorldTargets.KindOf(kind, sub));

    [Theory]
    [Trait("Spec", "R-2453")]
    [Trait("Category", "Adversarial")]
    [InlineData(WorldKind.Player, 20u, false, true)]
    [InlineData(WorldKind.Player, 10u, false, false)] // oneself
    [InlineData(WorldKind.Player, 20u, true, false)]
    [InlineData(WorldKind.Player, 0u, false, false)]
    [InlineData(WorldKind.Player, WorldTargets.Nobody, false, false)]
    [InlineData(WorldKind.Person, 20u, false, false)]
    [InlineData(WorldKind.Monster, 20u, false, false)]
    [InlineData(WorldKind.Minion, 20u, false, false)]
    public void Only_another_player_is_examined(WorldKind kind, uint entity, bool pvp, bool examined)
        => Assert.Equal(examined, WorldTargets.CanExamine(new WorldTarget(kind, 1, entity), 10, pvp));

    [Fact]
    [Trait("Spec", "R-2455")]
    public void A_coffer_leads_to_its_part_of_the_loot()
    {
        const string Bosses = "RowId,ContentFinderConditionId,FightNo,BNpcNameId\n3,4,2,73\n5,9,1,80\n";
        const string Chests = "RowId,ChestNo,ContentFinderConditionId,MapId,TerritoryTypeId,TreasureId,DungeonBossId,Position\n1,1,4,31,1036,93,3,1;2;3\n2,2,4,31,1036,94,0,1;2;3\n3,1,6,1,1,93,0,1;2;3\n4,1,4,1,1,95,5,1;2;3\n5,1,4,1,1,0,3,1;2;3\n";
        var coffers = Coffers.Parse(Coffers.FromSupplemental(Bosses, Chests));
        Assert.Equal(3, coffers.Count);
        Assert.Equal(2, coffers.PartOf(93, 4));
        Assert.Equal(Loot.Coffers, coffers.PartOf(93, 6)); // the same number elsewhere
        Assert.Equal(Loot.Coffers, coffers.PartOf(94, 4));
        Assert.Equal(Loot.Coffers, coffers.PartOf(95, 4)); // a boss of another duty
        Assert.Null(coffers.PartOf(93, 5));
        Assert.Null(coffers.PartOf(1, 4));
    }

    [Theory]
    [Trait("Spec", "R-2455")]
    [Trait("Category", "Adversarial")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Nothing\n1")]
    public void An_unreadable_file_gives_no_coffer(string? csv) => Assert.Equal(0, Coffers.Parse(csv).Count);
}

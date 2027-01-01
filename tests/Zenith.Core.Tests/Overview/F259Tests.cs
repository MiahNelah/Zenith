using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

/// <summary>Spec F259: the shortcut over a player who rides or has a fashion accessory.</summary>
[Trait("Feature", "F259")]
public sealed class F259Tests
{
    private const uint Self = 10;

    private static string Of(uint entity, uint mount, uint accessory, bool pvp = false, bool examine = true, bool collection = true, WorldKind kind = WorldKind.Player)
        => string.Join(' ', WorldTargets.OfPlayer(new WorldTarget(kind, 1, entity, mount, accessory), Self, pvp, examine, collection));

    [Theory]
    [Trait("Spec", "R-2480")]
    [InlineData(20u, 0u, 0u, "Examine")]
    [InlineData(20u, 5u, 0u, "Examine Mount")]
    [InlineData(20u, 0u, 7u, "Examine Accessory")]
    [InlineData(20u, 5u, 7u, "Examine Mount Accessory")]
    [InlineData(Self, 5u, 7u, "Mount Accessory")]
    [InlineData(Self, 0u, 0u, "")]
    [InlineData(WorldTargets.Nobody, 5u, 0u, "Mount")] // cannot be examined
    public void A_player_has_these_things_to_open(uint entity, uint mount, uint accessory, string expected) => Assert.Equal(expected, Of(entity, mount, accessory));

    [Theory]
    [Trait("Spec", "R-2480")]
    [InlineData(true, false, "Examine")]
    [InlineData(false, true, "Mount Accessory")]
    [InlineData(false, false, "")]
    public void Each_follows_its_box_of_the_settings(bool examine, bool collection, string expected) => Assert.Equal(expected, Of(20, 5, 7, examine: examine, collection: collection));

    [Theory]
    [Trait("Spec", "R-2480")]
    [Trait("Category", "Adversarial")]
    [InlineData(WorldKind.Player, true)]
    [InlineData(WorldKind.Person, false)]
    [InlineData(WorldKind.Monster, false)]
    [InlineData(WorldKind.Other, false)]
    public void Nothing_in_pvp_nor_for_what_is_not_a_player(WorldKind kind, bool pvp) => Assert.Equal(string.Empty, Of(20, 5, 7, pvp, kind: kind));
}

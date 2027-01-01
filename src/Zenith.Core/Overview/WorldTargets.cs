namespace Zenith.Core.Overview;

public enum WorldKind
{
    /// <summary>Pets, retainers, aetherytes, furniture and all the rest: nothing opens.</summary>
    Other,
    Player,
    Monster,
    Person,
    Coffer,
    Node,
    Minion,
}

/// <summary>R-2450: what the mouse is on in the world. <see cref="Id"/>: its row in the sheet of its kind; <see cref="Entity"/>: its number for the game, for a player.</summary>
/// <param name="Mount">R-2480: what a player rides, 0 for none.</param>
/// <param name="Accessory">R-2480: the fashion accessory of a player, 0 for none.</param>
/// <param name="Name">R-2481: that of a player, only shown in the question.</param>
/// <param name="Job">R-2481: that of a player, for the icon of its line.</param>
public readonly record struct WorldTarget(WorldKind Kind, uint Id, uint Entity, uint Mount = 0, uint Accessory = 0, string? Name = null, uint Job = 0);

/// <summary>R-2480: what the shortcut may open about a player, in the order of the question.</summary>
public enum PlayerSide
{
    Examine,
    Mount,
    Accessory,
}

/// <summary>Spec F256.</summary>
public static class WorldTargets
{
    /// <summary>What the server does not know.</summary>
    public const uint Nobody = 0xE000_0000;

    /// <param name="kind">ObjectKind of the game.</param>
    /// <param name="sub">BattleNpcSubKind of the game: pets, chocobos and the companions of a duty are not monsters.</param>
    public static WorldKind KindOf(byte kind, byte sub) => kind switch
    {
        1 => WorldKind.Player,
        2 when sub is 0 or 1 or 5 => WorldKind.Monster,
        3 => WorldKind.Person,
        4 => WorldKind.Coffer,
        6 => WorldKind.Node,
        9 => WorldKind.Minion,
        _ => WorldKind.Other,
    };

    /// <summary>R-2453: another player that the game knows, where the game lets players be examined.</summary>
    public static bool CanExamine(WorldTarget target, uint self, bool pvp)
        => target.Kind == WorldKind.Player && target.Entity is not 0 and not Nobody && target.Entity != self && !pvp;

    /// <summary>R-2480: what there is to open about a player, oneself included; nothing in PvP.</summary>
    /// <param name="examine">The players are checked in the settings.</param>
    /// <param name="collection">The collection elements are.</param>
    public static IReadOnlyList<PlayerSide> OfPlayer(WorldTarget target, uint self, bool pvp, bool examine, bool collection)
    {
        var sheets = collection && !pvp && target.Kind == WorldKind.Player;
        var sides = new List<PlayerSide>();
        if (examine && CanExamine(target, self, pvp))
        {
            sides.Add(PlayerSide.Examine);
        }

        if (sheets && target.Mount != 0)
        {
            sides.Add(PlayerSide.Mount);
        }

        if (sheets && target.Accessory != 0)
        {
            sides.Add(PlayerSide.Accessory);
        }

        return sides;
    }
}

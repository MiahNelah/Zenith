namespace Zenith.Core.Overview;

/// <summary>R-2460: what the shortcut opens under the mouse, in the order of the settings. The names are saved.</summary>
public enum HoverKind
{
    Item,

    /// <summary>Mounts, minions, accessories, glasses and spells, in the windows of the game; minions, and the mount and the accessory of a player, in the world.</summary>
    Collection,

    /// <summary>The lines and the cards of Zenith.</summary>
    Line,
    Person,
    Monster,

    /// <summary>A monster that is a beast of the beastmaster.</summary>
    Beast,
    Player,
    Node,
    Coffer,
}

/// <summary>Spec F257.</summary>
public static class HoverKinds
{
    public static IReadOnlyList<HoverKind> All { get; } = Enum.GetValues<HoverKind>();

    /// <param name="off">What the player has unchecked: a kind added later is on.</param>
    public static bool Has(IReadOnlySet<string> off, HoverKind kind)
    {
        ArgumentNullException.ThrowIfNull(off);
        return !off.Contains(kind.ToString());
    }

    /// <summary>R-2461: the sheet that a monster opens, <see cref="HoverKind.Monster"/> or <see cref="HoverKind.Beast"/>; null for none. That of the monster leads to the beast.</summary>
    public static HoverKind? OfMonster(IReadOnlySet<string> off, bool beast)
        => Has(off, HoverKind.Monster) ? HoverKind.Monster : beast && Has(off, HoverKind.Beast) ? HoverKind.Beast : null;
}

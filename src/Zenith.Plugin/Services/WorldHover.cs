using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using Zenith.Core.Overview;

namespace Zenith.Services;

/// <summary>
/// Spec R-2450, asked for by the user on 2026-12-30: what the mouse is on in the world. The only class that uses <see cref="ITargetManager"/>,
/// for this one reading: the target of the player is never read nor changed.
/// </summary>
internal sealed class WorldHover(ITargetManager targets)
{
    public WorldTarget Read()
        => targets.MouseOverTarget is not { } under ? default
            : WorldTargets.KindOf((byte)under.ObjectKind, under.SubKind) is var kind && kind == WorldKind.Monster
                ? new WorldTarget(kind, under is ICharacter monster ? monster.NameId : 0, 0)
                : new WorldTarget(kind, under.BaseId, under.EntityId);
}

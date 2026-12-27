using System.Numerics;
using Dalamud.Plugin.Services;

namespace Zenith.Services;

/// <summary>R-1685: where the player put the notices of the game, only read.</summary>
internal sealed class NoticePlace(IGameGui gui)
{
    public (Vector2 Position, Vector2 Size)? Read()
        => gui.GetAddonByName("_Notification") is { IsNull: false } notices ? (notices.Position, notices.ScaledSize) : null;
}

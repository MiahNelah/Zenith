using Zenith.Core.Outfits;

namespace Zenith.Core.Overview;

/// <summary>Spec R-1701: the item that a right click of the game is about.</summary>
public static class MenuItems
{
    private const uint FirstEventItem = 2_000_000;

    /// <param name="told">What the window that opened the menu says: 0 for no item, null when it says nothing.</param>
    /// <param name="hovered">The item under the mouse, as the game gives it; 0 for none.</param>
    /// <returns>The item without its quality, 0 for none.</returns>
    public static uint Of(uint? told, ulong hovered) => (told ?? hovered) is var raw && raw < FirstEventItem ? ItemIds.Normalize((uint)raw) : 0;
}

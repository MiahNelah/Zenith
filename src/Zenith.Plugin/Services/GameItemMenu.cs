using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Plugin.Services;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Game;
using Zenith.Ui;

namespace Zenith.Services;

/// <summary>
/// Spec F180: an entry in the game's own item menus, asked for by the user on 2026-12-27. The only class that uses
/// <see cref="IContextMenu"/>; the entry only opens a window of the plugin.
/// </summary>
internal sealed class GameItemMenu : IDisposable
{
    private readonly IContextMenu menus;
    private readonly IGameGui gui;
    private readonly Func<uint, bool> known;
    private readonly Action<uint> open;

    public GameItemMenu(IContextMenu menus, IGameGui gui, Func<uint, bool> known, Action<uint> open)
    {
        (this.menus, this.gui, this.known, this.open) = (menus, gui, known, open);
        menus.OnMenuOpened += Opened;
    }

    public void Dispose() => menus.OnMenuOpened -= Opened;

    private void Opened(IMenuOpenedArgs args)
    {
        var item = args.Target is MenuTargetInventory held
            ? MenuItems.Of(held.TargetItem?.ItemId ?? 0, 0)
            : MenuItems.Of(GameStateReader.MenuItem(args.AddonName) is var told && told == GameStateReader.Unsaid ? null : told, gui.HoveredItem);
        if (item != 0 && known(item))
        {
            args.AddMenuItem(new MenuItem { Name = L.T(Text.MenuSheet), PrefixChar = 'Z', OnClicked = _ => open(item) });
        }
    }
}

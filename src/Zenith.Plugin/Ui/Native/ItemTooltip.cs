using System.Numerics;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using Lumina.Text.ReadOnly;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;
using DetailKind = FFXIVClientStructs.FFXIV.Client.Enums.DetailKind;

namespace Zenith.Ui.Native;

/// <summary>
/// Spec F217: in the tooltip of the game, the description of a container starts with how much of what it holds is obtained, and a bar.
/// Spec F218: the name of an item has the star it has in the shops.
/// R-2071: the only class that changes this tooltip: these two texts, before the game lays it out, and the bar of the plugin next to it.
/// </summary>
internal sealed unsafe class ItemTooltip : IDisposable
{
    private const string Window = "ItemDetail";
    private const string Actions = "ActionDetail";
    private const uint HighQuality = 1_000_000;
    private const float WordsHeight = 16f;
    private const float BarTop = 18f;
    private const float BarHeight = 6f;
    private const float CountWidth = 90f;
    private const float Shortest = 160f;

    private readonly IAddonLifecycle windows;
    private readonly IGameGui gui;
    private readonly IPluginLog log;
    private readonly Func<bool> wanted;
    private readonly Func<bool> ready;
    private readonly Func<uint, SideCount?> held;
    private readonly Func<uint, string?> description;
    private readonly Func<uint, string?> name;
    private readonly Func<uint, NameMark> mark;
    private ResNode? place;
    private TextNode? label;
    private TextNode? count;
    private StyledBar? bar;
    private SideCount? shown; // null for no bar
    private bool written; // the bar has no room: the count is written
    private bool failed;
    private Dalamud.Game.NativeWrapper.AtkUnitBasePtr window; // the tooltip of the game
    private Dalamud.Game.NativeWrapper.AtkUnitBasePtr actions; // the one of the actions
    private bool actionsThere;
    private bool there; // it has been shown, and still exists

    /// <param name="ready">The nodes of the plugin can be made.</param>
    /// <param name="held">Null for what is not a container, or holds nothing that is followed.</param>
    /// <param name="description">Of an item, in the language of the game.</param>
    /// <param name="name">Likewise.</param>
    /// <param name="mark">R-2080: the star of an item, with the settings.</param>
    public ItemTooltip(IAddonLifecycle windows, IGameGui gui, IPluginLog log, Func<bool> wanted, Func<bool> ready, Func<uint, SideCount?> held, Func<uint, string?> description,
        Func<uint, string?> name, Func<uint, NameMark> mark)
    {
        (this.windows, this.gui, this.log, this.wanted, this.ready, this.held, this.description, this.name, this.mark) = (windows, gui, log, wanted, ready, held, description, name, mark);
        windows.RegisterListener(AddonEvent.PreRequestedUpdate, Window, OnText);
        windows.RegisterListener(AddonEvent.PostRequestedUpdate, Window, OnPlaced);
        windows.RegisterListener(AddonEvent.PreFinalize, Window, OnClose);
        windows.RegisterListener(AddonEvent.PreRequestedUpdate, Actions, OnAction);
        windows.RegisterListener(AddonEvent.PreFinalize, Actions, OnActionClose);
    }

    /// <summary>R-2440: the tooltip of an item is on the screen.</summary>
    public bool Shown => there && window.IsVisible;

    /// <summary>R-2443: what the game's tooltip of actions is about, with the number of the pair for glasses and of the action for a spell; 0 for the rest, or when it is not on the screen.</summary>
    public (Core.Collectibles.CollectibleKind Kind, uint Id) Action
        => !actionsThere || !actions.IsVisible || gui.HoveredAction is not { ActionId: not 0 } action ? (default, 0) : (DetailKind)(int)action.DetailKind switch
        {
            DetailKind.Mount => (Core.Collectibles.CollectibleKind.Mount, action.ActionId),
            DetailKind.Companion => (Core.Collectibles.CollectibleKind.Minion, action.ActionId),
            DetailKind.Ornament => (Core.Collectibles.CollectibleKind.FashionAccessory, action.ActionId),
            DetailKind.Glasses => (Core.Collectibles.CollectibleKind.Facewear, action.ActionId),
            DetailKind.Action => (Core.Collectibles.CollectibleKind.BlueMagic, action.ActionId),
            _ => (default, 0),
        };

    /// <summary>R-2440: as the game gives it; the last one may stay once the mouse has left it.</summary>
    public ulong Hovered => gui.HoveredItem;

    /// <summary>R-2470: the name of the glamour of the item shown, empty for none. Only read.</summary>
    public string Glamour
    {
        get
        {
            var detail = Shown ? (AddonItemDetail*)window.Address : null;
            return detail == null ? string.Empty : new ReadOnlySeStringSpan(detail->GlamourItemName.AsSpan()).ExtractText();
        }
    }

    /// <summary>On the game's thread. The game writes the text again at the next item.</summary>
    public void Dispose()
    {
        windows.UnregisterListener(OnText);
        windows.UnregisterListener(OnPlaced);
        windows.UnregisterListener(OnClose);
        windows.UnregisterListener(OnAction);
        windows.UnregisterListener(OnActionClose);
        Remove();
    }

    private void OnAction(AddonEvent type, AddonArgs args) => (actions, actionsThere) = (args.Addon, true);

    private void OnActionClose(AddonEvent type, AddonArgs args) => actionsThere = false;

    private void OnClose(AddonEvent type, AddonArgs args)
    {
        there = false;
        Remove(); // before the nodes it hangs on
    }

    private void Remove()
    {
        place?.Dispose();
        (place, label, count, bar) = (null, null, null, null);
    }

    private void Fail(Exception e)
    {
        failed = true; // not at every item
        shown = null;
        log.Error(e, "The tooltips no longer have a star nor a bar.");
        Remove();
    }

    private void OnText(AddonEvent type, AddonArgs args)
    {
        shown = null;
        (window, there) = (args.Addon, true);
        if (failed || args is not AddonRequestedUpdateArgs { StringArrayData: not 0 } update || Hovered is not (> 0 and < 2 * HighQuality and var hovered))
        {
            return;
        }

        try
        {
            var item = (uint)(hovered % HighQuality);
            var texts = ((StringArrayData**)update.StringArrayData)[(int)StringArrayType.ItemDetail];
            if (texts != null)
            {
                Star(texts, item);
                Describe(texts, item);
            }
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    /// <summary>R-2080: the first text is the name; the one of the item before may still be there.</summary>
    private void Star(StringArrayData* texts, uint item)
    {
        if (texts->Size <= 0)
        {
            return;
        }

        var text = texts->StringArray[0].AsSpan();
        var bare = NameMarks.Bare(text);
        if (bare.IsEmpty || !TextCounts.Shows(new ReadOnlySeStringSpan(bare).ExtractText(), name(item)))
        {
            return;
        }

        var mine = NameMarks.Of(bare, mark(item)) ?? bare.ToArray();
        if (!text.SequenceEqual(mine))
        {
            Write(texts, 0, mine);
        }
    }

    /// <summary>R-2070.</summary>
    private void Describe(StringArrayData* texts, uint item)
    {
        if (!wanted() || held(item) is not { Total: > 0 } told || description(item) is not { Length: > 0 } words)
        {
            return;
        }

        for (var i = 0; i < texts->Size; i++)
        {
            var text = texts->StringArray[i].AsSpan();
            if (text.IsEmpty)
            {
                continue;
            }

            var bare = TextCounts.Bare(text);
            if (!TextCounts.Shows(new ReadOnlySeStringSpan(bare).ExtractText(), words))
            {
                continue;
            }

            var mine = written ? TextCounts.Of(bare, told.Owned, told.Total) : TextCounts.Room(bare);
            if (!text.SequenceEqual(mine))
            {
                Write(texts, i, mine);
            }

            shown = told;
            return;
        }
    }

    /// <summary>The game keeps its own copy, up to the zero; it is about to read it.</summary>
    private static void Write(StringArrayData* texts, int index, byte[] text) => texts->SetValue(index, [.. text, 0], false, true, true);

    /// <summary>As the text of the game around it: without a shadow.</summary>
    private static TextNode Words(ResNode parent, AlignmentType side)
    {
        var node = new TextNode { FontSize = 12, TextColor = Inks.White, TextFlags = TextFlags.None, AlignmentType = side };
        node.AttachNode(parent);
        return node;
    }

    /// <summary>R-2072: the game has placed the description, whose first lines are the room of the bar.</summary>
    private void OnPlaced(AddonEvent type, AddonArgs args)
    {
        if (failed || (shown is null && place is null))
        {
            return;
        }

        try
        {
            var window = (AddonItemDetail*)args.Addon.Address;
            var text = window == null ? null : window->DescriptionText;
            if (shown is null || text == null || !ready())
            {
                place?.IsVisible = false;
                return;
            }

            var told = text->NodeText.AsSpan();
            written = !TextCounts.Begins(told); // another plugin wrote before it: the count is for the next update
            if (!TextCounts.HasRoom(told))
            {
                place?.IsVisible = false;
                return;
            }

            if (place is null || label is null || count is null || bar is null)
            {
                place = new ResNode();
                label = Words(place, AlignmentType.Left);
                count = Words(place, AlignmentType.Right);
                bar = new StyledBar();
                bar.AttachNode(place);
                place.AttachNode(text, NodePosition.AfterTarget);
            }

            var width = Math.Max(Shortest, text->Width);
            place.Position = new Vector2(text->X, text->Y);
            place.Size = new Vector2(width, BarTop + BarHeight);
            label.Size = new Vector2(width - CountWidth, WordsHeight);
            label.String = shown.Label;
            count.Position = new Vector2(width - CountWidth, 0f);
            count.Size = new Vector2(CountWidth, WordsHeight);
            count.String = $"{shown.Owned} / {shown.Total}";
            count.TextColor = shown.Done ? Inks.Green : Inks.White; // R-2221
            bar.Position = new Vector2(0f, BarTop);
            bar.Size = new Vector2(width, BarHeight);
            bar.Sync();
            bar.Progress = shown.Ratio;
            place.IsVisible = true;
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }
}

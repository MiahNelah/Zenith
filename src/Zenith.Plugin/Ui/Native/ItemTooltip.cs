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

namespace Zenith.Ui.Native;

/// <summary>
/// Spec F217: in the tooltip of the game, the description of a container starts with how much of what it holds is obtained, and a bar.
/// R-2071: the only class that changes this tooltip: this text, before the game lays it out, and the bar of the plugin next to it.
/// </summary>
internal sealed unsafe class ItemTooltip : IDisposable
{
    private const string Window = "ItemDetail";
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
    private ResNode? place;
    private TextNode? label;
    private TextNode? count;
    private StyledBar? bar;
    private SideCount? shown; // null for no bar
    private bool written; // the bar has no room: the count is written
    private bool failed;

    /// <param name="ready">The nodes of the plugin can be made.</param>
    /// <param name="held">Null for what is not a container, or holds nothing that is followed.</param>
    /// <param name="description">Of an item, in the language of the game.</param>
    public ItemTooltip(IAddonLifecycle windows, IGameGui gui, IPluginLog log, Func<bool> wanted, Func<bool> ready, Func<uint, SideCount?> held, Func<uint, string?> description)
    {
        (this.windows, this.gui, this.log, this.wanted, this.ready, this.held, this.description) = (windows, gui, log, wanted, ready, held, description);
        windows.RegisterListener(AddonEvent.PreRequestedUpdate, Window, OnText);
        windows.RegisterListener(AddonEvent.PostRequestedUpdate, Window, OnPlaced);
        windows.RegisterListener(AddonEvent.PreFinalize, Window, OnClose);
    }

    /// <summary>On the game's thread. The game writes the text again at the next item.</summary>
    public void Dispose()
    {
        windows.UnregisterListener(OnText);
        windows.UnregisterListener(OnPlaced);
        windows.UnregisterListener(OnClose);
        Remove();
    }

    private void OnClose(AddonEvent type, AddonArgs args) => Remove(); // before the nodes it hangs on

    private void Remove()
    {
        place?.Dispose();
        (place, label, count, bar) = (null, null, null, null);
    }

    private void Fail(Exception e)
    {
        failed = true; // not at every item
        shown = null;
        log.Error(e, "The tooltips no longer have a bar.");
        Remove();
    }

    private void OnText(AddonEvent type, AddonArgs args)
    {
        shown = null;
        if (failed || !wanted() || args is not AddonRequestedUpdateArgs { StringArrayData: not 0 } update || gui.HoveredItem is not (> 0 and < 2 * HighQuality and var hovered))
        {
            return;
        }

        try
        {
            var item = (uint)(hovered % HighQuality);
            if (held(item) is not { Total: > 0 } told || description(item) is not { Length: > 0 } words)
            {
                return;
            }

            var texts = ((StringArrayData**)update.StringArrayData)[(int)StringArrayType.ItemDetail];
            for (var i = 0; texts != null && i < texts->Size; i++)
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
                    texts->SetValue(i, [.. mine, 0], false, true, true); // the game keeps its own copy; it is about to read it
                }

                shown = told;
                return;
            }
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    /// <summary>As the text of the game around it: without a shadow.</summary>
    private static TextNode Words(ResNode parent, AlignmentType side)
    {
        var node = new TextNode { FontSize = 12, TextColor = Labels.White, TextFlags = TextFlags.None, AlignmentType = side };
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
            count.TextColor = shown.Done ? Labels.Green : Labels.White;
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

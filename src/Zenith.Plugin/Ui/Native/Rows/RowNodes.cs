using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;

namespace Zenith.Ui.Native;

/// <summary>
/// Spec R-330: the hover and click area over the icon and the name of the selected set's header: item tooltip,
/// item menu on right click (R-326). List lines carry both themselves (R-345).
/// </summary>
internal sealed class ItemZoneNode : CollisionNode
{
    public ItemZoneNode() => ItemMenu.Attach(this, () => Target?.Invoke(), click: () => Click, other: () => RightClick);

    /// <summary>R-770: a left click, null for none.</summary>
    public Action? Click
    {
        get;
        set
        {
            field = value;
            ShowClickableCursor = value is not null;
        }
    }

    public Func<MenuTarget?>? Target { get; set; }

    /// <summary>R-2330: a right click where there is no item.</summary>
    public Action? RightClick { get; set; }

    public void SetTooltip(uint itemId, string text)
    {
        ItemTooltip = itemId;
        TextTooltip = itemId == 0 ? text : string.Empty;
    }
}

/// <summary>Spec R-536: one stage of a relic line, only drawn: the mouse acts on the line.</summary>
internal sealed class StepDotNode : TextNode
{
    public const float Pitch = 15f;

    public StepDotNode() => AlignmentType = AlignmentType.Center;

    public void Show(bool? owned)
    {
        IsVisible = owned is not null;
        String = owned == true ? "●" : "○";
        TextColor = owned == true ? Inks.Green : Inks.Grey;
    }
}

/// <summary>Spec R-904: the high lines of outfit sets and pieces, whose texts may take two lines.</summary>
internal static class TwoLines
{
    public const float Height = 40f;
    private const float IconSide = 36f;
    private const float TextStart = 26f + IconSide + 6f;

    public static TextNode Name(NodeBase parent) => Text(parent, 12);

    public static TextNode Detail(NodeBase parent) => Text(parent, 11);

    private static TextNode Text(NodeBase parent, uint size)
    {
        var node = new TextNode { TextFlags = TextFlags.WordWrap | TextFlags.MultiLine | TextFlags.Ellipsis, AlignmentType = AlignmentType.Left, FontSize = size, LineSpacing = size + 4 };
        node.AttachNode(parent);
        return node;
    }

    /// <summary>Places the wish box and the icon.</summary>
    public static void Arrange(NodeBase row, NodeBase wish, NodeBase icon)
    {
        wish.Size = new Vector2(22f, row.Height);
        wish.Position = new Vector2(1f, 0f);
        icon.Size = new Vector2(IconSide, IconSide);
        icon.Position = new Vector2(26f, (row.Height - IconSide) / 2f);
    }

    public static IReadOnlyList<PlacedColumn> Columns(IReadOnlyList<ListColumn> columns, float width) => ListColumns.Place(columns, TextStart, width);

    /// <summary>R-902: a text per column, in their order.</summary>
    public static void Place(IReadOnlyList<ListColumn> columns, float width, float height, params TextNode[] texts)
    {
        foreach (var (text, (_, x, room)) in texts.Zip(Columns(columns, width)))
        {
            text.Position = new Vector2(x, 0f);
            text.Size = new Vector2(room, height);
        }
    }
}

/// <summary>Spec R-315: the wish box, as a clickable star: yellow when wished, grey otherwise.</summary>
internal sealed class WishStarNode : TextNode
{
    public WishStarNode()
    {
        String = "★";
        FontSize = 18;
        AlignmentType = AlignmentType.Center;
        TextColor = Inks.Faint;
        ShowClickableCursor = true; // R-469
        AddEvent(AtkEventType.MouseClick, () =>
        {
            if (IsVisible)
            {
                SetValueSilent(!IsChecked);
                OnToggle?.Invoke(IsChecked);
            }
        });
    }

    public Action<bool>? OnToggle { get; set; }

    public bool IsChecked { get; private set; }

    public void SetValueSilent(bool on)
    {
        IsChecked = on;
        TextColor = on ? Inks.Yellow : Inks.Faint;
    }
}

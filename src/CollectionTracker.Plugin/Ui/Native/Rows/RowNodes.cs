using System.Numerics;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;

namespace CollectionTracker.Ui.Native;

/// <summary>
/// Spec R-330: the hover and click area over the icon and the name of the selected set's header: item tooltip,
/// item menu on right click (R-326). List lines carry both themselves (R-345).
/// </summary>
internal sealed class ItemZoneNode : CollisionNode
{
    public ItemZoneNode() => ItemMenu.Attach(this, () => Target?.Invoke(), click: () => Click);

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
        TextColor = owned == true ? Labels.Green : Labels.Grey;
    }
}

/// <summary>An entry of the side bar (R-270). <see cref="Current"/>: the page shown.</summary>
internal sealed record NavEntry(string Id, string Label, bool Current)
{
    /// <summary>R-724: a line between two groups, never chosen.</summary>
    public bool IsSeparator { get; init; }

    /// <summary>R-1250: under the entry above.</summary>
    public bool Under { get; init; }

    /// <summary>R-1261: whether those under it are hidden, null when there is none.</summary>
    public bool? Folded { get; init; }

    public Action<string>? Fold { get; init; }
}

internal sealed class NavRowNode : ListItemNode<NavEntry>, IListItemNode
{
    private readonly TextNode label;
    private readonly HorizontalLineNode line; // R-724
    private readonly VerticalLineNode branch; // R-1250
    private readonly uint size;
    private readonly TextNode arrow; // R-1261
    private const float ArrowRoom = 22f;

    public NavRowNode()
    {
        line = new HorizontalLineNode { IsVisible = false };
        line.AttachNode(this);
        branch = new VerticalLineNode { Size = new Vector2(ItemHeight, 4f), Origin = new Vector2(ItemHeight / 2f, 2f), Position = new Vector2(14f - (ItemHeight / 2f), (ItemHeight / 2f) - 2f), IsVisible = false }; // turned, see NativeSeparator.Vertical
        branch.AttachNode(this);
        label = new TextNode { TextFlags = TextFlags.Ellipsis, AlignmentType = AlignmentType.Left };
        label.AttachNode(this);
        size = label.FontSize;
        arrow = new TextNode { FontSize = 12, AlignmentType = AlignmentType.Center, TextColor = Labels.Grey, ShowClickableCursor = true, IsVisible = false };
        arrow.AddEvent(AtkEventType.MouseClick, () =>
        {
            if (ItemData is { Folded: not null } row)
            {
                row.Fold?.Invoke(row.Id);
            }
        });
        arrow.AttachNode(this); // last: over the line
    }

    public static float ItemHeight => 24f;

    protected override void SetNodeData(NavEntry itemData)
    {
        label.String = itemData.Label;
        label.TextColor = itemData.Under && !itemData.Current ? Labels.Grey : Labels.White; // R-916: the highlight tells the current one
        label.FontSize = itemData.Under ? size - 1 : size;
        branch.IsVisible = itemData.Under;
        arrow.IsVisible = itemData.Folded is not null;
        arrow.String = itemData.Folded == true ? "▶" : "▼";
        arrow.TextTooltip = itemData.Folded is { } closed ? L.T(closed ? Text.Unfold : Text.Fold) : string.Empty;
        Place(itemData);
        IsSelected = itemData.Current;
        label.IsVisible = !itemData.IsSeparator;
        line.IsVisible = itemData.IsSeparator;
        EnableHighlight = !itemData.IsSeparator;
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Place(ItemData);
        line.Size = new Vector2(Math.Max(20f, Width - 8f), 4f);
        line.Position = new Vector2(2f, (Height - 4f) / 2f);
    }

    private void Place(NavEntry? entry)
    {
        var start = entry?.Under == true ? 24f : 6f;
        var end = entry?.Folded is null ? 2f : ArrowRoom;
        arrow.Position = new Vector2(Width - ArrowRoom, 0f);
        arrow.Size = new Vector2(ArrowRoom, Height);
        label.Position = new Vector2(start, 0f);
        label.Size = new Vector2(Math.Max(20f, Width - start - end), Height);
    }
}

/// <summary>R-303, R-840: what a piece of an outfit does.</summary>
internal sealed record PieceActions(Action<PieceRow, bool> Wish, Action<PieceRow> Show);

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
        TextColor = Labels.Faint;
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
        TextColor = on ? Labels.Yellow : Labels.Faint;
    }
}

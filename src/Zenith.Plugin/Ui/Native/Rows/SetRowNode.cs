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
/// Spec R-285, R-359: one outfit set on two lines: wish box and icon, the name on the whole width, then the pieces
/// (yellow: some are to store, R-36) and the state, smaller.
/// </summary>
internal sealed class OutfitLayout(Action<SetRow, bool> toggle)
{
    public Action<SetRow, bool> Toggle => toggle;

    /// <summary>R-1660: another list when they change.</summary>
    public IReadOnlyList<ListColumn> Columns { get; set; } = OutfitColumns.Sets;
}

internal sealed class SetRowNode : ListItemNode<SetRow>, IListItemNode
{
    private readonly WishStarNode wish;
    private readonly IconImageNode icon;
    private readonly TextNode name;
    private readonly TextNode pieces;
    private readonly TextNode status;
    private readonly List<TextNode> cells = []; // R-1660
    private readonly CategoryTextNode category;
    private readonly HorizontalLineNode categoryLine;

    public SetRowNode()
    {
        wish = new WishStarNode { OnToggle = OnWish };
        wish.AttachNode(this);
        icon = new IconImageNode { FitTexture = true };
        icon.AttachNode(this);
        name = TwoLines.Name(this);
        pieces = TwoLines.Detail(this);
        status = TwoLines.Detail(this);
        category = new CategoryTextNode { IsVisible = false }; // R-531
        category.AttachNode(this);
        categoryLine = new HorizontalLineNode { IsVisible = false };
        categoryLine.AttachNode(this);
        ItemMenu.Attach(this, () => ItemData is { IsHeader: false, Masked: false } row ? new MenuTarget(row.SetId, row.Name) : null); // R-345
    }

    public static float ItemHeight => TwoLines.Height;

    protected override void SetNodeData(SetRow itemData)
    {
        var header = itemData.IsHeader; // R-531
        category.IsVisible = header;
        categoryLine.IsVisible = header;
        name.IsVisible = !header;

        EnableHighlight = !header && !itemData.Masked; // R-933
        if (header)
        {
            foreach (var node in (NodeBase[])[wish, icon, pieces, status, .. cells])
            {
                node.IsVisible = false;
            }

            category.String = itemData.Name;
            ItemTooltip = 0;
            TextTooltip = string.Empty;
            IsSelected = false;
            arranged = null;
            return;
        }

        wish.IsVisible = itemData.Wish != WishState.None;
        wish.SetValueSilent(itemData.Wish == WishState.On);
        wish.TextTooltip = itemData.Wish == WishState.None ? string.Empty : L.T(itemData.Wish == WishState.On ? Text.RemoveFromWishlist : Text.AddToWishlist);
        icon.IsVisible = !itemData.Masked;
        icon.IconId = itemData.Icon;
        ItemTooltip = itemData.Masked ? 0 : itemData.SetId; // R-302, R-345: the set is an item
        name.String = itemData.Name;
        nameColor ??= name.TextColor;
        name.TextColor = itemData is { Coloured: true, Followed: true, Masked: false } ? Labels.ColorOf(itemData.Completion) : nameColor.Value; // R-1210
        TextTooltip = itemData is { Coloured: true, Followed: true, Masked: false } ? Labels.Of(itemData.Completion) : string.Empty;
        pieces.String = itemData.Pieces; // R-921: only their number when not followed
        pieces.TextColor = itemData.ToStore > 0 ? Labels.Yellow : Labels.Grey;
        status.String = itemData.Followed && !itemData.Coloured ? Labels.Of(itemData.Completion) : string.Empty; // R-921
        status.TextColor = Labels.ColorOf(itemData.Completion);
        IsSelected = itemData.Selected; // R-330
        Arrange();
        ShowCells(itemData);
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        TwoLines.Arrange(this, wish, icon);
        arranged = null;
        Arrange();
        category.Position = new Vector2(4f, Math.Max(0f, Height - 28f));
        categoryLine.Size = new Vector2(Math.Max(40f, Width - 8f), 4f);
        categoryLine.Position = new Vector2(2f, Height - 5f);
    }

    private Vector4? nameColor;
    private IReadOnlyList<ListColumn>? arranged;

    private IReadOnlyList<ListColumn> Columns => (ReferenceData as OutfitLayout)?.Columns ?? OutfitColumns.Sets;

    /// <summary>R-904, R-1660: a text for each column shown.</summary>
    private void Arrange()
    {
        var columns = Columns;
        if (ReferenceEquals(columns, arranged))
        {
            return;
        }

        arranged = columns;
        pieces.IsVisible = status.IsVisible = false;
        var used = 0;
        TextNode NodeOf(ListColumn column)
        {
            if (column.Kind == ListColumnKind.Name)
            {
                return name;
            }

            if (column.Kind == ListColumnKind.Status || column.Heading == Text.ColumnPieces)
            {
                var own = column.Kind == ListColumnKind.Status ? status : pieces;
                own.IsVisible = true;
                return own;
            }

            if (used == cells.Count)
            {
                cells.Add(TwoLines.Detail(this));
            }

            var cell = cells[used++];
            cell.IsVisible = true;
            cell.AlignmentType = column.Answer ? AlignmentType.Center : column.Right ? AlignmentType.Right : AlignmentType.Left;
            return cell;
        }

        TwoLines.Place(columns, Width, Height, [.. columns.Select(NodeOf)]);
        for (var i = used; i < cells.Count; i++)
        {
            cells[i].String = string.Empty; // the game may ignore that it is hidden (R-870)
            cells[i].IsVisible = false;
        }
    }

    private void ShowCells(SetRow row)
    {
        var used = 0;
        foreach (var column in Columns.Where(c => c.Kind == ListColumnKind.Cell && c.Heading != Text.ColumnPieces))
        {
            var text = row.Cells.ElementAtOrDefault(column.Cell) ?? string.Empty;
            var node = cells[used++];
            node.String = !column.Answer || text.Length == 0 ? text : L.T(text == ItemFilters.Yes ? Text.AnswerYes : Text.AnswerNo);
            node.TextColor = column.Answer && text == ItemFilters.Yes ? Labels.Green : Labels.Grey;
        }
    }

    private void OnWish(bool on)
    {
        if (ItemData is { } row && ReferenceData is OutfitLayout { Toggle: var toggle })
        {
            toggle(row, on);
        }
    }
}

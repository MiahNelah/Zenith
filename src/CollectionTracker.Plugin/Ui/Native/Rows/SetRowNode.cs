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
/// Spec R-285, R-359: one outfit set on two lines: wish box and icon, the name on the whole width, then the pieces
/// (yellow: some are to store, R-36) and the state, smaller.
/// </summary>
internal sealed class SetRowNode : ListItemNode<SetRow>, IListItemNode
{
    private readonly WishStarNode wish;
    private readonly IconImageNode icon;
    private readonly TextNode name;
    private readonly TextNode pieces;
    private readonly TextNode status;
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
        foreach (var node in new NodeBase[] { icon, name, pieces, status })
        {
            node.IsVisible = !header;
        }

        EnableHighlight = !header && !itemData.Masked; // R-933
        if (header)
        {
            wish.IsVisible = false;
            category.String = itemData.Name;
            ItemTooltip = 0;
            TextTooltip = string.Empty;
            IsSelected = false;
            return;
        }

        wish.IsVisible = itemData.Wish != WishState.None;
        wish.SetValueSilent(itemData.Wish == WishState.On);
        wish.TextTooltip = itemData.Wish == WishState.None ? string.Empty : L.T(itemData.Wish == WishState.On ? Text.RemoveFromWishlist : Text.AddToWishlist);
        icon.IsVisible = !itemData.Masked;
        icon.IconId = itemData.Icon;
        ItemTooltip = itemData.Masked ? 0 : itemData.SetId; // R-302, R-345: the set is an item
        name.String = itemData.Name;
        Follow(itemData.Followed, itemData.Coloured);
        nameColor ??= name.TextColor;
        name.TextColor = itemData is { Coloured: true, Followed: true, Masked: false } ? Labels.ColorOf(itemData.Completion) : nameColor.Value; // R-1210
        TextTooltip = itemData is { Coloured: true, Followed: true, Masked: false } ? Labels.Of(itemData.Completion) : string.Empty;
        pieces.String = itemData.Pieces; // R-921: only their number when not followed
        pieces.TextColor = itemData.ToStore > 0 ? Labels.Yellow : Labels.Grey;
        status.String = itemData.Followed && !itemData.Coloured ? Labels.Of(itemData.Completion) : string.Empty; // R-921
        status.TextColor = Labels.ColorOf(itemData.Completion);
        IsSelected = itemData.Selected; // R-330
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        TwoLines.Arrange(this, wish, icon);
        Follow(followed, coloured);
        category.Position = new Vector2(4f, Math.Max(0f, Height - 28f));
        categoryLine.Size = new Vector2(Math.Max(40f, Width - 8f), 4f);
        categoryLine.Position = new Vector2(2f, Height - 5f);
    }

    private bool followed = true;
    private bool coloured;
    private Vector4? nameColor;

    /// <summary>R-904, R-921.</summary>
    private void Follow(bool on, bool byColour)
    {
        followed = on;
        coloured = byColour;
        var state = on && !byColour;
        TwoLines.Place(OutfitColumns.For(OutfitColumns.Sets, state), Width, Height, state ? [name, pieces, status] : [name, pieces]);
    }

    private void OnWish(bool on)
    {
        if (ItemData is { } row && ReferenceData is Action<SetRow, bool> toggle)
        {
            toggle(row, on);
        }
    }
}

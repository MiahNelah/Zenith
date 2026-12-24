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
/// Spec R-286, R-904: one piece of the selected set: its name, its slot and its state; a piece that does not
/// count is greyed.
/// </summary>
internal sealed class PieceRowNode : ListItemNode<PieceRow>, IListItemNode
{
    private readonly WishStarNode wish;
    private readonly IconImageNode icon;
    private readonly TextNode name;
    private readonly TextNode slot;
    private readonly TextNode state;

    public PieceRowNode()
    {
        EnableSelection = false; // highlighted on hover (R-345), never selected
        wish = new WishStarNode { OnToggle = OnWish };
        wish.AttachNode(this);
        icon = new IconImageNode { FitTexture = true };
        icon.AttachNode(this);
        name = TwoLines.Name(this);
        slot = TwoLines.Detail(this);
        slot.TextColor = Labels.Grey;
        state = TwoLines.Detail(this);
        ItemMenu.Attach(this, () => ItemData is { } row ? new MenuTarget(row.ItemId, row.Name) : null, null,
            () => ItemData is { } row && ReferenceData is PieceActions actions ? () => actions.Show(row) : null); // R-345, R-840
    }

    public static float ItemHeight => TwoLines.Height;

    protected override void SetNodeData(PieceRow itemData)
    {
        EnableSelection = false; // R-778: the list gives its lines another value
        EnableHighlight = true;
        ShowClickableCursor = true; // R-840
        var counted = itemData.Counting == PieceCounting.Counted;
        wish.IsVisible = itemData.Wish != WishState.None; // R-303
        wish.SetValueSilent(itemData.Wish == WishState.On);
        wish.TextTooltip = itemData.Wish == WishState.None ? string.Empty : L.T(itemData.Wish == WishState.On ? Text.RemoveFromWishlist : Text.AddToWishlist);
        icon.IconId = itemData.Icon;
        ItemTooltip = itemData.ItemId; // R-302, R-345
        name.String = itemData.Name;
        name.TextColor = counted ? Labels.White : Labels.Grey;
        slot.String = Labels.Of(itemData.Slot);
        state.String = itemData.Followed ? PieceTexts.Of(itemData.State, L.Language) : string.Empty; // R-921
        state.TextColor = counted ? Labels.ColorOf(itemData.State) : Labels.Grey;
        Follow(itemData.Followed);
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        TwoLines.Arrange(this, wish, icon);
        Follow(followed);
    }

    private bool followed = true;

    /// <summary>R-904, R-921.</summary>
    private void Follow(bool on)
    {
        followed = on;
        TwoLines.Place(OutfitColumns.For(OutfitColumns.Pieces, on), Width, Height, on ? [name, slot, state] : [name, slot]);
    }

    private void OnWish(bool on)
    {
        if (ItemData is { } row && ReferenceData is PieceActions actions)
        {
            actions.Wish(row, on);
        }
    }
}

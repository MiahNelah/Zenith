using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace Zenith.Ui.Native;

/// <summary>Spec R-565, R-566: one quest of the chain: icon, name and state, then its place and its other links.</summary>
internal sealed class ChainRowNode : ListItemNode<ChainRow>, IListItemNode
{
    private const float StatusWidth = 100f;
    private const float Side = 28f;
    private const float NameX = 4f + Side + 8f;

    private readonly TextNode arrow;
    private readonly IconImageNode icon;
    private readonly TextNode name;
    private readonly TextNode status;
    private readonly TextNode detail;

    public ChainRowNode()
    {
        arrow = Add(12, AlignmentType.Center);
        icon = new IconImageNode { FitTexture = true };
        icon.AttachNode(this);
        name = Add(14, AlignmentType.Left);
        status = Add(12, AlignmentType.Right);
        detail = Add(12, AlignmentType.Left);
        detail.TextColor = Inks.Grey;
        arrow.TextColor = Inks.Grey;
        ItemMenu.Attach(
            this,
            () => ItemData is { Masked: false } row ? new MenuTarget(0, row.Name, Actions: [ItemAction.CopyName]) : null,
            null,
            () => ItemData is { Masked: false } row && ReferenceData is ChainActions actions ? () => actions.Go(row.Id) : null);
        SheetHover.Watch(this, () => ItemData is { Masked: false } row && ReferenceData is ChainActions actions ? () => actions.Go(row.Id) : null);
    }

    public static float ItemHeight => 44f;

    protected override void SetNodeData(ChainRow itemData)
    {
        arrow.String = itemData.Last ? string.Empty : "▼";
        icon.IsVisible = itemData.Icon != 0; // R-793: a quest without an icon would be a black square
        if (itemData.Icon != 0)
        {
            icon.IconId = itemData.Icon;
        }

        name.String = itemData.Name;
        name.TextColor = Inks.White; // R-916: the highlight tells the current one
        detail.String = itemData.Detail;
        (status.String, status.TextColor) = itemData.Status switch
        {
            RowStatus.Owned => (itemData.StatusText ?? string.Empty, Inks.Green),
            RowStatus.Available => (itemData.StatusText ?? string.Empty, Inks.Yellow),
            RowStatus.Missing => (itemData.StatusText ?? string.Empty, Inks.Red),
            _ => (string.Empty, Inks.Grey), // R-771
        };
        TextTooltip = itemData.Tooltip;
        if (!itemData.Masked && (ReferenceData as ChainActions)?.Coloured() == true && itemData.Status is not RowStatus.Unknown) // R-1172
        {
            name.TextColor = Inks.OfState(itemData.Status);
            TextTooltip = QuestTints.Hint(itemData.Tooltip, itemData.StatusText);
            status.String = string.Empty;
        }

        name.Size = new Vector2(Math.Max(40f, Width - NameX - (status.String.ToString().Length == 0 ? 0f : StatusWidth) - 12f), 22f);
        IsSelected = itemData.Current;
        EnableHighlight = !itemData.Masked; // R-933
        ShowClickableCursor = !itemData.Masked;
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        icon.Size = new Vector2(Side, Side);
        icon.Position = new Vector2(4f, 2f);
        arrow.Size = new Vector2(Side, 12f);
        arrow.Position = new Vector2(4f, Height - 13f);
        name.Size = new Vector2(Math.Max(40f, Width - NameX - StatusWidth - 12f), 22f);
        name.Position = new Vector2(NameX, 1f);
        status.Size = new Vector2(StatusWidth, 22f);
        status.Position = new Vector2(Width - StatusWidth - 6f, 1f);
        detail.Size = new Vector2(Math.Max(40f, Width - NameX - 6f), 18f);
        detail.Position = new Vector2(NameX, 23f);
    }

    private TextNode Add(uint size, AlignmentType alignment)
    {
        var node = new TextNode { TextFlags = TextFlags.Ellipsis, AlignmentType = alignment, FontSize = size };
        node.AttachNode(this);
        return node;
    }
}

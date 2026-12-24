using System.Numerics;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace CollectionTracker.Ui.Native;

/// <summary>Spec R-910, R-981: two boxes, or a title with the game's line.</summary>
internal sealed class ColumnRowNode : ListItemNode<ColumnRow>, IListItemNode
{
    private readonly CheckboxNode box;
    private readonly CategoryTextNode title;
    private readonly HorizontalLineNode titleLine;

    public ColumnRowNode()
    {
        EnableHighlight = false;
        box = new CheckboxNode
        {
            OnChecked = on =>
            {
                if (ItemData is { Line.Item: { } toggle })
                {
                    (ReferenceData as Action<Toggle, bool>)?.Invoke(toggle, on);
                }
            },
        };
        box.AttachNode(this);
        title = new CategoryTextNode { IsVisible = false };
        title.AttachNode(this);
        titleLine = new HorizontalLineNode { IsVisible = false };
        titleLine.AttachNode(this);
    }

    public static float ItemHeight => 26f;

    protected override void SetNodeData(ColumnRow itemData)
    {
        EnableSelection = false; // R-778: the list gives its lines another value
        EnableHighlight = false;
        box.IsVisible = itemData.Line.Item is not null;
        if (itemData.Line.Item is { } toggle)
        {
            box.String = toggle.Label;
            box.TextTooltip = toggle.Label;
            box.SetValueSilent(itemData.On);
        }

        title.IsVisible = titleLine.IsVisible = itemData.Line.Title is not null;
        title.String = itemData.Line.Title ?? string.Empty;
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        box.Position = new Vector2(0f, 3f);
        box.Size = new Vector2(Math.Max(40f, Width), 20f);
        title.Position = new Vector2(0f, 1f);
        titleLine.Position = new Vector2(0f, ItemHeight - 5f);
        titleLine.Size = new Vector2(Math.Max(40f, Width - 8f), 4f);
    }
}

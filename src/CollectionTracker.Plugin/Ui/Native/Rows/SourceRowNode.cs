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

/// <summary>Spec R-600 to R-603: one source, or the title of a group (a click folds it), and its choice.</summary>
internal class SourceRowNode : ListItemNode<SourceRow>, IListItemNode
{
    private const float ChoiceWidth = 120f;
    private const float Indent = 14f;

    private readonly TextNode label;
    private readonly CategoryTextNode title;
    private readonly HorizontalLineNode titleLine;
    private readonly CollisionNode zone;
    private readonly FilterChoiceNode choice;
    private SourceRow? shown;

    public SourceRowNode()
        : this(false)
    {
    }

    protected SourceRowNode(bool answers)
    {
        EnableHighlight = false;
        label = new TextNode { TextFlags = TextFlags.Ellipsis, AlignmentType = AlignmentType.Left };
        label.AttachNode(this);
        title = new CategoryTextNode { IsVisible = false };
        title.AttachNode(this);
        titleLine = new HorizontalLineNode { IsVisible = false };
        titleLine.AttachNode(this);
        zone = new CollisionNode { ShowClickableCursor = true, IsVisible = false };
        ItemMenu.Attach(zone, () => null, null, () => ItemData is { Line.IsGroup: true } row ? () => (ReferenceData as SourceActions)?.Fold(row.Line) : null);
        zone.AttachNode(this);
        choice = new FilterChoiceNode(answers)
        {
            OnOptionSelected = c =>
            {
                if (ItemData is { } row)
                {
                    (ReferenceData as SourceActions)?.Choose(row.Line, c);
                }
            },
        };
        choice.AttachNode(this);
    }

    public static float ItemHeight => 28f;

    protected override void SetNodeData(SourceRow itemData)
    {
        if (ReferenceEquals(shown, itemData))
        {
            return; // the list repeats its lines
        }

        if (shown?.Line.Label != itemData.Line.Label || shown.Line.Group != itemData.Line.Group)
        {
            choice.Collapse(false); // R-602: an open list does not follow its line
        }

        shown = itemData;
        var group = itemData.Line.IsGroup;
        title.IsVisible = group;
        titleLine.IsVisible = group;
        zone.IsVisible = group;
        label.IsVisible = !group;
        title.String = group ? $"{(itemData.Open ? "- " : "+ ")}{itemData.Line.Label}" : string.Empty;
        label.String = group ? string.Empty : itemData.Line.Label;
        label.TextColor = FilterChoiceNode.ColorOf(itemData.Choice);
        choice.Show(itemData.Choice);
        Arrange();
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Arrange();
    }

    private void Arrange()
    {
        var left = Math.Max(40f, Width - ChoiceWidth);
        var indent = shown?.Line is { IsGroup: false, Group: not null } ? Indent : 0f;
        label.Position = new Vector2(indent, 0f);
        label.Size = new Vector2(left - indent - 4f, ItemHeight);
        title.Position = new Vector2(0f, 2f);
        titleLine.Position = new Vector2(0f, ItemHeight - 6f);
        titleLine.Size = new Vector2(left - 8f, 4f);
        zone.Size = new Vector2(left - 8f, ItemHeight);
        choice.Position = new Vector2(left, 2f);
        choice.Size = new Vector2(ChoiceWidth, 24f);
    }
}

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

/// <summary>Spec R-271: one recap line (name, bar, percent, count), recycled by the virtual list (R-275).</summary>
internal sealed class ProgressRowNode : ListItemNode<ProgressRow>, IListItemNode
{
    private const float LabelWidth = 230f;
    private const float PercentWidth = 70f;
    private const float CountWidth = 110f;

    private readonly TextNode label;
    private readonly StyledBar bar;
    private readonly TextNode percent;
    private readonly TextNode count;

    public ProgressRowNode()
    {
        label = new TextNode { TextFlags = TextFlags.Ellipsis, AlignmentType = AlignmentType.Left };
        label.AttachNode(this);
        bar = new StyledBar(); // R-388
        bar.AttachNode(this);
        percent = new TextNode { AlignmentType = AlignmentType.Right };
        percent.AttachNode(this);
        count = new TextNode { AlignmentType = AlignmentType.Right };
        NativeBars.CountStyle(count); // R-384
        count.AttachNode(this);
    }

    public static float ItemHeight => 24f;

    private static float BarWidth(float width) => Math.Max(40f, width - LabelWidth - PercentWidth - CountWidth - 24f);

    /// <summary>R-903: the places of <see cref="OnSizeChanged"/>.</summary>
    public static IReadOnlyList<PlacedColumn> Columns(float width, Text label, Text total = Text.ColumnOwnedCount) =>
    [
        new(new ListColumn(ListColumnKind.Name, label, 0f), 0f, LabelWidth),
        new(new ListColumn(ListColumnKind.Cell, Text.ColumnProgress, 0f), LabelWidth + 8f, BarWidth(width)),
        new(new ListColumn(ListColumnKind.Cell, total, 0f, Right: true), width - CountWidth, CountWidth),
    ];

    protected override void SetNodeData(ProgressRow itemData)
    {
        label.String = itemData.Label;
        label.TextColor = itemData is { Done: true, Section: not null } ? Labels.Green : Labels.White; // R-1610
        bar.Sync(); // R-388
        bar.Progress = itemData.Ratio;
        percent.String = itemData.Percent;
        count.String = itemData.Count;
        EnableHighlight = itemData.Section is not null; // only section lines lead somewhere (R-274)
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        var barWidth = BarWidth(Width);
        label.Size = new Vector2(LabelWidth, Height);
        label.Position = Vector2.Zero;
        bar.Size = new Vector2(barWidth, 16f);
        bar.Position = new Vector2(LabelWidth + 8f, (Height - 16f) / 2f);
        percent.Size = new Vector2(PercentWidth, Height);
        percent.Position = new Vector2(LabelWidth + 8f + barWidth + 8f, 0f);
        count.Size = new Vector2(CountWidth, Height);
        count.Position = new Vector2(Width - CountWidth, 0f);
        if (ItemData is { } data)
        {
            bar.Progress = data.Ratio; // the bar width changed
        }
    }
}

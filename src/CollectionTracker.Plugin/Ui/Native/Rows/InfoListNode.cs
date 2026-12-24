using System.Numerics;
using CollectionTracker.Core.Collectibles;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace CollectionTracker.Ui.Native;

/// <summary>
/// Spec F79: the rows of a page, of several heights (KamiToolKit's list has only one). A few line nodes, given the rows
/// that are in sight; the scroll bar moves an empty node as high as the page.
/// </summary>
internal sealed class InfoListNode : ScrollingNode<ResNode>
{
    private const float BarRoom = 10f;

    private readonly QuestInfoActions actions;
    private readonly List<QuestInfoRowNode> lines = [];
    private readonly TextNode ruler; // R-866, never shown
    private readonly Dictionary<string, float> widths = new(StringComparer.Ordinal);
    private readonly ListNode<QuestInfoRow, QuestInfoRowNode> clickable; // never shown: its rows, even none, make the window look again for what can be clicked
    private IReadOnlyList<QuestInfoRow> rows = [];
    private InfoPlan plan = InfoHeights.Plan([]);
    private float position;

    public InfoListNode(QuestInfoActions actions)
    {
        this.actions = actions;
        AutoHideScrollBar = true;
        ScrollSpeed = (int)InfoHeights.Row;
        clickable = new ListNode<QuestInfoRow, QuestInfoRowNode> { Size = new Vector2(BarRoom, InfoHeights.Row), ShowPlaceholderString = false, IsVisible = false };
        clickable.AttachNode(this);
        ruler = new TextNode { TextFlags = TextFlags.None, IsVisible = false };
        ruler.AttachNode(this);
    }

    /// <summary>R-871: the rows of a page, before two lists share them.</summary>
    public IReadOnlyList<QuestInfoRow> Fit(IReadOnlyList<QuestInfoRow> page) => InfoTable.Fit(page, Measure, Width - BarRoom - QuestInfoRowNode.Margins);

    /// <summary>Back to the top when <paramref name="another"/>.</summary>
    public void Show(IReadOnlyList<QuestInfoRow> shown, bool another, bool fitted = false)
    {
        rows = fitted ? shown : Fit(shown);
        plan = InfoHeights.Plan(rows);
        UpdateLayout();
        if (another)
        {
            ScrollToStart();
            if (rows.Index().FirstOrDefault(r => r.Item.Chosen) is { Item: not null } chosen && plan.Tops[chosen.Index] + plan.Heights[chosen.Index] > Height) // R-1370: in sight
            {
                ScrollBarNode.ScrollPosition = Math.Clamp(plan.Tops[Math.Max(0, chosen.Index - 2)], 0f, Math.Max(0f, plan.Total - Height));
            }
        }

        Fill();
        Tick();
    }

    /// <summary>R-1424: once visible again: the window does not look by itself for what can be clicked in it.</summary>
    public void Reveal() => Fill();

    /// <summary>At every update: the bar may have moved.</summary>
    public void Tick()
    {
        NativeLists.EnlargeThumb(ScrollBarNode, (int)Height, (int)plan.Total);
        if (ScrollBarNode.ScrollPosition != position)
        {
            Fill();
        }
    }

    protected override void OnSizeChanged()
    {
        var before = position;
        base.OnSizeChanged(); // it makes the content as high as the list: nothing would scroll
        ContentNode.Height = plan.Total; // R-865
        ScrollBarNode.UpdateScrollParams();
        ScrollBarNode.ScrollPosition = Math.Clamp(before, 0f, Math.Max(0f, plan.Total - Height));
    }

    private float Measure(string text)
    {
        if (!widths.TryGetValue(text, out var width))
        {
            width = widths[text] = ruler.GetTextDrawSize(text, false).X;
        }

        return width;
    }

    private void Fill()
    {
        position = ScrollBarNode.ScrollPosition;
        var (first, count) = InfoHeights.Window(plan, position, Height);
        for (var i = 0; i < count; i++)
        {
            if (i == lines.Count)
            {
                var line = new QuestInfoRowNode { ReferenceData = actions, Measure = Measure };
                line.AttachNode(ClippingContentNode); // not in the node that moves: the lines stay, their rows change
                lines.Add(line);
            }

            var node = lines[i];
            node.Size = new Vector2(Width - BarRoom, plan.Heights[first + i]);
            node.Position = new Vector2(0f, plan.Tops[first + i] - plan.Tops[first]);
            node.IsVisible = true; // R-870: before its content
            node.ItemData = rows[first + i];
        }

        for (var i = count; i < lines.Count; i++)
        {
            lines[i].IsVisible = false;
            lines[i].Position = QuestInfoRowNode.Away; // R-870
        }

        clickable.Options = [];
    }
}

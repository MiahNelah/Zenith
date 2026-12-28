using System.Numerics;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;

namespace Zenith.Ui.Native;

/// <summary>Spec R-1823: cards each as high as what it shows; made as <see cref="InfoListNode"/>.</summary>
internal sealed class LootListNode : ScrollingNode<ResNode>
{
    private const float BarRoom = 12f;
    private const int Notch = 90; // about a small card

    private readonly Action<LootItem> open; // R-1870: a click on an icon
    private readonly float gap;
    private readonly List<LootCardNode> nodes = [];
    private readonly ListNode<QuestInfoRow, QuestInfoRowNode> clickable; // never shown: its rows, even none, make the window look again for what can be clicked
    private IReadOnlyList<LootCard> cards = [];
    private InfoPlan plan = EventCards.Plan([], 0f);
    private float position;

    public LootListNode(Action<LootItem> open, float gap)
    {
        (this.open, this.gap) = (open, gap);
        AutoHideScrollBar = true;
        ScrollSpeed = Notch;
        clickable = new ListNode<QuestInfoRow, QuestInfoRowNode> { Size = new Vector2(BarRoom, InfoHeights.Row), ShowPlaceholderString = false, IsVisible = false };
        clickable.AttachNode(this);
    }

    /// <summary>The height of the highest card.</summary>
    public float Highest { get; init; } = 190f;

    /// <summary>R-1872: the same height for all, without a hole at the bottom.</summary>
    public bool Even { get; init; }

    /// <summary>Back to the top when <paramref name="filtered"/>.</summary>
    public void Show(IReadOnlyList<LootCard> shown, bool filtered)
    {
        cards = shown;
        IReadOnlyList<float> heights = [.. cards.Select(c => EventCards.HeightOf(c.Counts.Count, c.Loot.Count, c.More > 0, Highest))];
        plan = EventCards.Plan(Even ? EventCards.Even(heights, Height, gap) : heights, gap);
        UpdateLayout();
        if (filtered)
        {
            ScrollToStart();
        }

        Fill();
    }

    /// <summary>At every update: the bar may have moved.</summary>
    public void Tick(float seconds)
    {
        NativeLists.EnlargeThumb(ScrollBarNode, (int)Height, (int)plan.Total);
        if (ScrollBarNode.ScrollPosition != position)
        {
            Fill();
        }

        foreach (var node in nodes.Where(n => n.IsVisible))
        {
            node.Tick(seconds);
        }
    }

    /// <summary>R-1643: the movements from their beginning.</summary>
    public void Restart()
    {
        foreach (var node in nodes)
        {
            node.Restart();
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

    private void Fill()
    {
        position = ScrollBarNode.ScrollPosition;
        var (first, count) = InfoHeights.Window(plan, position, Height);
        for (var i = 0; i < count; i++)
        {
            if (i == nodes.Count)
            {
                var made = new LootCardNode { ReferenceData = open };
                made.AttachNode(ClippingContentNode); // not in the node that moves: the nodes stay, their cards change
                nodes.Add(made);
            }

            var node = nodes[i];
            node.Size = new Vector2(Width - BarRoom, plan.Heights[first + i]);
            node.Position = new Vector2(0f, plan.Tops[first + i] - plan.Tops[first]);
            node.IsVisible = true; // R-870: before its content
            node.ItemData = cards[first + i];
        }

        for (var i = count; i < nodes.Count; i++)
        {
            nodes[i].IsVisible = false;
            nodes[i].Position = QuestInfoRowNode.Away; // R-870
        }

        clickable.Options = [];
    }
}

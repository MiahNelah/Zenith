using System.Globalization;
using System.Numerics;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Notifications;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace CollectionTracker.Ui.Native;

/// <summary>Spec R-491, R-493: a progress bar with the look of <see cref="NativeBars.Current"/>, plain rectangles laid out by <see cref="BarShapes.Layout"/>.</summary>
internal sealed class StyledBar : ResNode
{
    private readonly ResNode back = new();
    private readonly ResNode front = new();
    private readonly List<ColorImageNode> track = [];
    private readonly List<ColorImageNode> fill = [];
    private readonly ResNode over = new(); // R-960
    private readonly List<ColorImageNode> filterOwned = [];
    private readonly List<ColorImageNode> filterMissing = [];
    private BarLook look = NativeBars.Current;

    public StyledBar()
    {
        back.AttachNode(this);
        front.AttachNode(this); // above the background
        over.AttachNode(this);
    }

    /// <summary>R-960: null for none.</summary>
    public FilterShare? Filter
    {
        get;
        set
        {
            field = value;
            Arrange();
        }
    }

    public float Progress
    {
        get;
        set
        {
            field = Math.Clamp(value, 0f, 1f);
            Arrange();
        }
    }

    /// <summary>Follows the chosen look; cheap when it did not change.</summary>
    public void Sync()
    {
        if (!ReferenceEquals(look, NativeBars.Current))
        {
            look = NativeBars.Current;
            Arrange();
        }
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        back.Size = Size;
        front.Size = Size;
        over.Size = Size;
        Arrange();
    }

    private void Arrange()
    {
        var layout = BarShapes.Layout(look.Shape, Width, Height, Progress);
        Place(back, track, layout.Track, look.Back);
        Place(front, fill, layout.Fill, look.Color);
        var part = Filter is { } filter ? BarShapes.Part(look.Shape, Width, Height, Progress, filter.Owned, filter.Missing) : new BarPart([], []);
        Place(over, filterOwned, part.Owned, look.Filter);
        Place(over, filterMissing, part.Missing, look.Filter with { W = look.Filter.W * 0.45f }); // the background shows through
    }

    /// <summary>One node per rectangle, reused; the spare ones are hidden.</summary>
    private static void Place(ResNode parent, List<ColorImageNode> nodes, IReadOnlyList<BarRect> rects, Vector4 color)
    {
        while (nodes.Count < rects.Count)
        {
            var node = new ColorImageNode();
            node.AttachNode(parent);
            nodes.Add(node);
        }

        for (var i = 0; i < nodes.Count; i++)
        {
            var shown = i < rects.Count && rects[i].Area > 0f;
            nodes[i].IsVisible = shown;
            if (shown)
            {
                nodes[i].Position = new Vector2(rects[i].X, rects[i].Y);
                nodes[i].Size = new Vector2(rects[i].Width, rects[i].Height);
                nodes[i].DisplayedColor = color;
            }
        }
    }
}

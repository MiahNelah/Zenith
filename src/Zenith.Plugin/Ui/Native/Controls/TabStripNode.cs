using System.Numerics;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

internal sealed record StripTab(string Id, string Title, bool Current, bool Finished);

/// <summary>R-1921, R-1922: the tabs of a family above the page, the game's own, on as many lines as needed.</summary>
internal sealed class TabStripNode(Action<string> pick) : ResNode
{
    private const float TabHeight = 28f;
    private const float Step = TabHeight + 2f;
    private const float SmallHeight = 24f; // R-1925
    private const float Sides = 28f; // around a title
    private const float Overlap = 5f; // the slanted ends of two neighbours
    private const float Below = 6f;
    private const uint Font = 14;
    private const uint SmallFont = 12;

    private readonly List<TabBarRadioButtonNode> nodes = [];
    private readonly TextNode ruler = new() { IsVisible = false };
    private IReadOnlyList<StripTab> shown = [];
    private Vector4? usual;

    /// <param name="under">R-1925: the tabs under the current one of <paramref name="tabs"/>.</param>
    /// <returns>The height taken.</returns>
    public float Show(IReadOnlyList<StripTab> tabs, IReadOnlyList<StripTab> under, float room)
    {
        shown = [.. tabs, .. under];
        while (nodes.Count < shown.Count)
        {
            Add();
        }

        var places = TabFamilies.Lines([.. tabs.Select(t => Need(t, Font))], room);
        for (var i = 0; i < tabs.Count; i++)
        {
            var (x, width, line) = places[i];
            Set(i, x, line * Step, width, TabHeight, Font, i + 1 < places.Count && places[i + 1].Line == line);
        }

        var tall = places.Count == 0 ? 0f : (places[^1].Line + 1) * Step;
        if (under.Count > 0)
        {
            List<float> needs = [.. under.Select(t => Need(t, SmallFont))];
            var parent = tabs.ToList().FindIndex(t => t.Current);
            var x = Math.Clamp(parent < 0 ? 0f : places[parent].X, 0f, Math.Max(0f, room - needs.Sum())); // below its parent when there is room
            for (var i = 0; i < under.Count; i++)
            {
                Set(tabs.Count + i, x, tall, needs[i], SmallHeight, SmallFont, i + 1 < under.Count);
                x += needs[i];
            }

            tall += SmallHeight + 2f;
        }

        for (var i = shown.Count; i < nodes.Count; i++)
        {
            nodes[i].IsVisible = false;
        }

        tall += tall > 0f ? Below : 0f;
        Size = new Vector2(room, tall);
        return tall;
    }

    private float Need(StripTab tab, uint font)
    {
        ruler.FontSize = font;
        return MathF.Ceiling(ruler.GetTextDrawSize(tab.Title, false).X) + Sides;
    }

    private void Set(int index, float x, float y, float width, float height, uint font, bool followed)
    {
        var (node, tab) = (nodes[index], shown[index]);
        var before = x > 0f ? Overlap / 2f : 0f;
        node.IsVisible = true;
        node.String = tab.Title;
        node.FontSize = font;
        node.TextColor = tab.Finished ? Labels.Green : usual ?? Labels.White; // R-1590
        node.IsChecked = tab.Current;
        node.IsSelected = tab.Current;
        CardBackdrop.Place(node, x - before, y, width + before + (followed ? Overlap / 2f : 0f), height);
    }

    private void Add()
    {
        if (nodes.Count == 0)
        {
            ruler.AttachNode(this);
        }

        var i = nodes.Count;
        var node = new TabBarRadioButtonNode
        {
            Height = TabHeight,
            OnClick = () =>
            {
                if (i < shown.Count)
                {
                    pick(shown[i].Id);
                }
            },
        };
        usual ??= node.TextColor;
        node.AttachNode(this);
        nodes.Add(node);
    }
}

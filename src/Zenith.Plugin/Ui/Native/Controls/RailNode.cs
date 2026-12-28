using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;

namespace Zenith.Ui.Native;

/// <summary>R-1920: an entry of the rail, a page or a family.</summary>
/// <param name="Count">Written on the icon, 0 for nothing.</param>
/// <param name="Finished">R-1924.</param>
internal sealed record RailEntry(string Id, string Title, uint Icon, bool Current, int Count = 0, bool Finished = false);

/// <summary>R-1920: the column of icons.</summary>
internal sealed class RailNode : ResNode
{
    private const float Side = 44f;
    private const float MostStep = 52f;
    private const float MarkHeight = 16f;
    private const float Apart = 10f; // between the pages and the families

    private readonly List<(IconImageNode Icon, ColorImageNode Back, TextNode Mark)> slots = [];
    private readonly SimpleImageNode chosen = Glow();
    private readonly SimpleImageNode hover = Glow();
    private readonly Action<string> pick;
    private IReadOnlyList<RailEntry> shown = [];

    /// <param name="most">How many entries there can be.</param>
    public RailNode(int most, Action<string> pick)
    {
        this.pick = pick;
        for (var i = 0; i < most; i++)
        {
            Add(i);
        }

        foreach (var node in (NodeBase[])[hover, chosen]) // over every slot
        {
            node.AttachNode(this);
        }

        hover.Alpha = 0.5f;
    }

    /// <param name="above">The pages, over the families.</param>
    public void Show(IReadOnlyList<RailEntry> above, IReadOnlyList<RailEntry> below)
    {
        shown = [.. above, .. below];
        hover.IsVisible = chosen.IsVisible = false;
        var step = MathF.Floor(Math.Min(MostStep, (Height - Apart) / Math.Max(1, shown.Count)));
        var left = MathF.Floor((Width - Side) / 2f);
        for (var i = 0; i < slots.Count; i++)
        {
            var (icon, back, mark) = slots[i];
            icon.IsVisible = i < shown.Count;
            back.IsVisible = mark.IsVisible = i < shown.Count && (shown[i].Count > 0 || shown[i].Finished);
            if (i >= shown.Count)
            {
                continue;
            }

            var entry = shown[i];
            var top = (i * step) + 2f + (above.Count > 0 && i >= above.Count ? Apart : 0f);
            icon.IconId = entry.Icon;
            icon.TextTooltip = entry.Title;
            CardBackdrop.Place(icon, left, top, Side, Side);
            mark.String = entry.Finished ? "100 %" : $"{entry.Count}";
            mark.TextColor = entry.Finished ? Labels.Green : Labels.White;
            mark.FontSize = entry.Finished ? 12u : 14u;
            var wide = MathF.Min(Side - 4f, MathF.Ceiling(mark.GetTextDrawSize(mark.String.ToString(), false).X) + 6f);
            CardBackdrop.Place(back, left + Side - 2f - wide, top + Side - 2f - MarkHeight, wide, MarkHeight);
            CardBackdrop.Place(mark, left + Side - 2f - wide, top + Side - 2f - MarkHeight, wide, MarkHeight);
            if (entry.Current)
            {
                Around(chosen, i);
            }
        }
    }

    private void Add(int index)
    {
        var icon = new IconImageNode { FitTexture = true, ShowClickableCursor = true };
        var back = new ColorImageNode { DisplayedColor = new Vector4(0.05f, 0.05f, 0.06f, 0.85f) }; // the icons are as light as the text
        var mark = new TextNode { FontSize = 14, AlignmentType = AlignmentType.Center, TextFlags = TextFlags.Edge, TextOutlineColor = new Vector4(0f, 0f, 0f, 1f) };
        icon.AttachNode(this);
        back.AttachNode(this);
        mark.AttachNode(this);
        icon.AddEvent(AtkEventType.MouseClick, () =>
        {
            if (index < shown.Count)
            {
                pick(shown[index].Id);
            }
        });
        icon.AddEvent(AtkEventType.MouseOver, () =>
        {
            if (index < shown.Count && !shown[index].Current)
            {
                Around(hover, index);
            }
        });
        icon.AddEvent(AtkEventType.MouseOut, () => hover.IsVisible = false);
        slots.Add((icon, back, mark));
    }

    private void Around(SimpleImageNode glow, int index)
    {
        const float Beyond = 13f;
        var at = slots[index].Icon.Position;
        CardBackdrop.Place(glow, at.X - Beyond, at.Y - Beyond, Side + (2f * Beyond), Side + (2f * Beyond));
        glow.IsVisible = true;
    }

    /// <summary>What the game puts around the slot under the mouse.</summary>
    private static SimpleImageNode Glow()
        => new() { TexturePath = "ui/uld/IconA_Frame.tex", TextureCoordinates = new Vector2(240f, 0f), TextureSize = new Vector2(72f, 72f), WrapMode = WrapMode.Stretch };
}

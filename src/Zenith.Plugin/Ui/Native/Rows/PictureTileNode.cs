using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>What a small picture of a card shows. <see cref="Marks"/>: a small square for each state, none when the border is enough.</summary>
internal sealed record PictureTile(uint Image, string Name, string Tooltip, bool Locked, bool Done, bool Masked, IReadOnlyList<RowStatus?> Marks);

/// <summary>A small picture of a card, dark while it is locked, with a green border once done.</summary>
internal sealed class PictureTileNode : ResNode
{
    private const float Edge = 1f;
    private const float NameHeight = 16f;
    private const float Named = 44f; // from this height the name is written on it
    private const float Mark = 8f;
    private const float Locked = 0.28f;
    private const float Open0 = 0.82f;

    private readonly ColorImageNode border = new();
    private readonly ColorImageNode back = new() { DisplayedColor = new Vector4(0.03f, 0.03f, 0.05f, 1f) };
    private readonly IconImageNode image = new() { FitTexture = true, ShowClickableCursor = true };
    private readonly ColorImageNode shade = new() { DisplayedColor = new Vector4(0f, 0f, 0f, 0.62f) };
    private readonly TextNode name = new()
    {
        FontSize = 12,
        AlignmentType = AlignmentType.Center,
        TextFlags = TextFlags.Ellipsis | TextFlags.Edge,
        TextOutlineColor = new Vector4(0f, 0f, 0f, 1f),
    };

    private readonly (ColorImageNode Around, ColorImageNode Inside)[] marks = [(new(), new()), (new(), new())];
    private PictureTile? shown;
    private float lit;

    public PictureTileNode()
    {
        foreach (var node in (NodeBase[])[border, back, image, shade, name, .. marks.SelectMany(m => (NodeBase[])[m.Around, m.Inside])])
        {
            node.AttachNode(this);
        }

        image.AddEvent(AtkEventType.MouseClick, () =>
        {
            if (shown is { Masked: false })
            {
                Open?.Invoke();
            }
        });
        SheetHover.Watch(image, () => shown is { Masked: false } ? Open : null);
        image.AddEvent(AtkEventType.MouseOver, () => Under = true);
        image.AddEvent(AtkEventType.MouseOut, () => Under = false);
    }

    public Action? Open { get; init; }

    public uint Image => shown?.Image ?? 0;

    /// <summary>The mouse is on it.</summary>
    public bool Under { get; private set; }

    public void Leave() => Under = false;

    public void Show(PictureTile tile)
    {
        shown = tile;
        image.IsVisible = tile.Image != 0;
        if (tile.Image != 0)
        {
            image.IconId = tile.Image;
        }

        name.String = tile.Name;
        name.TextColor = tile.Locked ? Labels.Grey : Labels.White;
        image.TextTooltip = tile.Masked ? string.Empty : tile.Tooltip;
        for (var i = 0; i < marks.Length; i++)
        {
            marks[i].Around.IsVisible = marks[i].Inside.IsVisible = i < tile.Marks.Count;
            marks[i].Around.DisplayedColor = new Vector4(0f, 0f, 0f, 0.9f);
            marks[i].Inside.DisplayedColor = CardColours.Of(tile.Marks.ElementAtOrDefault(i));
        }

        Arrange();
        Colour();
    }

    public void Tick(float seconds, float speed)
    {
        var before = lit;
        lit = SideContents.Ease(lit, Under ? 1f : 0f, seconds, speed);
        if (lit != before)
        {
            Colour();
        }
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Arrange();
    }

    private void Arrange()
    {
        border.Size = Size;
        var (width, height) = (Width - (2f * Edge), Height - (2f * Edge));
        CardBackdrop.Place(back, Edge, Edge, width, height);
        CardBackdrop.Place(image, Edge, Edge, width, height);
        var named = Height >= Named || shown?.Masked == true;
        shade.IsVisible = name.IsVisible = named;
        CardBackdrop.Place(shade, Edge, Height - Edge - NameHeight, width, NameHeight);
        CardBackdrop.Place(name, Edge + 3f, Height - Edge - NameHeight, width - 6f, NameHeight);
        for (var i = 0; i < marks.Length; i++)
        {
            var x = Width - 4f - ((marks.Length - i) * (Mark + 2f));
            CardBackdrop.Place(marks[i].Around, x - 1f, 3f, Mark + 2f, Mark + 2f);
            CardBackdrop.Place(marks[i].Inside, x, 4f, Mark, Mark);
        }
    }

    private void Colour()
    {
        var locked = shown?.Locked == true;
        var usual = locked ? Locked : Open0;
        image.Alpha = usual + ((1f - usual) * lit * (locked ? 0.5f : 1f));
        border.DisplayedColor = Vector4.Lerp(shown?.Done == true ? Labels.Green with { W = 0.75f } : new Vector4(0.45f, 0.45f, 0.50f, 0.8f), Labels.White, lit);
    }
}

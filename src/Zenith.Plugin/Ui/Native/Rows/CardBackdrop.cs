using System.Numerics;
using KamiToolKit.Core.Enums;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Simplified;
using Zenith.Core.Collectibles;

namespace Zenith.Ui.Native;

/// <summary>R-1642, R-1647, R-1720: what is behind the texts of a card: its picture, faded at the left, a glow and a frame of its colour.</summary>
internal sealed class CardBackdrop
{
    public const float Edge = 2f;

    private const float FadeStep = 7f;
    private const float GlowWidth = 90f;
    private const float Dim = 0.78f; // the picture away from the mouse
    private const float Turn = 0.25f; // s, from a picture to another

    private static readonly Vector4 Panel = new(0.055f, 0.060f, 0.085f, 1f);

    private readonly NodeBase card;
    private readonly ColorImageNode panel = new() { DisplayedColor = Panel };
    private readonly IconImageNode art = new() { FitTexture = true };
    private readonly IconImageNode artOver = new() { FitTexture = true };
    private readonly SimpleImageNode scene = Scene(); // R-1873: the same two layers, for the loading screens
    private readonly SimpleImageNode sceneOver = Scene();
    private readonly Crossfade pictures = new();
    private readonly List<ColorImageNode> fade = [];
    private readonly List<ColorImageNode> glow = [];
    private readonly List<ColorImageNode> frame = [];

    /// <param name="fadeWidth">How far the picture is darkened under the texts.</param>
    public CardBackdrop(NodeBase card, float fadeWidth)
    {
        this.card = card;
        panel.AttachNode(card);
        art.AttachNode(card);
        artOver.AttachNode(card);
        scene.AttachNode(card);
        sceneOver.AttachNode(card);
        for (var x = 0f; x < fadeWidth; x += FadeStep)
        {
            var left = 1f - (x / fadeWidth);
            fade.Add(Plain(Panel with { W = left * left * (3f - (2f * left)) }));
        }

        for (var x = 0f; x < GlowWidth; x += FadeStep)
        {
            glow.Add(Plain(Panel));
        }

        for (var i = 0; i < 5; i++) // four sides, then the band at the left
        {
            frame.Add(Plain(Panel));
        }
    }

    public void Reset(uint image) => pictures.Reset(image);

    /// <returns>Whether something changed.</returns>
    public bool Step(uint image, float seconds) => pictures.Step(image, seconds, Turn);

    /// <summary>The places of what does not move.</summary>
    public void Arrange()
    {
        var (width, height) = (card.Width, card.Height);
        Place(panel, 0f, 0f, width, height);
        var strip = height - (2f * Edge);
        for (var i = 0; i < glow.Count; i++)
        {
            Place(glow[i], Edge + (i * FadeStep), Edge, FadeStep, strip);
        }

        Place(frame[0], 0f, 0f, width, Edge);
        Place(frame[1], 0f, height - Edge, width, Edge);
        Place(frame[2], width - Edge, 0f, Edge, height);
        Place(frame[3], 0f, 0f, Edge, height);
        Place(frame[4], Edge, Edge, 3f, strip);
    }

    /// <param name="entered">From 0 to 1, how far the card has come in.</param>
    /// <param name="lit">From 0 to 1, how much the mouse lights it.</param>
    public void Paint(Vector4 accent, float entered, float lit)
    {
        var (width, height) = (card.Width, card.Height);
        var pictured = (height - (2f * Edge)) * SideContents.PictureRatio;
        var start = MathF.Floor(Math.Max(Edge, width - Edge - pictured)); // whole: no line between the strips
        var seen = entered * (Dim + ((1f - Dim) * lit));
        Paint(art, scene, pictures.Under, pictures.UnderAlpha * seen, start);
        Paint(artOver, sceneOver, pictures.Over, pictures.OverAlpha * seen, start);
        for (var i = 0; i < fade.Count; i++)
        {
            Place(fade[i], start + (i * FadeStep), Edge, FadeStep, height - (2f * Edge));
        }

        for (var i = 0; i < glow.Count; i++)
        {
            var left = 1f - ((float)i / glow.Count);
            glow[i].DisplayedColor = accent with { W = left * left * entered * (0.20f + (0.16f * lit)) };
        }

        for (var i = 0; i < frame.Count; i++)
        {
            frame[i].DisplayedColor = accent with { W = i == 4 ? 1f : 0.35f + (0.65f * lit) };
        }
    }

    public static void Place(NodeBase node, float x, float y, float width, float height)
    {
        node.Position = new Vector2(x, y);
        node.Size = new Vector2(Math.Max(1f, width), Math.Max(1f, height));
    }

    private static SimpleImageNode Scene() => new() { WrapMode = WrapMode.Stretch, IsVisible = false };

    private void Paint(IconImageNode node, SimpleImageNode zone, uint image, float alpha, float start)
    {
        var path = ZonePicture.PathOf(image);
        zone.IsVisible = path is not null && alpha > 0f;
        if (path is not null)
        {
            if (zone.TexturePath != path)
            {
                zone.LoadTexture(path, false); // not one of the themes of the interface
                zone.TextureCoordinates = new Vector2(ZonePicture.Left, ZonePicture.Top);
                zone.TextureSize = new Vector2(ZonePicture.Width, MathF.Floor(ZonePicture.Height));
            }

            zone.Alpha = alpha;
            Place(zone, start, Edge, card.Width - Edge - start, card.Height - (2f * Edge));
            node.IsVisible = false;
            return;
        }

        node.IsVisible = image != 0 && alpha > 0f;
        if (image != 0 && node.IconId != image)
        {
            node.IconId = image;
        }

        node.Alpha = alpha;
        Place(node, start, Edge, card.Width - Edge - start, card.Height - (2f * Edge));
    }

    private ColorImageNode Plain(Vector4 color)
    {
        var node = new ColorImageNode { DisplayedColor = color };
        node.AttachNode(card);
        return node;
    }
}

using System.Numerics;
using KamiToolKit.Core.Enums;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Simplified;
using Zenith.Core.Collectibles;

namespace Zenith.Ui.Native;

/// <summary>R-1642, R-1647, R-1720, R-2160: what is behind the texts of a card: its picture on the whole card, veiled under the texts, a glow and a frame of its colour.</summary>
internal sealed class CardBackdrop
{
    public const float Edge = 2f;

    private const float FadeStep = 7f;
    private const float VeilWidth = 322f; // even under the texts, then lighter until nothing
    private const float VeilEnd = 560f;
    private const float GlowWidth = 90f;
    private const float Dim = 0.78f; // the picture away from the mouse
    private const float Turn = 0.25f; // s, from a picture to another

    private readonly NodeBase card;
    private readonly ColorImageNode panel = new() { DisplayedColor = CardColours.Panel };
    private readonly IconImageNode art = Art();
    private readonly IconImageNode artOver = Art();
    private readonly SimpleImageNode scene = Scene(); // R-1873: the same two layers, for the loading screens
    private readonly SimpleImageNode sceneOver = Scene();
    private readonly ColorImageNode veil;
    private readonly Crossfade pictures = new();
    private bool loading; // a picture whose size is not known yet
    private readonly List<ColorImageNode> fade = [];
    private readonly List<ColorImageNode> glow = [];
    private readonly List<ColorImageNode> frame = [];

    public CardBackdrop(NodeBase card)
    {
        this.card = card;
        panel.AttachNode(card);
        art.AttachNode(card);
        artOver.AttachNode(card);
        scene.AttachNode(card);
        sceneOver.AttachNode(card);
        var (ground, most) = (CardColours.Panel, CardColours.Veil); // R-2240
        veil = Plain(ground with { W = most });
        for (var x = 0f; x < VeilEnd - VeilWidth; x += FadeStep)
        {
            var left = 1f - (x / (VeilEnd - VeilWidth));
            fade.Add(Plain(ground with { W = most * left * left * (3f - (2f * left)) }));
        }

        for (var x = 0f; x < GlowWidth; x += FadeStep)
        {
            glow.Add(Plain(ground));
        }

        for (var i = 0; i < 5; i++) // four sides, then the band at the left
        {
            frame.Add(Plain(ground));
        }
    }

    public void Reset(uint image) => pictures.Reset(image);

    /// <returns>Whether something changed.</returns>
    public bool Step(uint image, float seconds) => pictures.Step(image, seconds, Turn) || loading;

    /// <summary>The places of what does not move.</summary>
    public void Arrange()
    {
        var (width, height) = (card.Width, card.Height);
        Place(panel, 0f, 0f, width, height);
        var strip = height - (2f * Edge);
        Place(veil, Edge, Edge, VeilWidth, strip);
        for (var i = 0; i < fade.Count; i++)
        {
            Place(fade[i], Edge + VeilWidth + (i * FadeStep), Edge, FadeStep, strip);
        }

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
        accent = CardColours.Accent(accent);
        loading = false;
        var seen = entered * (Dim + ((1f - Dim) * lit));
        Paint(art, scene, pictures.Under, pictures.UnderAlpha * seen);
        Paint(artOver, sceneOver, pictures.Over, pictures.OverAlpha * seen);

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

    /// <summary>Without the automatic size of the icons, which ignores the part to show.</summary>
    private static IconImageNode Art() => new() { ImageNodeFlags = 0, WrapMode = WrapMode.Stretch };

    private static SimpleImageNode Scene() => new() { WrapMode = WrapMode.Stretch, IsVisible = false };

    private void Paint(IconImageNode node, SimpleImageNode zone, uint image, float alpha)
    {
        var path = ZonePicture.PathOf(image);
        zone.IsVisible = path is not null && alpha > 0f;
        if (path is not null)
        {
            if (zone.TexturePath != path)
            {
                zone.LoadTexture(path, false); // not one of the themes of the interface
            }

            zone.Alpha = alpha;
            Fill(zone, new Vector2(ZonePicture.Left, ZonePicture.Top), new Vector2(ZonePicture.Width, ZonePicture.Height));
            node.IsVisible = false;
            return;
        }

        node.IsVisible = image != 0 && alpha > 0f;
        if (image != 0 && node.IconId != image)
        {
            node.IconId = image;
        }

        node.Alpha = alpha;
        if (!node.IsVisible)
        {
            return;
        }

        var size = node.ActualTextureSize; // in the units of the parts, whatever the resolution of the interface
        if (size.X <= 1f || size.Y <= 1f)
        {
            node.IsVisible = false;
            loading = true;
            return;
        }

        Fill(node, Vector2.Zero, size);
    }

    /// <summary>R-2160: the whole card, with the middle of the picture.</summary>
    private void Fill(SimpleImageNode node, Vector2 from, Vector2 size)
    {
        var (width, height) = (card.Width - (2f * Edge), card.Height - (2f * Edge));
        var part = SideContents.Crop((size.X, size.Y), (width, height));
        node.TextureCoordinates = from + new Vector2(part.X, part.Y);
        node.TextureSize = new Vector2(part.Width, part.Height);
        Place(node, Edge, Edge, width, height);
    }

    private ColorImageNode Plain(Vector4 color)
    {
        var node = new ColorImageNode { DisplayedColor = color };
        node.AttachNode(card);
        return node;
    }
}

using System.Numerics;
using Zenith.Core.Collectibles;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Simplified;

namespace Zenith.Ui.Native;

/// <summary>R-356, R-800, R-1359: the image of a portrait frame or of a hairstyle, or a card with its stars, its type and its values.</summary>
internal sealed class PictureNode : ResNode
{
    public static readonly Vector2 ImageSize = new(216f, 288f);

    /// <summary>R-1359: that of a hairstyle.</summary>
    public static readonly Vector2 SquareSize = new(192f, 192f);

    /// <summary>R-1631: an image of an adventurer plate, as large as the room of a frame allows.</summary>
    private static Vector2 Within((float Width, float Height) size) => new Vector2(size.Width, size.Height) * Math.Min(ImageSize.X / size.Width, ImageSize.Y / size.Height);

    /// <summary>The size of what is shown, before any scale.</summary>
    public Vector2 Extent { get; private set; } = ImageSize;

    private static readonly Vector2 WideSize = new(420f, 238f); // R-1901: a route, 480x272
    private static readonly Vector2 CardSize = new(104f, 128f); // in the game's drawing of a card (CardTripleTriad), whose places are used here
    private static readonly Vector2[] StarPlaces = [new(16f, 4f), new(7f, 10f), new(24f, 10f), new(11f, 19f), new(21f, 19f)];
    private static readonly Vector2[] ValuePlaces = [new(44f, 90f), new(56f, 96f), new(44f, 102f), new(32f, 96f)]; // top, right, bottom, left
    private const float ValueSide = 16f;

    private readonly List<SimpleImageNode> stars = [];
    private readonly List<TextNode> values = [];
    private readonly ResNode drawing; // R-800
    private readonly SimpleImageNode shade;
    private readonly SimpleImageNode symbol;
    private readonly IconImageNode image;
    private readonly List<IconImageNode> layers = []; // R-1622

    public PictureNode()
    {
        Size = ImageSize;
        image = new IconImageNode { Size = ImageSize, FitTexture = true };
        image.AttachNode(this);
        for (var i = 0; i < 2; i++)
        {
            var layer = new IconImageNode { Size = ImageSize, FitTexture = true, IsVisible = false };
            layer.AttachNode(this);
            layers.Add(layer);
        }

        drawing = new ResNode { Position = CardOffset, Size = CardSize, Scale = new Vector2(CardScale, CardScale), IsVisible = false };
        drawing.AttachNode(this);
        stars.AddRange(StarPlaces.Select(at => Part(drawing, at, 0f, 128f, 16f)));
        symbol = Part(drawing, new Vector2(79f, 2f), 38f, 128f, 22f);
        shade = Part(drawing, new Vector2(37f, 89f), 0f, 150f, 30f);
        foreach (var at in ValuePlaces)
        {
            var value = new TextNode // not in the scaled node: a sharp text
            {
                Position = CardOffset + (at * CardScale),
                Size = new Vector2(ValueSide, ValueSide) * CardScale,
                AlignmentType = AlignmentType.Center,
                FontType = FontType.MiedingerMed,
                FontSize = 23,
                TextFlags = TextFlags.Edge,
                TextColor = Labels.White,
                TextOutlineColor = new Vector4(0f, 0f, 0f, 1f),
            };
            value.AttachNode(this);
            values.Add(value);
        }
    }

    private static float CardScale => ImageSize.X / CardSize.X;

    /// <summary>A card is less high than a frame.</summary>
    private static Vector2 CardOffset => new(0f, (ImageSize.Y - (CardSize.Y * CardScale)) / 2f);

    /// <param name="card">Null for a frame.</param>
    /// <param name="square">R-1359.</param>
    /// <param name="over">R-1622: what is over the image.</param>
    /// <param name="wide">R-1901.</param>
    public void Show(uint icon, CardFacts? card, bool square = false, IReadOnlyList<uint>? over = null, bool wide = false)
    {
        for (var i = 0; i < layers.Count; i++)
        {
            layers[i].IsVisible = i < (over?.Count ?? 0);
            if (over is not null && i < over.Count)
            {
                layers[i].IconId = over[i];
            }
        }

        Extent = wide ? WideSize : square ? SquareSize : PortraitKits.SizeOf(icon) is { } size ? Within(size) : ImageSize;
        image.IconId = icon;
        image.Position = card is null ? Vector2.Zero : CardOffset;
        image.Size = card is null ? Extent : CardSize * CardScale;
        drawing.IsVisible = card is not null;
        for (var i = 0; i < stars.Count; i++)
        {
            stars[i].IsVisible = i < (card?.Stars ?? 0);
        }

        symbol.IsVisible = Cards.Symbol(card) is not null;
        if (Cards.Symbol(card) is { } u)
        {
            symbol.TextureCoordinates = new Vector2(u, 128f);
        }

        var digits = Cards.Digits(card);
        shade.IsVisible = digits.Count > 0;
        for (var i = 0; i < values.Count; i++)
        {
            values[i].IsVisible = digits.Count > 0;
            values[i].String = digits.Count > 0 ? digits[i] : string.Empty;
        }
    }

    private static SimpleImageNode Part(ResNode parent, Vector2 at, float u, float v, float side)
    {
        var node = new SimpleImageNode { TexturePath = "ui/uld/CardTripleTriad.tex", TextureCoordinates = new Vector2(u, v), TextureSize = new Vector2(side, side), Size = new Vector2(side, side), Position = at };
        node.AttachNode(parent);
        return node;
    }
}

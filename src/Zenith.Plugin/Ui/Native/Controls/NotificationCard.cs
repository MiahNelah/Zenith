using System.Diagnostics;
using System.Numerics;
using Dalamud.Interface.Utility;
using Zenith.Core.Notifications;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Simplified;
using KamiToolKit.UI.Overlays.UiOverlay;

namespace Zenith.Ui.Native;

/// <summary>
/// Spec F178: the game's notice of an atma ("_TextRelicAtma"), made again from its own file: same pictures, places, fonts and animation.
/// The game has no known function to show its own one.
/// </summary>
internal sealed class NotificationCard : OverlayNode
{
    private const string Board = "ui/uld/TextRelicAtma.tex";
    private const string Lights = "ui/uld/ScreenInfo.tex";
    private const float CardWidth = 360f;
    private const float CardHeight = 88f;
    private const float NameLeft = 82f;
    private const float NameRoom = 254f;
    private const float IconLeft = 28f;

    private readonly Func<Vector2, Vector2, Vector2> place;

    private readonly WaitingCards queue = new();
    private readonly Stopwatch clock = new();
    private readonly ResNode panel;
    private readonly ResNode halo;
    private readonly ResNode flash;
    private readonly SimpleNineGridNode glow;
    private readonly ResNode content;
    private readonly ResNode slot;
    private readonly ItemZoneNode zone; // R-1686
    private byte sound; // R-1684: still to be heard
    private readonly IconImageNode icon;
    private readonly TextNode title;
    private readonly TextNode name;

    /// <param name="place">R-1685: from the size of the card and that of the screen.</param>
    public NotificationCard(Func<Vector2, Vector2, Vector2> place)
    {
        this.place = place;
        Size = new Vector2(CardWidth, CardHeight);
        panel = Shape();
        halo = Shape();
        flash = Shape();
        glow = new SimpleNineGridNode
        {
            TexturePath = Lights,
            TextureCoordinates = new Vector2(108f, 128f),
            TextureSize = new Vector2(108f, 36f),
            Size = new Vector2(CardWidth, 20f),
            Origin = new Vector2(CardWidth / 2f, 10f),
        };
        glow.AttachNode(this);
        content = new ResNode { Size = Size };
        content.AttachNode(this);
        name = new TextNode
        {
            Position = new Vector2(NameLeft, 36f),
            Size = new Vector2(NameRoom, 24f),
            FontType = FontType.Axis,
            FontSize = 18,
            AlignmentType = AlignmentType.Left,
            TextFlags = TextFlags.Edge | TextFlags.Ellipsis,
        };
        name.AttachNode(content);
        slot = new ResNode { Position = new Vector2(IconLeft, 24f), Size = new Vector2(48f, 48f) };
        slot.AttachNode(content);
        icon = new IconImageNode { FitTexture = true, Position = new Vector2(4f, 3f), Size = new Vector2(40f, 40f) };
        icon.AttachNode(slot);
        new SimpleImageNode { TexturePath = "ui/uld/IconA_Frame.tex", TextureCoordinates = Vector2.Zero, TextureSize = new Vector2(48f, 48f), Size = new Vector2(48f, 48f) }.AttachNode(slot);
        zone = new ItemZoneNode { Size = new Vector2(48f, 48f) };
        zone.AttachNode(slot);
        title = new TextNode
        {
            Position = new Vector2(0f, 8f),
            Size = new Vector2(CardWidth, 20f),
            FontSize = 14,
            AlignmentType = AlignmentType.Center,
            TextFlags = TextFlags.Glare,
        };
        title.AttachNode(content);
        IsVisible = false;
    }

    public override OverlayLayer OverlayLayer => OverlayLayer.AboveUserInterface;

    /// <summary>R-1683: shown at once, or after those that wait.</summary>
    public void Add(Announcement notice)
    {
        queue.Add(notice);
        if (!clock.IsRunning)
        {
            Next();
        }
    }

    protected override void OnUpdate()
    {
        if (clock.IsRunning && clock.Elapsed.TotalSeconds >= CardMotion.Seconds)
        {
            Next();
        }

        if (clock.IsRunning)
        {
            Move();
        }

        if (sound != 0 && clock.Elapsed.TotalSeconds >= CardMotion.SoundDelay)
        {
            Services.Notifier.Preview(sound);
            sound = 0;
        }
    }

    private void Next()
    {
        if (zone.ItemTooltip != 0)
        {
            zone.HideTooltip(); // the mouse may still be over a card that goes away
            zone.SetTooltip(0, string.Empty);
        }

        if (queue.Next(L.Language) is not { } notice)
        {
            clock.Reset();
            IsVisible = false;
            return;
        }

        const uint Ink = 1, TitleEdge = 28, NameEdge = 7; // UIColor rows, in the theme of the game
        var heading = notice.Title.ToUpperInvariant();
        title.FontType = heading.All(c => c < '\u0180') ? FontType.MiedingerMed : FontType.Axis; // the first one has no Japanese
        title.String = heading;
        name.String = notice.Name;
        (title.TextColor, title.TextOutlineColor) = (ColorHelper.GetColor(Ink), ColorHelper.GetColor(TitleEdge));
        (name.TextColor, name.TextOutlineColor) = (ColorHelper.GetColor(Ink), ColorHelper.GetColor(NameEdge));
        slot.IsVisible = notice.Icon != 0;
        if (notice.Icon != 0)
        {
            icon.IconId = notice.Icon;
        }

        name.X = notice.Icon != 0 ? NameLeft : IconLeft;
        name.Width = NameRoom + NameLeft - name.X;
        clock.Restart();
        Move();
        IsVisible = true;
        sound = notice.Sound;
        if (notice.Icon != 0 && notice.Item != 0)
        {
            zone.SetTooltip(notice.Item, string.Empty); // once visible: the game then takes note of where the mouse can be
        }
    }

    /// <summary>R-1682.</summary>
    private void Move()
    {
        Position = place(new Vector2(CardWidth, CardHeight), ImGuiHelpers.MainViewport.Size);
        var frame = CardMotion.FrameAt(clock.Elapsed.TotalSeconds);
        Set(panel, CardMotion.Panel.At(frame));
        Set(halo, CardMotion.Halo.At(frame));
        Set(flash, CardMotion.Flash.At(frame));
        Set(glow, CardMotion.Glow.At(frame));
        Set(content, CardMotion.Content.At(frame));
    }

    private static void Set(NodeBase node, CardFrame at)
        => (node.Position, node.Scale, node.Alpha, node.MultiplyColor, node.AddColor) = (at.Position, at.Scale, at.Alpha, at.Multiply, at.Add);

    /// <summary>
    /// The rounded panel of the game: a corner and a piece of edge, turned over and repeated. The last column of the corner is left out:
    /// smoothed with the empty side of the picture, it drew a dark line.
    /// </summary>
    private ResNode Shape()
    {
        const float Side = 32f;
        const float Corner = Side - 1f;
        const float Whole = 8f * Side;
        var shape = new ResNode { Size = new Vector2(Whole, 2f * Side), Origin = new Vector2(Whole / 2f, Side) };
        shape.AttachNode(this);
        void Piece(float x, float width, bool corner, bool low, bool turned)
        {
            var flags = turned ? ImageNodeFlags.FlipH : 0;
            flags |= corner == low ? ImageNodeFlags.FlipV : 0; // the corner is an upper one, the edge a lower one
            new SimpleImageNode
            {
                TexturePath = Board,
                TextureCoordinates = new Vector2(0f, corner ? Side : 0f),
                TextureSize = new Vector2(width, Side),
                Size = new Vector2(width, Side),
                Position = new Vector2(x, low ? Side : 0f),
                ImageNodeFlags = flags,
            }.AttachNode(shape);
        }

        foreach (var low in new[] { false, true })
        {
            Piece(0f, Corner, true, low, false);
            for (var x = Corner; x < Whole - Corner; x += Side)
            {
                Piece(x, Math.Min(Side, Whole - Corner - x), false, low, false);
            }

            Piece(Whole - Corner, Corner, true, low, true);
        }

        return shape;
    }
}

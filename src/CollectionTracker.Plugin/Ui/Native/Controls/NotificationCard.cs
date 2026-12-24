using System.Diagnostics;
using System.Numerics;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Overlays.UiOverlay;

namespace CollectionTracker.Ui.Native;

/// <summary>
/// Spec R-429: a small titleless window over the interface, like the game's atma notices: the game's item slot with
/// the icon, the plugin name and the message. Fades in, stays, fades out.
/// </summary>
internal sealed class NotificationCard : OverlayNode
{
    public const float CardWidth = 340f;
    public const float CardHeight = 76f;

    private const double FadeIn = 0.25;
    private const double Stay = 5.0;
    private const double FadeOut = 0.6;

    private readonly Stopwatch clock = Stopwatch.StartNew();

    public NotificationCard(string message, uint icon)
    {
        Size = new Vector2(CardWidth, CardHeight);
        var background = new WindowBackgroundTextureNode(false) { Size = Size };
        background.AttachNode(this);
        var textX = 16f;
        if (icon != 0)
        {
            var slot = new IconNode { Position = new Vector2(14f, 14f), Size = new Vector2(48f, 48f), IconId = icon };
            slot.AttachNode(this);
            textX = 72f;
        }

        var title = new TextNode
        {
            Position = new Vector2(textX, 12f),
            Size = new Vector2(CardWidth - textX - 12f, 18f),
            String = "Collection Tracker",
            FontSize = 12,
            TextColor = Labels.Grey,
        };
        title.AttachNode(this);
        var text = new TextNode
        {
            Position = new Vector2(textX, 30f),
            Size = new Vector2(CardWidth - textX - 12f, 36f),
            String = message,
            FontSize = 14,
            TextFlags = TextFlags.WordWrap | TextFlags.MultiLine,
            TextColor = Labels.White,
        };
        text.AttachNode(this);
        Alpha = 0f;
    }

    public override OverlayLayer OverlayLayer => OverlayLayer.AboveUserInterface;

    /// <summary>Faded out: can be removed.</summary>
    public bool Done => clock.Elapsed.TotalSeconds >= FadeIn + Stay + FadeOut;

    /// <summary>Its place in the stack (0 at the top).</summary>
    public int Slot { get; set; }

    protected override void OnUpdate()
    {
        var t = clock.Elapsed.TotalSeconds;
        Alpha = (float)(t < FadeIn ? t / FadeIn
            : t < FadeIn + Stay ? 1.0
            : Math.Max(0.0, 1.0 - ((t - FadeIn - Stay) / FadeOut)));
        var screen = ImGuiHelpers.MainViewport.Size;
        Position = new Vector2((screen.X - CardWidth) / 2f, (screen.Y * 0.16f) + (Slot * (CardHeight + 6f)));
        IsVisible = !Done;
    }
}

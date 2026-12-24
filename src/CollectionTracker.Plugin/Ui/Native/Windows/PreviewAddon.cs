using System.Numerics;
using CollectionTracker.Core.Collectibles;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;

namespace CollectionTracker.Ui.Native;

/// <summary>
/// Spec R-356: the large image of a portrait frame, in a window of its own. Another frame replaces the image.
/// </summary>
internal sealed unsafe class PreviewAddon : NativeAddon
{
    private const float NameHeight = 22f;

    /// <summary>The image of a card: this and its row.</summary>
    public const uint FirstCard = 87000;

    private CardFacts? card;
    private PictureNode? picture;
    private TextNode? label;
    private uint icon;
    private string name = string.Empty;

    /// <summary>The window size that holds the image and its name.</summary>
    public static Vector2 WindowSize => PictureNode.ImageSize + new Vector2(32f, 86f);

    /// <summary>Where to put the window at its next update (screen position), once.</summary>
    public Vector2? Dock { get; set; }

    public void Show(uint iconId, string frameName, CardFacts? shownCard)
    {
        card = shownCard;
        icon = iconId;
        name = frameName;
        Draw();
    }

    private void Draw()
    {
        if (picture is not null && label is not null)
        {
            picture.Show(icon, card);
            label.String = Cards.TypeOf(card) is { } type ? $"{name} ({type})" : name;
        }
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        picture = new PictureNode { Position = ContentStartPosition + new Vector2(MathF.Max(0f, (ContentSize.X - PictureNode.ImageSize.X) / 2f), 0f) };
        picture.AttachNode(this);
        label = new TextNode
        {
            Position = new Vector2(ContentStartPosition.X, ContentStartPosition.Y + PictureNode.ImageSize.Y + 4f),
            Size = new Vector2(ContentSize.X, NameHeight),
            AlignmentType = AlignmentType.Center,
            TextFlags = TextFlags.Ellipsis,
        };
        label.AttachNode(this);
        Draw();
    }

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        if (Dock is { } dock)
        {
            Dock = null;
            SetWindowPosition(dock);
        }
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        base.OnFinalize(addon);
        picture = null;
        label = null;
    }
}

using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;

namespace Zenith.Ui.Native;

/// <summary>What the lines of the loot window need.</summary>
internal sealed record LootLinks(Action<InfoTarget> Open, Func<LootItem, bool> IsWished);

/// <summary>Spec R-1931: a title with its count, or a line of icons, a star on what is wished.</summary>
internal sealed class LootLineNode : ListItemNode<LootLine>, IListItemNode
{
    public const int Icons = 8;
    private const float Start = 4f;
    private const float CountWidth = 70f;
    private const float StarSide = 16f;
    private const uint Usual = 14;
    private const uint Small = 12;

    private readonly CategoryTextNode title = new();
    private readonly TextNode count = new() { FontSize = 14, AlignmentType = AlignmentType.Right };
    private readonly HorizontalLineNode under = new();
    private readonly List<ItemSlot> slots = [];
    private readonly List<TextNode> stars = [];
    private LootLine? shown;

    public LootLineNode()
    {
        title.TextFlags = TextFlags.Ellipsis; // not the size of its text, which would cut it before the end of the line
        title.AttachNode(this);
        count.AttachNode(this);
        under.AttachNode(this);
        for (var i = 0; i < Icons; i++) // all from the start (R-594)
        {
            slots.Add(new ItemSlot(this));
        }

        for (var i = 0; i < Icons; i++)
        {
            var star = new TextNode
            {
                String = "★", FontSize = 14, TextColor = Labels.Yellow, TextOutlineColor = new Vector4(0f, 0f, 0f, 1f), TextFlags = TextFlags.Edge, AlignmentType = AlignmentType.Center,
                Position = SlotAt(i) + new Vector2(ItemSlot.Side - StarSide + 2f, -2f), Size = new Vector2(StarSide, StarSide), IsVisible = false,
            };
            star.AttachNode(this);
            stars.Add(star);
        }
    }

    public static float ItemHeight => 38f;

    /// <summary>That of a line.</summary>
    public static float Room => Start + (Icons * ItemSlot.Pitch);

    private static Vector2 SlotAt(int index) => new(Start + (index * ItemSlot.Pitch), 3f);

    protected override void SetNodeData(LootLine itemData)
    {
        EnableSelection = false;
        EnableHighlight = false;
        var links = ReferenceData as LootLinks;
        count.String = itemData.Count;
        count.TextColor = itemData.Done ? Labels.Green : Labels.White;
        shown = itemData;
        Entitle();
        for (var i = 0; i < Icons; i++)
        {
            var item = itemData.Items.ElementAtOrDefault(i);
            slots[i].Show(item, SlotAt(i), links?.Open);
            stars[i].IsVisible = item is not null && links?.IsWished(item) == true;
        }

        title.IsVisible = count.IsVisible = under.IsVisible = itemData.Title is not null; // last: a text shows its node again
    }

    /// <summary>All the room the count leaves; smaller when it is long, then cut, whole under the mouse.</summary>
    private void Entitle()
    {
        if (shown is null || Width <= CountWidth)
        {
            return; // called again with its size
        }

        var (name, told) = (shown.Title ?? string.Empty, shown.Count);
        var room = Width - 4f - (told.Length == 0 ? 0f : MathF.Ceiling(count.GetTextDrawSize(told, false).X) + 10f);
        bool Fits() => title.GetTextDrawSize(name, false).X + 4f <= room;
        title.FontSize = Usual;
        if (!Fits())
        {
            title.FontSize = Small;
        }

        title.TextTooltip = Fits() ? string.Empty : name;
        CardBackdrop.Place(title, 0f, 4f, room, 22f); // it adds 8 to its height
        title.String = name;
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        CardBackdrop.Place(count, Width - CountWidth - 4f, 8f, CountWidth, 22f);
        CardBackdrop.Place(under, 0f, 31f, Width, 4f);
        Entitle();
        title.IsVisible = shown?.Title is not null;
    }
}

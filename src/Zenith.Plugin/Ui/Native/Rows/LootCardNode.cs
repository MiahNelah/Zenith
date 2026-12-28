using System.Globalization;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>What a card says, whatever it is about. <see cref="Key"/>: tells it from another one.</summary>
internal sealed record LootCard(uint Key, string Title, string Subtitle, IReadOnlyList<SideCount> Counts, IReadOnlyList<LootItem> Loot, Vector4 Accent)
{
    /// <summary>At the right of the title.</summary>
    public string Corner { get; init; } = string.Empty;

    public bool CornerDone { get; init; }

    /// <summary>At the bottom left.</summary>
    public string Foot { get; init; } = string.Empty;

    public Vector4 FootColour { get; init; } = CardColours.Soft;

    public bool Done { get; init; }

    public uint Image { get; init; }

    public uint Icon { get; init; }

    /// <summary>What has no place among the icons.</summary>
    public int More { get; init; }

    /// <summary>Null for a card that leads nowhere.</summary>
    public Action? Open { get; init; }
}

/// <summary>Spec R-1820, R-1830: a card on a picture: its progress at the left, icons of items at the right.</summary>
internal sealed class LootCardNode : ListItemNode<LootCard>, IListItemNode
{
    private const float Pad = EventCards.Pad;
    private const float TextWidth = 390f;
    private const float CornerWidth = 100f;
    private const float FadeWidth = 455f;
    private const float MoreWidth = 60f;
    private const float Slide = 9f;
    private const float Speed = 5f;
    private const float Emblem = 40f;

    private readonly CardBackdrop back;
    private readonly IconImageNode emblem = new() { FitTexture = true };
    private readonly TextNode title;
    private readonly TextNode subtitle;
    private readonly TextNode corner;
    private readonly TextNode foot;
    private readonly TextNode finished;
    private readonly TextNode more;
    private readonly List<SideBar> bars = [];
    private readonly List<ItemSlot> slots = [];
    private LootCard? shown; // ItemData still holds the former card while the new one is set
    private float entered;
    private float lit;
    private bool overCard;

    public LootCardNode()
    {
        back = new CardBackdrop(this, FadeWidth);
        emblem.AttachNode(this);
        title = Write(34, Labels.White);
        subtitle = Write(12, CardColours.Soft);
        corner = Write(34, Labels.White);
        corner.AlignmentType = AlignmentType.Right;
        corner.FontType = FontType.TrumpGothic;
        foot = Write(13, CardColours.Soft);
        finished = Write(13, Labels.Green);
        finished.AlignmentType = AlignmentType.Right;
        more = Write(14, Labels.White);
        more.AlignmentType = AlignmentType.Right;
        for (var i = 0; i < 3; i++)
        {
            bars.Add(new SideBar(this));
        }

        AddEvent(AtkEventType.MouseClick, () =>
        {
            shown?.Open?.Invoke();
        });
        AddEvent(AtkEventType.MouseOver, () => overCard = true);
        AddEvent(AtkEventType.MouseOut, () => overCard = false);
        for (var i = 0; i < EventCards.MostLoot; i++) // all from the start (R-594)
        {
            slots.Add(new ItemSlot(this));
        }
    }

    /// <summary>For a list of cards of one height only, which these do not have (R-1823).</summary>
    public static float ItemHeight => EventCards.BarsTop + EventCards.Foot;

    /// <summary>R-1643: the movement from its beginning.</summary>
    public void Restart()
    {
        entered = 0f;
        lit = 0f;
        overCard = false;
        foreach (var bar in bars)
        {
            bar.Restart();
        }

        Move();
    }

    /// <summary>At every update while the card is shown.</summary>
    public void Tick(float seconds)
    {
        var (in0, lit0) = (entered, lit);
        entered = SideContents.Ease(entered, 1f, seconds, Speed);
        lit = SideContents.Ease(lit, overCard ? 1f : 0f, seconds, 2f * Speed);
        foreach (var bar in bars)
        {
            bar.Tick(seconds, Speed);
        }

        if (back.Step(shown?.Image ?? 0, seconds) || entered != in0 || lit != lit0)
        {
            Move();
        }
    }

    protected override void SetNodeData(LootCard itemData)
    {
        EnableSelection = false; // the list gives its lines another value
        EnableHighlight = false;
        ShowClickableCursor = itemData.Open is not null;
        var another = shown?.Key != itemData.Key;
        shown = itemData;
        if (another)
        {
            back.Reset(itemData.Image);
        }

        emblem.IsVisible = itemData.Icon != 0;
        if (emblem.IsVisible)
        {
            emblem.IconId = itemData.Icon;
        }

        var latin = L.Language != Language.Japanese; // the narrow font has no Japanese
        title.FontType = latin ? FontType.TrumpGothic : FontType.Axis;
        title.FontSize = latin ? 34u : 20u;
        title.String = itemData.Title;
        title.TextColor = itemData.Done ? Labels.Green : Labels.White;
        subtitle.String = itemData.Subtitle;
        corner.String = itemData.Corner;
        corner.TextColor = itemData.CornerDone ? Labels.Green : itemData.Accent;
        finished.String = itemData.Done ? L.T(Text.SideDone) : string.Empty;
        foot.String = itemData.Foot;
        foot.TextColor = itemData.FootColour;
        more.String = itemData.More > 0 ? $"+{itemData.More.ToString(CultureInfo.CurrentCulture)}" : string.Empty;
        for (var i = 0; i < bars.Count; i++)
        {
            bars[i].Show(itemData.Counts.ElementAtOrDefault(i), true);
        }

        Arrange();
        if (another)
        {
            Restart();
        }
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Arrange();
    }

    private TextNode Write(uint size, Vector4 color)
    {
        var node = new TextNode
        {
            FontSize = size,
            TextColor = color,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 1f),
            TextFlags = TextFlags.Ellipsis | TextFlags.Edge,
            AlignmentType = AlignmentType.Left,
        };
        node.AttachNode(this);
        return node;
    }

    /// <summary>The rewards at the bottom right, how many more above them.</summary>
    private void Arrange()
    {
        back.Arrange();
        const int Columns = EventCards.Columns;
        var loot = shown?.Loot ?? [];
        var lines = shown is null ? 0 : EventCards.LinesOf(loot.Count);
        var left = Width - Pad - (Columns * ItemSlot.Pitch);
        var top = Height - Pad - (lines * ItemSlot.Pitch);
        for (var i = 0; i < slots.Count; i++)
        {
            slots[i].Show(loot.ElementAtOrDefault(i), new Vector2(left + (i % Columns * ItemSlot.Pitch), top + (i / Columns * ItemSlot.Pitch)), ReferenceData as Action<InfoTarget>);
        }

        CardBackdrop.Place(more, Width - Pad - MoreWidth, top - EventCards.MoreLine, MoreWidth, 18f);
        Move();
    }

    /// <summary>The places and the colours of what moves.</summary>
    private void Move()
    {
        back.Paint(shown is null || shown.Done ? Labels.Green : shown.Accent, entered, lit);
        var x = Pad - ((1f - entered) * Slide);
        var beside = emblem.IsVisible ? Emblem + 10f : 0f;
        var shape = GameEvents.Shape(shown?.Icon ?? 0);
        CardBackdrop.Place(emblem, x + ((Emblem - (Emblem * shape)) / 2f), 8f, Emblem * shape, Emblem);
        CardBackdrop.Place(title, x + beside, 4f, TextWidth - beside - CornerWidth, 34f);
        CardBackdrop.Place(subtitle, x + beside + 1f, 37f, TextWidth - beside, 16f);
        CardBackdrop.Place(corner, x + TextWidth - CornerWidth, 6f, CornerWidth, 34f);
        for (var i = 0; i < bars.Count; i++)
        {
            bars[i].Place(x, EventCards.BarsTop + (i * EventCards.BarStep), TextWidth);
            bars[i].Alpha = entered;
        }

        CardBackdrop.Place(foot, x, Height - EventCards.Foot, TextWidth - 90f, 20f);
        CardBackdrop.Place(finished, x + TextWidth - 90f, Height - EventCards.Foot, 90f, 20f);
        foreach (var part in (NodeBase[])[emblem, title, subtitle, corner, foot, finished, more])
        {
            part.Alpha = entered;
        }
    }
}

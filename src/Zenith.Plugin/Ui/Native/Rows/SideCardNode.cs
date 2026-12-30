using System.Globalization;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Simplified;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Where the parts of a card lead.</summary>
internal sealed record SideLinks(Action<SideZone> Zone, Action<uint> Quest, Func<int?, string> Expansion);

/// <summary>
/// Spec R-1642, R-1643: the card of a side content: the picture of its most advanced zone, faded under the texts, its
/// progress, and a picture for each zone. Everything comes in with a movement and answers to the mouse.
/// </summary>
internal sealed class SideCardNode : ListItemNode<SideCard>, IListItemNode
{
    private const float Pad = 14f;
    private const float TilePad = 9f;
    private const float TileGap = 4f;
    private const float TextWidth = 420f;
    private const float PercentWidth = 110f;
    private const float Slide = 9f; // no further than the band at the left
    private const float Speed = 5f; // of the movements, per second
    private const int MostOthers = 3;
    private const int MostRanks = 2;
    private const float SmallLine = 13f;
    private const float TilesWidth = 570f;

    private readonly CardBackdrop back;
    private readonly IconImageNode emblem = new() { FitTexture = true };
    private readonly TextNode title;
    private readonly TextNode subtitle;
    private readonly TextNode percent;
    private readonly SideBar main;
    private readonly SideBar rewards;
    private readonly List<TextNode> others = [];
    private readonly List<TextNode> ranks = [];
    private readonly TextNode next;
    private readonly List<SideTileNode> tiles = [];
    private SideContent? content;
    private float entered; // 0 to 1
    private float lit;
    private bool overCard; // the game does not say in which order the mouse leaves a part and enters another
    private bool overNext;
    private bool overRank;

    public SideCardNode()
    {
        back = new CardBackdrop(this);
        emblem.AttachNode(this);
        title = Write(CardSizes.TitleFont, Inks.White);
        subtitle = Write(12, CardColours.Soft);
        percent = Write(CardSizes.TitleFont, Inks.White);
        percent.AlignmentType = AlignmentType.Right;
        percent.FontType = FontType.TrumpGothic;
        main = new SideBar(this, true);
        rewards = new SideBar(this, true);
        for (var i = 0; i < MostOthers; i++)
        {
            others.Add(Write(12, CardColours.Soft));
        }

        for (var i = 0; i < MostRanks; i++)
        {
            var rank = Write(12, CardColours.Soft);
            rank.ShowClickableCursor = true;
            rank.AddEvent(AtkEventType.MouseClick, OpenZone); // its tooltip takes the mouse from the card
            SheetHover.Watch(rank, SheetOfZone);
            rank.AddEvent(AtkEventType.MouseOver, () => overRank = true);
            rank.AddEvent(AtkEventType.MouseOut, () => overRank = false);
            ranks.Add(rank);
        }

        for (var i = 0; i < SideContents.MostZones; i++) // all from the start: the list looks for what can be clicked when it gets its rows
        {
            var tile = new SideTileNode { Open = zone => Links?.Zone(zone), IsVisible = false };
            tile.AttachNode(this);
            tiles.Add(tile);
        }

        next = Write(13, Inks.Yellow);
        next.AddEvent(AtkEventType.MouseClick, () =>
        {
            if (ItemData?.Next is { Quest: not 0 } quest)
            {
                Links?.Quest(quest.Quest);
            }
            else // as the rest of the card
            {
                OpenZone();
            }
        });
        SheetHover.Watch(next, () => ItemData?.Next is { Quest: not 0 } quest && Links is { } links ? () => links.Quest(quest.Quest) : SheetOfZone());
        next.AddEvent(AtkEventType.MouseOver, () => OverNext(true));
        next.AddEvent(AtkEventType.MouseOut, () => OverNext(false));
        AddEvent(AtkEventType.MouseClick, OpenZone);
        SheetHover.Watch(this, SheetOfZone);
        AddEvent(AtkEventType.MouseOver, () => overCard = true);
        AddEvent(AtkEventType.MouseOut, () => overCard = false);
    }

    /// <summary>The height of a card, chosen by the page.</summary>
    public static float Room { get; set; } = CardSizes.Least;

    public static float ItemHeight => Room;

    private SideLinks? Links => ReferenceData as SideLinks;

    private Action? SheetOfZone() => ItemData is { Shown.Masked: false } ? OpenZone : null; // R-2442

    private void OpenZone()
    {
        if (ItemData is { Shown: { Masked: false } zone })
        {
            Links?.Zone(zone);
        }
    }

    /// <summary>The colour of each content.</summary>
    private static Vector4 Accent(SideContent? content) => content switch
    {
        SideContent.Eureka => new Vector4(0.36f, 0.78f, 0.95f, 1f),
        SideContent.Bozja => new Vector4(0.90f, 0.36f, 0.28f, 1f),
        SideContent.Ishgard => new Vector4(0.47f, 0.62f, 0.98f, 1f),
        SideContent.Island => new Vector4(0.36f, 0.86f, 0.60f, 1f),
        SideContent.Occult => new Vector4(0.72f, 0.52f, 0.98f, 1f),
        _ => new Vector4(0.98f, 0.55f, 0.80f, 1f),
    };

    /// <summary>R-1643: the movement from its beginning.</summary>
    public void Restart()
    {
        entered = 0f;
        lit = 0f;
        overCard = false;
        overNext = false;
        overRank = false;
        foreach (var tile in tiles)
        {
            tile.Leave();
        }

        main.Restart();
        rewards.Restart();
        Move();
    }

    /// <summary>At every update while the card is shown.</summary>
    public void Tick(float seconds)
    {
        var (in0, lit0) = (entered, lit);
        entered = SideContents.Ease(entered, 1f, seconds, Speed);
        lit = SideContents.Ease(lit, overCard || overNext || overRank || tiles.Exists(t => t is { IsVisible: true, Under: true }) ? 1f : 0f, seconds, 2f * Speed);
        main.Tick(seconds, Speed);
        rewards.Tick(seconds, Speed);
        foreach (var tile in tiles.Where(t => t.IsVisible))
        {
            tile.Tick(seconds, 2f * Speed);
        }

        var over = tiles.Find(t => t is { IsVisible: true, Under: true })?.Image ?? 0;
        var turned = back.Step(over != 0 ? over : ItemData?.Shown.Image ?? 0, seconds); // R-1647
        if (turned || entered != in0 || lit != lit0)
        {
            Move();
        }
    }

    protected override void SetNodeData(SideCard itemData)
    {
        EnableSelection = false; // the list gives its lines another value
        EnableHighlight = false; // the card has its own
        ShowClickableCursor = !itemData.Shown.Masked;
        var another = content != itemData.Id;
        content = itemData.Id;
        if (another)
        {
            back.Reset(itemData.Shown.Image);
        }

        emblem.IsVisible = itemData.Shown.Area.Icon != 0;
        if (itemData.Shown.Area.Icon != 0)
        {
            emblem.IconId = itemData.Shown.Area.Icon;
        }

        var latin = L.Language != Language.Japanese; // the narrow font has no Japanese
        title.FontType = latin ? FontType.TrumpGothic : FontType.Axis;
        title.FontSize = latin ? CardSizes.TitleFont : CardSizes.TitleFontJapanese;
        title.String = itemData.Title;
        title.TextColor = itemData.Done ? Inks.Green : Inks.White;
        subtitle.String = string.Join("  ·  ", new[] { itemData.Expansion is { } expansion ? Links?.Expansion(expansion) : null, itemData.Level > 0 ? $"{L.T(Text.InfoLevel)} {itemData.Level.ToString(CultureInfo.CurrentCulture)}" : null }.Where(t => !string.IsNullOrEmpty(t)));
        percent.String = itemData.Known ? $"{MathF.Floor(itemData.Main.Ratio * 100f).ToString(CultureInfo.CurrentCulture)} %" : string.Empty;
        percent.TextColor = itemData.Main.Done ? Inks.Green : CardColours.Accent(Accent(content));
        main.Show(itemData.Main, itemData.Known);
        rewards.Show(itemData.Rewards, itemData.Known);
        for (var i = 0; i < others.Count; i++)
        {
            var count = itemData.Others.ElementAtOrDefault(i);
            others[i].String = count is null ? string.Empty : $"{count.Label}  {(itemData.Known ? count.Owned.ToString(CultureInfo.CurrentCulture) : "?")} / {count.Total.ToString(CultureInfo.CurrentCulture)}";
            others[i].TextColor = count?.Done == true ? Inks.Green : CardColours.Soft;
        }

        for (var i = 0; i < ranks.Count; i++)
        {
            var rank = itemData.Ranks.ElementAtOrDefault(i);
            ranks[i].String = rank?.Shown ?? string.Empty;
            ranks[i].TextColor = rank?.Done == true ? Inks.Green : CardColours.Soft;
            ranks[i].TextTooltip = rank is null ? string.Empty : rank.Tooltip.Length > 0 ? rank.Tooltip : rank.Shown;
            ranks[i].IsVisible = rank is not null;
        }

        next.String = itemData.Next is { } quest ? L.F(Text.SideNext, quest.Name) : string.Empty;
        next.IsVisible = itemData.Next is not null; // or it would take the clicks of the card
        next.TextTooltip = itemData.Next?.Name ?? string.Empty;
        next.ShowClickableCursor = itemData.Next is { Quest: not 0 };
        for (var i = 0; i < tiles.Count; i++)
        {
            tiles[i].IsVisible = i < itemData.Zones.Count;
            if (i < itemData.Zones.Count)
            {
                tiles[i].Show(itemData.Zones[i]);
            }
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
        var node = CardColours.Write(size, color);
        node.AttachNode(this);
        return node;
    }

    private void OverNext(bool on)
    {
        overNext = on && ItemData?.Next is { Quest: not 0 };
        next.TextColor = ColorOfNext();
    }

    private Vector4 ColorOfNext() => overNext ? Inks.White : Inks.Yellow;

    private static void Place(NodeBase node, float x, float y, float width, float height) => CardBackdrop.Place(node, x, y, width, height);

    /// <summary>The places of what does not move.</summary>
    private void Arrange()
    {
        back.Arrange();
        if (ItemData is { } card)
        {
            var (columns, width, height) = SideContents.Tile(card.Zones.Count, TilesWidth, Height - (2f * TilePad), TileGap);
            for (var i = 0; i < card.Zones.Count && i < tiles.Count; i++)
            {
                Place(tiles[i], Width - TilePad - ((columns - (i % columns)) * (width + TileGap)) + TileGap, TilePad + (i / columns * (height + TileGap)), width, height);
            }
        }

        Move();
    }

    /// <summary>R-1643: the places and the colours of what moves.</summary>
    private void Move()
    {
        const float Emblem = CardSizes.Emblem;
        var accent = ItemData?.Done == true ? Inks.Green : Accent(content);
        var away = (1f - entered) * Slide;
        back.Paint(accent, entered, lit);
        var x = Pad - away;
        Place(emblem, x, CardSizes.EmblemTop, Emblem, Emblem);
        Place(title, x + Emblem + 10f, CardSizes.TitleTop, TextWidth - Emblem - 10f - PercentWidth, CardSizes.TitleHeight);
        Place(subtitle, x + Emblem + 11f, CardSizes.SubtitleTop, TextWidth - Emblem - 11f - PercentWidth, CardSizes.SubtitleHeight);
        Place(percent, x + TextWidth - PercentWidth, 8f, PercentWidth, CardSizes.TitleHeight);
        var line = CardSizes.BarsTop + CardSizes.BarStep + CardSizes.BarHeight; // under the two bars
        var more = ItemData is { Ranks.Count: > 0, Others.Count: > 0 } ? SmallLine : 0f; // R-1651: a line of their own above the counts
        main.Place(x, CardSizes.BarsTop, TextWidth);
        rewards.Place(x, CardSizes.BarsTop + CardSizes.BarStep, TextWidth);
        main.Alpha = entered;
        rewards.Alpha = entered;
        var part0 = TextWidth / Math.Clamp(ItemData?.Others.Count ?? 1, 1, others.Count); // the whole width for those there are
        for (var i = 0; i < others.Count; i++)
        {
            Place(others[i], x + (i * part0), line + more, part0, 14f);
        }

        var rankWidth = TextWidth / Math.Clamp(ItemData?.Ranks.Count ?? 1, 1, ranks.Count);
        for (var i = 0; i < ranks.Count; i++)
        {
            Place(ranks[i], x + (i * rankWidth), line, rankWidth, 14f);
        }

        Place(next, x, Height - 17f, TextWidth, 15f);
        next.TextColor = ColorOfNext();
        foreach (var part in (NodeBase[])[emblem, title, subtitle, percent, next, .. others, .. ranks])
        {
            part.Alpha = entered;
        }

        foreach (var tile in tiles)
        {
            tile.Alpha = entered;
        }
    }
}

/// <summary>A label, its count and its bar, which fills itself.</summary>
internal sealed class SideBar
{
    private const float LabelHeight = 17f;
    private const float BarHeight = 12f;
    private const float CountWidth = 110f;
    private const float LongCount = 180f; // two numbers in millions (R-1883)

    private readonly TextNode label;
    private readonly TextNode count;
    private readonly StyledBar bar = new();
    private float countWidth = CountWidth;
    private float target;
    private float shown;

    private readonly bool within;

    /// <param name="within">R-1941: the words are written in the bar.</param>
    public SideBar(NodeBase parent, bool within = false)
    {
        this.within = within;
        if (within)
        {
            bar.AttachNode(parent); // under the words
        }

        label = Text(parent, AlignmentType.Left, within);
        count = Text(parent, AlignmentType.Right, within);
        if (!within)
        {
            bar.AttachNode(parent);
        }
    }

    /// <param name="onBar">R-2242: a bar is dark in every theme.</param>
    private static TextNode Text(NodeBase parent, AlignmentType side, bool onBar)
    {
        var node = CardColours.Write(13, onBar ? Labels.White : Inks.White, onBar);
        (node.TextFlags, node.AlignmentType) = (TextFlags.Edge, side);
        node.AttachNode(parent);
        return node;
    }

    /// <param name="value">Null for nothing.</param>
    public void Show(SideCount? value, bool known)
    {
        var culture = CultureInfo.CurrentCulture;
        label.IsVisible = count.IsVisible = bar.IsVisible = value is not null;
        label.String = value?.Label ?? string.Empty; // the game may ignore that it is hidden (R-870)
        count.String = value is null ? string.Empty : $"{(known ? value.Owned.ToString("N0", culture) : "?")} / {value.Total.ToString("N0", culture)}";
        countWidth = value is { Total: >= 100_000 } ? LongCount : CountWidth;
        count.TextColor = within ? Labels.White : known && value?.Done == true ? Inks.Green : Inks.White;
        target = known ? value?.Ratio ?? 0f : 0f;
        bar.Sync();
    }

    public float Alpha
    {
        set => label.Alpha = count.Alpha = bar.Alpha = value;
    }

    public void Restart()
    {
        shown = 0f;
        bar.Progress = 0f;
    }

    public void Tick(float seconds, float speed)
    {
        if (shown != target)
        {
            shown = SideContents.Ease(shown, target, seconds, speed);
            bar.Progress = shown;
        }
    }

    public void Place(float x, float y, float width)
    {
        if (within)
        {
            const float Inset = 7f;
            CardBackdrop.Place(label, x + Inset, y, width - countWidth - (2f * Inset), CardSizes.BarHeight);
            CardBackdrop.Place(count, x + width - countWidth - Inset, y, countWidth, CardSizes.BarHeight);
            bar.Position = new Vector2(x, y);
            if (bar.Width != width)
            {
                bar.Size = new Vector2(width, CardSizes.BarHeight);
            }

            return;
        }

        label.Position = new Vector2(x, y);
        label.Size = new Vector2(width - countWidth, LabelHeight);
        count.Position = new Vector2(x + width - countWidth, y);
        count.Size = new Vector2(countWidth, LabelHeight);
        bar.Position = new Vector2(x, y + LabelHeight + 1f);
        if (bar.Width != width)
        {
            bar.Size = new Vector2(width, BarHeight);
        }
    }
}

/// <summary>R-1642: the picture of a zone, dark while it is locked; a click opens its page.</summary>
internal sealed class SideTileNode : ResNode
{
    private const float Edge = 1f;
    private const float NameHeight = 17f;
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

    private SideZone? zone;
    private float lit;

    public SideTileNode()
    {
        foreach (var node in (NodeBase[])[border, back, image, shade, name])
        {
            node.AttachNode(this);
        }

        image.AddEvent(AtkEventType.MouseClick, () =>
        {
            if (zone is { Masked: false } known)
            {
                Open?.Invoke(known);
            }
        });
        SheetHover.Watch(image, () => zone is { Masked: false } at && Open is { } go ? () => go(at) : null);
        image.AddEvent(AtkEventType.MouseOver, () => Under = true);
        image.AddEvent(AtkEventType.MouseOut, () => Under = false);
    }

    public Action<SideZone>? Open { get; init; }

    /// <summary>0 for a hidden zone.</summary>
    public uint Image => zone?.Image ?? 0;

    /// <summary>The mouse is on it.</summary>
    public bool Under { get; private set; }

    public void Leave() => Under = false;

    public void Show(SideZone shown)
    {
        zone = shown;
        image.IsVisible = shown.Image != 0;
        if (shown.Image != 0)
        {
            image.IconId = shown.Image;
        }

        name.String = shown.Name;
        name.TextColor = shown.Open == false ? Labels.Grey : Labels.White;
        image.TextTooltip = shown.Masked ? string.Empty : string.Join("\n", new[] { shown.Name, shown.Open is not { } open ? null : open ? L.T(Text.SideOpen) : L.F(Text.SideLocked, shown.Area.QuestName ?? "?") }.OfType<string>());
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
        border.Size = Size;
        var inner = new Vector2(Math.Max(1f, Width - (2f * Edge)), Math.Max(1f, Height - (2f * Edge)));
        foreach (var node in (NodeBase[])[back, image])
        {
            node.Position = new Vector2(Edge, Edge);
            node.Size = inner;
        }

        shade.Position = new Vector2(Edge, Height - Edge - NameHeight);
        shade.Size = new Vector2(inner.X, NameHeight);
        name.Position = new Vector2(Edge + 3f, Height - Edge - NameHeight);
        name.Size = new Vector2(Math.Max(1f, inner.X - 6f), NameHeight);
    }

    private void Colour()
    {
        var usual = zone?.Open == false ? Locked : Open0;
        image.Alpha = usual + ((1f - usual) * lit * (zone?.Open == false ? 0.5f : 1f));
        border.DisplayedColor = Vector4.Lerp(zone?.Open == true ? Labels.Green with { W = 0.75f } : new Vector4(0.45f, 0.45f, 0.50f, 0.8f), Labels.White, lit);
    }
}

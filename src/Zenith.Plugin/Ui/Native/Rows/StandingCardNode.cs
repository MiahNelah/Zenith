using System.Globalization;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Where the parts of a card lead.</summary>
internal sealed record StandingLinks(Action<StandingCard> Open, Action<uint> Quest, Action<InfoTarget> Details, Func<StandingCard, IReadOnlyList<(RequestKind Kind, IReadOnlyList<LootItem> Items)>> Asked, Func<int?, string> Expansion);

/// <summary>
/// Spec R-1730: the card of a people, on the pictures of its story, or of a client, with their portrait and what they ask for.
/// It is also the top of their page.
/// </summary>
internal sealed class StandingCardNode : ListItemNode<StandingCard>, IListItemNode
{
    private const float Pad = 14f;
    private const float TextWidth = 390f;
    private const float RankWidth = 100f;
    private const float FadeWidth = 455f;
    private const float RightWidth = 452f;
    private const float TileGap = 5f;
    private const int Columns = 4;
    private const int MostSteps = 12;
    private const int Kinds = 3;
    private const int MostAsked = 5; // of a kind
    private const float KindWidth = 74f;
    private const float PortraitRatio = 200f / 240f;
    private const float Inset = 10f; // above and below the pictures
    private const float AskedFrom = 21f;
    private const float Slide = 9f;
    private const float Speed = 5f;
    private const float Coin = CardSizes.FootHeight;

    private readonly CardBackdrop back;
    private readonly IconImageNode portrait = new() { FitTexture = true };
    private readonly IconImageNode emblem = new() { FitTexture = true };
    private readonly TextNode title;
    private readonly TextNode subtitle;
    private readonly TextNode rank;
    private readonly List<SideBar> bars = [];
    private readonly List<PictureTileNode> tiles = [];
    private readonly IconImageNode coin = new() { FitTexture = true };
    private readonly TextNode held;
    private readonly ItemZoneNode purse;
    private readonly TextNode askedAt;
    private readonly (TextNode Kind, TextNode More, ItemSlot[] Slots)[] asked;
    private StandingCard? shown; // ItemData still holds the former card while the new one is set
    private float entered;
    private float lit;
    private bool overCard;

    public StandingCardNode()
    {
        back = new CardBackdrop(this, FadeWidth);
        portrait.AttachNode(this);
        emblem.AttachNode(this);
        title = Write(CardSizes.TitleFont, Labels.White);
        subtitle = Write(12, CardColours.Soft);
        rank = Write(CardSizes.TitleFont, Labels.White);
        rank.AlignmentType = AlignmentType.Right;
        rank.FontType = FontType.TrumpGothic;
        for (var i = 0; i < StandingCards.MostCounts; i++)
        {
            bars.Add(new SideBar(this, true));
        }

        coin.AttachNode(this);
        held = Write(13, Labels.White);
        askedAt = Write(13, CardColours.Soft);
        AddEvent(AtkEventType.MouseClick, () =>
        {
            if (shown is { Masked: false } card)
            {
                (ReferenceData as StandingLinks)?.Open(card);
            }
        });
        AddEvent(AtkEventType.MouseOver, () => overCard = true);
        AddEvent(AtkEventType.MouseOut, () => overCard = false);
        purse = new ItemZoneNode { Position = QuestInfoRowNode.Away };
        purse.AttachNode(this);
        for (var i = 0; i < MostSteps; i++) // all from the start (R-594)
        {
            var index = i;
            var tile = new PictureTileNode { Open = () => (ReferenceData as StandingLinks)?.Quest(shown?.Steps.ElementAtOrDefault(index)?.Quest.Id ?? 0), IsVisible = false };
            tile.AttachNode(this);
            tiles.Add(tile);
        }

        asked = [.. Enumerable.Range(0, Kinds).Select(_ => (Write(12, CardColours.Soft), Write(13, Labels.Grey), Enumerable.Range(0, MostAsked).Select(_ => new ItemSlot(this)).ToArray()))];
    }

    /// <summary>The height of a card, chosen by the page.</summary>
    public static float Room { get; set; } = CardSizes.Least;

    public static float ItemHeight => Room;

    /// <summary>The colour of each expansion.</summary>
    public static Vector4 Accent(StandingRow? row) => row?.Expansion switch
    {
        0 => new Vector4(0.46f, 0.70f, 0.98f, 1f),
        1 => new Vector4(0.56f, 0.86f, 0.96f, 1f),
        2 => new Vector4(0.95f, 0.45f, 0.36f, 1f),
        3 => new Vector4(0.72f, 0.52f, 0.98f, 1f),
        4 => new Vector4(0.98f, 0.76f, 0.46f, 1f),
        5 => new Vector4(0.44f, 0.86f, 0.66f, 1f),
        _ => new Vector4(0.78f, 0.80f, 0.86f, 1f),
    };

    /// <summary>R-1643: the movement from its beginning.</summary>
    public void Restart()
    {
        entered = 0f;
        lit = 0f;
        overCard = false;
        foreach (var tile in tiles)
        {
            tile.Leave();
        }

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
        var under = tiles.Find(t => t is { IsVisible: true, Under: true });
        entered = SideContents.Ease(entered, 1f, seconds, Speed);
        lit = SideContents.Ease(lit, overCard || under is not null ? 1f : 0f, seconds, 2f * Speed);
        foreach (var bar in bars)
        {
            bar.Tick(seconds, Speed);
        }

        foreach (var tile in tiles.Where(t => t.IsVisible))
        {
            tile.Tick(seconds, 2f * Speed);
        }

        var turned = back.Step(under is { Image: not 0 } ? under.Image : shown?.Image ?? 0, seconds);
        if (turned || entered != in0 || lit != lit0)
        {
            Move();
        }
    }

    protected override void SetNodeData(StandingCard itemData)
    {
        EnableSelection = false; // the list gives its lines another value
        EnableHighlight = false;
        ShowClickableCursor = !itemData.Masked;
        var another = shown is not { } former || (former.Kind, former.Row.Id) != (itemData.Kind, itemData.Row.Id);
        shown = itemData;
        if (another)
        {
            back.Reset(itemData.Image);
        }

        var client = itemData.Row.Requests.Count > 0; // their icon is a portrait
        Picture(portrait, client && !itemData.Masked ? itemData.Row.Icon : 0);
        Picture(emblem, client || itemData.Masked ? 0 : itemData.Row.Icon);
        var culture = CultureInfo.CurrentCulture;
        var latin = L.Language != Language.Japanese; // the narrow font has no Japanese
        title.FontType = latin ? FontType.TrumpGothic : FontType.Axis;
        title.FontSize = latin ? CardSizes.TitleFont : CardSizes.TitleFontJapanese;
        title.String = itemData.Title;
        title.TextColor = itemData.Done ? Labels.Green : Labels.White;
        subtitle.String = string.Join("  ·  ", new[]
        {
            (ReferenceData as StandingLinks)?.Expansion(itemData.Row.Expansion),
            itemData.Row.Level > 0 ? $"{L.T(Text.InfoLevel)} {itemData.Row.Level.ToString(culture)}" : null,
        }.Where(t => !string.IsNullOrEmpty(t)));
        rank.String = $"{itemData.Rank?.ToString(culture) ?? "?"} / {itemData.Row.Last.ToString(culture)}";
        rank.TextColor = itemData.Rank >= itemData.Row.Last ? Labels.Green : Accent(itemData.Row);
        IReadOnlyList<SideCount> counts = itemData.Week is { } week ? [.. itemData.Counts, week] : itemData.Counts;
        for (var i = 0; i < bars.Count; i++)
        {
            bars[i].Show(counts.ElementAtOrDefault(i), itemData.Known || (i > 0 && itemData.Week is null)); // the quests and the goods have states of their own
        }

        ShowPurse(itemData, culture);
        for (var i = 0; i < tiles.Count; i++)
        {
            tiles[i].IsVisible = i < itemData.Steps.Count;
            if (i < itemData.Steps.Count)
            {
                var step = itemData.Steps[i];
                tiles[i].Show(new PictureTile(step.Image, step.Masked ? step.Name : string.Empty, step.Name, step.State == RowStatus.Missing, step.State == RowStatus.Owned, step.Masked, []));
            }
        }

        ShowAsked(itemData);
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

    private static void Picture(IconImageNode node, uint icon)
    {
        node.IsVisible = icon != 0;
        if (icon != 0)
        {
            node.IconId = icon;
        }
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

    /// <summary>The currency of a people, with what the character has of it.</summary>
    private void ShowPurse(StandingCard card, CultureInfo culture)
    {
        var money = card.Masked ? null : card.Row.Currency;
        Picture(coin, money?.Icon ?? 0);
        held.String = money is null ? string.Empty : card.Held is { } count ? $"{count.ToString("N0", culture)}  {money.Value.Name}" : money.Value.Name;
        var item = money?.Item ?? 0;
        purse.SetTooltip(item, string.Empty);
        purse.Target = item == 0 ? null : () => new MenuTarget(item, money!.Value.Name);
        purse.Click = item == 0 ? null : () => (ReferenceData as StandingLinks)?.Details(new InfoTarget(InfoKind.Item, item));
    }

    /// <summary>R-1733.</summary>
    private void ShowAsked(StandingCard card)
    {
        var links = ReferenceData as StandingLinks;
        var all = links?.Asked(card) ?? [];
        askedAt.String = all.Count == 0 ? string.Empty : L.F(Text.StandingAsked, card.AskedRank);
        for (var i = 0; i < asked.Length; i++)
        {
            var (kind, items) = i < all.Count ? all[i] : (default, []);
            asked[i].Kind.String = i >= all.Count ? string.Empty : L.T(kind switch { RequestKind.Craft => Text.RequestCraft, RequestKind.Gathering => Text.OriginGathering, _ => Text.OriginFishing });
            asked[i].More.String = items.Count > MostAsked ? $"+{items.Count - MostAsked}" : string.Empty;
            for (var n = 0; n < MostAsked; n++)
            {
                asked[i].Slots[n].Show(items.ElementAtOrDefault(n), new Vector2(Width - Pad - RightWidth + KindWidth + (n * ItemSlot.Pitch), AskedTop(i)), links?.Details);
            }
        }
    }

    private float AskedTop(int kind) => AskedFrom + (kind * MathF.Floor((Height - AskedFrom - 2f) / Kinds));

    private void Arrange()
    {
        back.Arrange();
        var side = Height - (2f * CardBackdrop.Edge);
        var width = MathF.Floor(side * PortraitRatio);
        CardBackdrop.Place(portrait, Width - CardBackdrop.Edge - width, CardBackdrop.Edge, width, side);
        var left = Width - Pad - RightWidth;
        CardBackdrop.Place(askedAt, left, 3f, RightWidth - width, 16f);
        for (var i = 0; i < asked.Length; i++)
        {
            CardBackdrop.Place(asked[i].Kind, left, AskedTop(i) + 7f, KindWidth - 4f, 18f);
            CardBackdrop.Place(asked[i].More, left + KindWidth + (MostAsked * ItemSlot.Pitch), AskedTop(i) + 7f, 30f, 18f);
        }

        var count = Math.Min(MostSteps, shown?.Steps.Count ?? 0);
        var rows = (count + Columns - 1) / Columns;
        var (tileWidth, tileHeight) = RaidCards.Tile(rows, Columns, RightWidth, Height - (2f * Inset), TileGap, 0f);
        var over = MathF.Floor((Height - (rows * tileHeight) - (Math.Max(0, rows - 1) * TileGap)) / 2f);
        for (var i = 0; i < count; i++)
        {
            var inRow = Math.Min(Columns, count - (i / Columns * Columns));
            CardBackdrop.Place(
                tiles[i],
                Width - Pad - (inRow * tileWidth) - ((inRow - 1) * TileGap) + (i % Columns * (tileWidth + TileGap)),
                over + (i / Columns * (tileHeight + TileGap)),
                tileWidth,
                tileHeight);
        }

        Move();
    }

    /// <summary>The places and the colours of what moves.</summary>
    private void Move()
    {
        const float Emblem = CardSizes.Emblem;
        back.Paint(shown?.Done == true ? Labels.Green : Accent(shown?.Row), entered, lit);
        var x = Pad - ((1f - entered) * Slide);
        var beside = emblem.IsVisible ? Emblem + 10f : 0f;
        CardBackdrop.Place(emblem, x, CardSizes.EmblemTop, Emblem, Emblem);
        CardBackdrop.Place(title, x + beside, CardSizes.TitleTop, TextWidth - beside - RankWidth, CardSizes.TitleHeight);
        CardBackdrop.Place(subtitle, x + beside + 1f, CardSizes.SubtitleTop, TextWidth - beside, CardSizes.SubtitleHeight);
        CardBackdrop.Place(rank, x + TextWidth - RankWidth, CardSizes.TitleTop, RankWidth, CardSizes.TitleHeight);
        for (var i = 0; i < bars.Count; i++)
        {
            bars[i].Place(x, CardSizes.BarsTop + (i * CardSizes.BarStep), TextWidth);
            bars[i].Alpha = entered;
        }

        var foot = Height - CardSizes.Foot;
        CardBackdrop.Place(coin, x, foot, Coin, Coin);
        CardBackdrop.Place(held, x + Coin + 6f, foot, TextWidth - Coin - 136f, Coin);
        purse.Position = coin.IsVisible ? new Vector2(Pad, foot) : QuestInfoRowNode.Away;
        purse.Size = new Vector2(TextWidth - 136f, Coin);
        portrait.Alpha = entered;
        foreach (var part in (NodeBase[])[emblem, title, subtitle, rank, coin, held, .. tiles])
        {
            part.Alpha = entered;
        }
    }
}

/// <summary>Spec R-1732: a rank and what it gives.</summary>
internal sealed class StandingRankNode : ListItemNode<StandingLine>, IListItemNode
{
    private const int Lines = 2;
    private const int MostIcons = 17; // on a line
    private const float LabelWidth = 160f;
    private const float Before = 14f;
    private const float MoreWidth = 40f;

    private readonly ColorImageNode panel = new() { DisplayedColor = new Vector4(0.055f, 0.060f, 0.085f, 0.85f) };
    private readonly ColorImageNode band = new();
    private readonly TextNode name;
    private readonly TextNode needs;
    private readonly TextNode more;
    private readonly List<ItemSlot> slots = [];

    public StandingRankNode()
    {
        panel.AttachNode(this);
        band.AttachNode(this);
        name = Write(14, AlignmentType.Left);
        needs = Write(12, AlignmentType.Left);
        more = Write(14, AlignmentType.Center);
        more.TextColor = Labels.Grey;
        more.ShowClickableCursor = true;
        more.AddEvent(AtkEventType.MouseClick, () => (ReferenceData as StandingRankLinks)?.Goods());
        for (var i = 0; i < Lines * MostIcons; i++) // all from the start (R-594)
        {
            slots.Add(new ItemSlot(this));
        }
    }

    public const float Least = 82f;

    /// <summary>R-1944: chosen by the page, so that whole lines fill it.</summary>
    public static float Room { get; set; } = Least;

    public static float ItemHeight => Room;

    protected override void SetNodeData(StandingLine itemData)
    {
        EnableSelection = false;
        EnableHighlight = false;
        var colour = itemData.Current ? Labels.Yellow : itemData.Reached == true ? Labels.Green : Labels.Grey;
        band.DisplayedColor = colour;
        name.String = itemData.Name;
        name.TextColor = itemData.Rank == 0 || itemData.Reached is null ? Labels.White : colour;
        needs.String = itemData.Needs;
        needs.TextColor = Labels.White;
        var links = ReferenceData as StandingRankLinks;
        var beyond = itemData.Items.Count - slots.Count;
        more.String = beyond > 0 ? $"+{beyond}" : string.Empty;
        more.TextTooltip = beyond > 0 ? L.F(Text.RaidMore, beyond) : string.Empty;
        more.IsVisible = beyond > 0;
        var lone = itemData.Items.Count <= MostIcons; // in the middle
        for (var i = 0; i < slots.Count; i++)
        {
            slots[i].Show(itemData.Items.ElementAtOrDefault(i), new Vector2(Before + LabelWidth + (i % MostIcons * ItemSlot.Pitch), lone ? (Height - ItemSlot.Side) / 2f : 5f + (i / MostIcons * 39f)), links?.Details);
        }

        Arrange();
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Arrange();
    }

    private void Arrange()
    {
        CardBackdrop.Place(panel, 0f, 0f, Width, Height);
        CardBackdrop.Place(band, 0f, 0f, 3f, Height);
        CardBackdrop.Place(name, Before, (Height / 2f) - 18f, LabelWidth - 6f, 18f);
        CardBackdrop.Place(needs, Before, (Height / 2f) + 2f, LabelWidth - 6f, 16f);
        CardBackdrop.Place(more, Before + LabelWidth + (MostIcons * ItemSlot.Pitch), Height - 34f, MoreWidth, 22f);
    }

    private TextNode Write(uint size, AlignmentType side)
    {
        var node = new TextNode { FontSize = size, TextColor = Labels.White, TextOutlineColor = new Vector4(0f, 0f, 0f, 1f), TextFlags = TextFlags.Ellipsis | TextFlags.Edge, AlignmentType = side };
        node.AttachNode(this);
        return node;
    }
}

/// <summary>Where a rank leads: the page of an item, the goods in the sheet.</summary>
internal sealed record StandingRankLinks(Action<InfoTarget> Details, Action Goods);

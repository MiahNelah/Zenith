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

/// <summary>Where the parts of a card lead: a series and one of its tiers.</summary>
internal sealed record RaidLinks(Action<RaidSeries, int> Open, Func<int?, string> Expansion);

/// <summary>The colours of the raids.</summary>
internal static class RaidColours
{
    public static readonly Vector4 Gold = new(1f, 0.82f, 0.38f, 1f);
    public static readonly Vector4 Soft = new(0.78f, 0.80f, 0.86f, 1f);

    public static Vector4 Accent(RaidSeries? series) => (series?.Expansion ?? 0, series?.Alliance ?? false) switch
    {
        (0, false) => new Vector4(0.95f, 0.36f, 0.22f, 1f),
        (0, true) => new Vector4(0.40f, 0.80f, 0.98f, 1f),
        (1, false) => new Vector4(0.86f, 0.64f, 0.34f, 1f),
        (1, true) => new Vector4(0.62f, 0.42f, 0.92f, 1f),
        (2, false) => new Vector4(0.42f, 0.58f, 0.98f, 1f),
        (2, true) => new Vector4(0.92f, 0.72f, 0.42f, 1f),
        (3, false) => new Vector4(0.56f, 0.92f, 0.96f, 1f),
        (3, true) => new Vector4(0.80f, 0.78f, 0.70f, 1f),
        (4, false) => new Vector4(0.90f, 0.40f, 0.52f, 1f),
        (4, true) => new Vector4(0.98f, 0.70f, 0.86f, 1f),
        (_, false) => new Vector4(0.98f, 0.48f, 0.86f, 1f),
        _ => new Vector4(0.44f, 0.86f, 0.72f, 1f),
    };

    public static Vector4 Of(RowStatus? status) => status switch
    {
        RowStatus.Owned => Labels.Green,
        RowStatus.Available => Labels.Yellow,
        RowStatus.Missing => Labels.Red,
        _ => Labels.Grey,
    };

    /// <summary>What a version says of its state, null for nothing.</summary>
    public static string? State(RaidVersion version) => version.State is { Status: not RowStatus.Unknown, Text: { Length: > 0 } text } ? text : null;

    public static string Mode(RaidSeries series, DutyRow duty) => L.T(series.Floors.Any(f => f.Savage?.Id == duty.Id) ? Text.RaidModeSavage : Text.RaidModeNormal);
}

/// <summary>Spec R-1720: the card of a series: the picture of its most advanced floor, its progress, and a picture for each floor.</summary>
internal sealed class RaidCardNode : ListItemNode<RaidCard>, IListItemNode
{
    private const float Pad = 14f;
    private const float TextWidth = 390f;
    private const float PercentWidth = 110f;
    private const float FadeWidth = 455f;
    private const float GridWidth = 452f;
    private const float TileGap = 4f;
    private const float RowGap = 7f;
    private const float TierLine = 17f;
    private const float Top = 72f; // of the bars
    private const float Bottom = 30f;
    private const float Slide = 9f;
    private const float Speed = 5f;

    private readonly CardBackdrop back;
    private readonly IconImageNode emblem = new() { FitTexture = true };
    private readonly TextNode title;
    private readonly TextNode subtitle;
    private readonly TextNode percent;
    private readonly TextNode finished;
    private readonly List<SideBar> bars = [];
    private readonly List<TextNode> tiers = [];
    private readonly List<RaidTileNode> tiles = [];
    private RaidCard? shown; // ItemData still holds the former card while the new one is set
    private float entered;
    private float lit;
    private bool overCard;

    public RaidCardNode()
    {
        back = new CardBackdrop(this, FadeWidth);
        emblem.AttachNode(this);
        title = Write(34, Labels.White);
        subtitle = Write(12, RaidColours.Soft);
        percent = Write(34, Labels.White);
        percent.AlignmentType = AlignmentType.Right;
        percent.FontType = FontType.TrumpGothic;
        finished = Write(13, RaidColours.Gold);
        for (var i = 0; i < RaidCards.MostCounts; i++)
        {
            bars.Add(new SideBar(this));
        }

        for (var i = 0; i < RaidCards.MostTiers; i++)
        {
            tiers.Add(Write(12, RaidColours.Soft));
        }

        for (var i = 0; i < RaidCards.MostTiers * RaidCards.MostFloors; i++) // all from the start (R-594)
        {
            var tile = new RaidTileNode { Open = floor => Open(floor.Tier), IsVisible = false };
            tile.AttachNode(this);
            tiles.Add(tile);
        }

        AddEvent(AtkEventType.MouseClick, () =>
        {
            if (shown is { } card)
            {
                Open(RaidCards.TierToShow(card));
            }
        });
        AddEvent(AtkEventType.MouseOver, () => overCard = true);
        AddEvent(AtkEventType.MouseOut, () => overCard = false);
    }

    /// <summary>The height of a card, chosen by the page.</summary>
    public static float Room { get; set; } = 270f;

    public static float ItemHeight => Room;

    private void Open(int tier)
    {
        if (shown is { } card && !card.Tiles.All(t => t.Masked))
        {
            (ReferenceData as RaidLinks)?.Open(card.Series, tier);
        }
    }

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

        var turned = back.Step(under is { Image: not 0 } ? under.Image : shown?.Shown.Image ?? 0, seconds);
        if (turned || entered != in0 || lit != lit0)
        {
            Move();
        }
    }

    protected override void SetNodeData(RaidCard itemData)
    {
        EnableSelection = false; // the list gives its lines another value
        EnableHighlight = false;
        ShowClickableCursor = !itemData.Tiles.All(t => t.Masked);
        var another = shown is not { } former || (former.Series.Expansion, former.Series.Alliance) != (itemData.Series.Expansion, itemData.Series.Alliance);
        shown = itemData;
        if (another)
        {
            back.Reset(itemData.Shown.Image);
        }

        var icon = itemData.Shown.Versions[0].Duty.Icon;
        emblem.IsVisible = icon != 0;
        if (icon != 0)
        {
            emblem.IconId = icon;
        }

        var latin = L.Language != Language.Japanese; // the narrow font has no Japanese
        title.FontType = latin ? FontType.TrumpGothic : FontType.Axis;
        title.FontSize = latin ? 34u : 20u;
        title.String = itemData.Title;
        title.TextColor = itemData.Done ? RaidColours.Gold : Labels.White;
        var culture = CultureInfo.CurrentCulture;
        subtitle.String = string.Join("  ·  ", new[]
        {
            (ReferenceData as RaidLinks)?.Expansion(itemData.Series.Expansion),
            itemData.Level > 0 ? $"{L.T(Text.InfoLevel)} {itemData.Level.ToString(culture)}" : null,
            itemData.Series.Alliance ? L.T(Text.RaidAlliance) : null,
        }.Where(t => !string.IsNullOrEmpty(t)));
        var versions = itemData.Tiles.SelectMany(t => t.Versions).ToList();
        percent.String = itemData.Known ? $"{(versions.Count(v => v.Done) * 100 / versions.Count).ToString(culture)} %" : string.Empty;
        percent.TextColor = versions.TrueForAll(v => v.Done) ? RaidColours.Gold : RaidColours.Accent(itemData.Series);
        finished.String = itemData.Done ? L.T(Text.SideDone) : string.Empty;
        for (var i = 0; i < bars.Count; i++)
        {
            bars[i].Show(itemData.Counts.ElementAtOrDefault(i), itemData.Known || (i == itemData.Counts.Count - 1 && itemData.Counts.Count > 1)); // the loot has states of its own
        }

        for (var i = 0; i < tiles.Count; i++)
        {
            tiles[i].IsVisible = i < itemData.Tiles.Count;
            if (i < itemData.Tiles.Count)
            {
                tiles[i].Show(itemData.Series, itemData.Tiles[i]);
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

    /// <summary>The pictures at the bottom right, a row for each tier under its name.</summary>
    private void Arrange()
    {
        back.Arrange();
        var rows = shown?.Tiles.Select((t, i) => (t.Tier, Index: i)).Where(t => t.Index < tiles.Count).GroupBy(t => t.Tier, t => t.Index).Select(g => (Tier: g.Key, Tiles: g.ToList())).ToList() ?? [];
        var above = shown?.Series.Alliance == true ? 0f : TierLine;
        var (width, height) = RaidCards.Tile(rows.Count, rows.Select(r => r.Tiles.Count).DefaultIfEmpty(1).Max(), GridWidth, Height - (2f * Pad), RowGap, above);
        var top = Height - Pad - (rows.Count * (above + height)) - (Math.Max(0, rows.Count - 1) * RowGap);
        for (var r = 0; r < rows.Count; r++)
        {
            var left = Width - Pad - (rows[r].Tiles.Count * width) - ((rows[r].Tiles.Count - 1) * TileGap);
            if (r < tiers.Count)
            {
                CardBackdrop.Place(tiers[r], left, top, Width - Pad - left, TierLine);
            }

            top += above;
            for (var i = 0; i < rows[r].Tiles.Count; i++)
            {
                CardBackdrop.Place(tiles[rows[r].Tiles[i]], left + (i * (width + TileGap)), top, width, height);
            }

            top += height + RowGap;
        }

        for (var i = 0; i < tiers.Count; i++)
        {
            tiers[i].String = i < rows.Count && above > 0f ? shown!.Tiers[rows[i].Tier] : string.Empty;
        }

        Move();
    }

    /// <summary>The places and the colours of what moves.</summary>
    private void Move()
    {
        const float Emblem = 40f;
        back.Paint(shown?.Done == true ? RaidColours.Gold : RaidColours.Accent(shown?.Series), entered, lit);
        var x = Pad - ((1f - entered) * Slide);
        CardBackdrop.Place(emblem, x, 10f, Emblem, Emblem);
        CardBackdrop.Place(title, x + Emblem + 10f, 6f, TextWidth - Emblem - 10f - PercentWidth, 34f);
        CardBackdrop.Place(subtitle, x + Emblem + 11f, 40f, TextWidth - Emblem - 11f, 16f);
        CardBackdrop.Place(percent, x + TextWidth - PercentWidth, 8f, PercentWidth, 34f);
        CardBackdrop.Place(finished, x, Height - 27f, TextWidth, 20f);
        var step = Math.Max(32f, (Height - Top - Bottom) / bars.Count);
        for (var i = 0; i < bars.Count; i++)
        {
            bars[i].Place(x, Top + (i * step), TextWidth);
            bars[i].Alpha = entered;
        }

        foreach (var part in (NodeBase[])[emblem, title, subtitle, percent, finished, .. tiers, .. tiles])
        {
            part.Alpha = entered;
        }
    }
}

/// <summary>The picture of a floor, dark while it is locked, with a mark for each of its versions.</summary>
internal sealed class RaidTileNode : ResNode
{
    private const float Edge = 1f;
    private const float NameHeight = 16f;
    private const float Named = 44f; // from this height the name is written on it
    private const float Mark = 8f;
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

    private readonly (ColorImageNode Around, ColorImageNode Inside)[] marks = [(new(), new()), (new(), new())];
    private RaidTile? floor;
    private float lit;

    public RaidTileNode()
    {
        foreach (var node in (NodeBase[])[border, back, image, shade, name, .. marks.SelectMany(m => (NodeBase[])[m.Around, m.Inside])])
        {
            node.AttachNode(this);
        }

        image.AddEvent(AtkEventType.MouseClick, () =>
        {
            if (floor is { Masked: false } known)
            {
                Open?.Invoke(known);
            }
        });
        image.AddEvent(AtkEventType.MouseOver, () => Under = true);
        image.AddEvent(AtkEventType.MouseOut, () => Under = false);
    }

    public Action<RaidTile>? Open { get; init; }

    public uint Image => floor?.Image ?? 0;

    /// <summary>The mouse is on it.</summary>
    public bool Under { get; private set; }

    public void Leave() => Under = false;

    public void Show(RaidSeries series, RaidTile tile)
    {
        floor = tile;
        image.IsVisible = tile.Image != 0;
        if (tile.Image != 0)
        {
            image.IconId = tile.Image;
        }

        name.String = tile.Name;
        name.TextColor = tile.Locked ? Labels.Grey : Labels.White;
        image.TextTooltip = tile.Masked ? string.Empty : string.Join("\n",
        [
            Names.Capitalize(tile.Versions[0].Duty.Name) ?? tile.Name,
            .. tile.Versions.Where(v => !v.Masked && RaidColours.State(v) is not null).Select(v => series.Alliance ? RaidColours.State(v)! : $"{RaidColours.Mode(series, v.Duty)} : {RaidColours.State(v)}"),
        ]);
        for (var i = 0; i < marks.Length; i++)
        {
            var version = i < tile.Versions.Count && tile.Versions.Count > 1 ? tile.Versions[i] : null; // the border is enough for one
            marks[i].Around.IsVisible = marks[i].Inside.IsVisible = version is not null;
            marks[i].Around.DisplayedColor = new Vector4(0f, 0f, 0f, 0.9f);
            marks[i].Inside.DisplayedColor = RaidColours.Of(version?.State?.Status);
        }

        Arrange();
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
        Arrange();
    }

    private void Arrange()
    {
        border.Size = Size;
        var (width, height) = (Width - (2f * Edge), Height - (2f * Edge));
        CardBackdrop.Place(back, Edge, Edge, width, height);
        CardBackdrop.Place(image, Edge, Edge, width, height);
        var named = Height >= Named || floor?.Masked == true;
        shade.IsVisible = name.IsVisible = named;
        CardBackdrop.Place(shade, Edge, Height - Edge - NameHeight, width, NameHeight);
        CardBackdrop.Place(name, Edge + 3f, Height - Edge - NameHeight, width - 6f, NameHeight);
        for (var i = 0; i < marks.Length; i++)
        {
            var x = Width - 4f - ((marks.Length - i) * (Mark + 2f));
            CardBackdrop.Place(marks[i].Around, x - 1f, 3f, Mark + 2f, Mark + 2f);
            CardBackdrop.Place(marks[i].Inside, x, 4f, Mark, Mark);
        }
    }

    private void Colour()
    {
        var locked = floor?.Locked == true;
        var usual = locked ? Locked : Open0;
        image.Alpha = usual + ((1f - usual) * lit * (locked ? 0.5f : 1f));
        border.DisplayedColor = Vector4.Lerp(floor?.Done == true ? Labels.Green with { W = 0.75f } : new Vector4(0.45f, 0.45f, 0.50f, 0.8f), Labels.White, lit);
    }
}

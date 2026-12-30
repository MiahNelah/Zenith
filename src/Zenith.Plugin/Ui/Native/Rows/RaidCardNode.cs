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

/// <summary>Where the parts of a card lead: a series and one of its tiers.</summary>
internal sealed record RaidLinks(Action<RaidSeries, int> Open, Func<int?, string> Expansion);

/// <summary>The colours of the cards.</summary>
internal static class CardColours
{
    /// <summary>R-2242: on a picture or a dark part, in every theme.</summary>
    public static readonly Vector4 Bright = new(0.78f, 0.80f, 0.86f, 1f);

    private static readonly Vector4 Night = new(0.055f, 0.060f, 0.085f, 1f);
    private static readonly Vector4 Black = new(0f, 0f, 0f, 1f);

    /// <summary>R-2240: the ground of a card, and what veils its picture.</summary>
    public static Vector4 Panel => Inks.Light ? Inks.Paper : Night;

    /// <summary>R-2240: around the texts written on it.</summary>
    public static Vector4 Outline => Inks.Light ? Inks.Paper : Black;

    /// <summary>R-2241: a dark picture still shows through a light veil.</summary>
    public static float Veil => Inks.Light ? 0.84f : 0.62f;

    public static Vector4 Gold => Inks.Light ? Inks.Yellow : new(1f, 0.82f, 0.38f, 1f);

    public static Vector4 Soft => Inks.Light ? Inks.Grey : Bright;

    /// <summary>The colour of a card, as a frame and as a large text.</summary>
    public static Vector4 Accent(Vector4 color) => Inks.Vivid(color);

    public static TextNode Write(uint size, Vector4 color, bool onPicture = false) => new()
    {
        FontSize = size,
        TextColor = color,
        TextOutlineColor = onPicture ? Black : Outline,
        TextFlags = TextFlags.Ellipsis | TextFlags.Edge,
        AlignmentType = AlignmentType.Left,
    };

    public static Vector4 Of(RowStatus? status) => status switch
    {
        RowStatus.Owned => Labels.Green,
        RowStatus.Available => Labels.Yellow,
        RowStatus.Missing => Labels.Red,
        _ => Labels.Grey,
    };

}

/// <summary>What the cards and the pages of the raids have in common.</summary>
internal static class RaidLooks
{
    public static Vector4 Accent(RaidSeries? series) => Accent(series?.Expansion ?? 0, series is { Kind: CollectibleKind.AllianceRaid or CollectibleKind.Trial });

    public static Vector4 Accent(int expansion, bool other) => (expansion, other) switch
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

    /// <summary>What a version says of its state, null for nothing.</summary>
    public static string? State(RaidVersion version) => version.State is { Status: not RowStatus.Unknown, Text: { Length: > 0 } text } ? text : null;

    public static string Mode(RaidSeries series, DutyRow duty) => L.T(series.Floors.Any(f => f.Savage?.Id == duty.Id) ? Text.RaidModeSavage : Text.RaidModeNormal);

    public static PictureTile Tile(RaidSeries series, RaidTile tile) => new(
        tile.Image,
        tile.Name,
        string.Join("\n",
        [
            Names.Capitalize(tile.Versions[0].Duty.Name) ?? tile.Name,
            .. tile.Versions.Where(v => !v.Masked && State(v) is not null).Select(v => !series.Versioned ? State(v)! : $"{Mode(series, v.Duty)} : {State(v)}"),
        ]),
        tile.Locked,
        tile.Done,
        tile.Masked,
        tile.Versions.Count > 1 ? [.. tile.Versions.Select(v => v.State?.Status)] : []);
}

/// <summary>Spec R-1720: the card of a series: the picture of its most advanced floor, its progress, and a picture for each floor.</summary>
internal sealed class RaidCardNode : ListItemNode<RaidCard>, IListItemNode
{
    private const float Pad = 14f;
    private const float TextWidth = 390f;
    private const float PercentWidth = 110f;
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
    private readonly List<SideBar> bars = [];
    private readonly List<TextNode> tiers = [];
    private readonly List<PictureTileNode> tiles = [];
    private RaidCard? shown; // ItemData still holds the former card while the new one is set
    private float entered;
    private float lit;
    private bool overCard;

    public RaidCardNode()
    {
        back = new CardBackdrop(this);
        emblem.AttachNode(this);
        title = Write(34, Inks.White);
        subtitle = Write(12, CardColours.Soft);
        percent = Write(34, Inks.White);
        percent.AlignmentType = AlignmentType.Right;
        percent.FontType = FontType.TrumpGothic;
        for (var i = 0; i < RaidCards.MostCounts; i++)
        {
            bars.Add(new SideBar(this));
        }

        for (var i = 0; i < RaidCards.MostTiers; i++)
        {
            tiers.Add(Write(12, CardColours.Bright, true));
        }

        for (var i = 0; i < RaidCards.MostTiles; i++) // all from the start (R-594)
        {
            var index = i;
            var tile = new PictureTileNode { Open = () => Open(shown?.Pictures[index].Tier ?? 0), IsVisible = false };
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
        SheetHover.Watch(this, () => shown is { } card && !card.Tiles.All(t => t.Masked) ? () => Open(RaidCards.TierToShow(card)) : null);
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
        var another = shown is not { } former || former.Series.Key != itemData.Series.Key;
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
        title.TextColor = itemData.Done ? Inks.Green : Inks.White;
        var culture = CultureInfo.CurrentCulture;
        subtitle.String = string.Join("  ·  ", new[]
        {
            itemData.Series.ByType ? null : (ReferenceData as RaidLinks)?.Expansion(itemData.Series.Expansion), // its title
            itemData.Level > 0 ? $"{L.T(Text.InfoLevel)} {itemData.Level.ToString(culture)}" : null,
        }.Where(t => !string.IsNullOrEmpty(t)));
        var (done, total) = itemData.Progress;
        percent.String = itemData.Known && total > 0 ? $"{(done * 100 / total).ToString(culture)} %" : string.Empty;
        percent.TextColor = done == total ? Inks.Green : CardColours.Accent(RaidLooks.Accent(itemData.Series));
        for (var i = 0; i < bars.Count; i++)
        {
            bars[i].Show(itemData.Counts.ElementAtOrDefault(i), itemData.Known || (i == itemData.Counts.Count - 1 && itemData.Counts.Count > 1)); // the loot has states of its own
        }

        var pictures = itemData.Pictures; // R-1751
        for (var i = 0; i < tiles.Count; i++)
        {
            tiles[i].IsVisible = i < pictures.Count;
            if (i < pictures.Count)
            {
                tiles[i].Show(RaidLooks.Tile(itemData.Series, pictures[i]));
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

    private TextNode Write(uint size, Vector4 color, bool onPicture = false)
    {
        var node = CardColours.Write(size, color, onPicture);
        node.AttachNode(this);
        return node;
    }

    /// <summary>The pictures at the bottom right, a row for each tier under its name.</summary>
    private void Arrange()
    {
        back.Arrange();
        if (shown?.Series.ByType == true)
        {
            ArrangeGrid(Math.Min(shown.Pictures.Count, tiles.Count));
            return;
        }

        var rows = shown?.Pictures.Select((t, i) => (t.Tier, Index: i)).Where(t => t.Index < tiles.Count).GroupBy(t => t.Tier, t => t.Index).Select(g => (Tier: g.Key, Tiles: g.ToList())).ToList() ?? [];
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

    /// <summary>R-1751: the pictures at the bottom right, without the types.</summary>
    private void ArrangeGrid(int count)
    {
        var (columns, width, height) = RaidCards.Grid(count, GridWidth, Height - (2f * Pad), TileGap);
        var lines = (count + columns - 1) / columns;
        var left = Width - Pad - (columns * width) - ((columns - 1) * TileGap);
        var top = Height - Pad - (lines * height) - ((lines - 1) * TileGap);
        for (var i = 0; i < count; i++)
        {
            CardBackdrop.Place(tiles[i], left + (i % columns * (width + TileGap)), top + (i / columns * (height + TileGap)), width, height);
        }

        foreach (var tier in tiers)
        {
            tier.String = string.Empty;
        }

        Move();
    }

    /// <summary>The places and the colours of what moves.</summary>
    private void Move()
    {
        const float Emblem = 40f;
        back.Paint(shown?.Done == true ? Inks.Green : RaidLooks.Accent(shown?.Series), entered, lit);
        var x = Pad - ((1f - entered) * Slide);
        CardBackdrop.Place(emblem, x, 10f, Emblem, Emblem);
        CardBackdrop.Place(title, x + Emblem + 10f, 6f, TextWidth - Emblem - 10f - PercentWidth, 34f);
        CardBackdrop.Place(subtitle, x + Emblem + 11f, 40f, TextWidth - Emblem - 11f, 16f);
        CardBackdrop.Place(percent, x + TextWidth - PercentWidth, 8f, PercentWidth, 34f);
        var step = Math.Max(32f, (Height - Top - Bottom) / Math.Max(RaidCards.UsualCounts, shown?.Counts.Count ?? 0));
        for (var i = 0; i < bars.Count; i++)
        {
            bars[i].Place(x, Top + (i * step), TextWidth);
            bars[i].Alpha = entered;
        }

        foreach (var part in (NodeBase[])[emblem, title, subtitle, percent, .. tiers, .. tiles])
        {
            part.Alpha = entered;
        }
    }
}

using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>R-2300: the settings that have an example.</summary>
internal enum MarkerSample
{
    Wished,
    Obtained,
    Missing,
    Container,
}

/// <summary>Spec F240: next to each setting, what it does to a real item, as a line of a shop, with the tooltip of the game. Framework thread only.</summary>
internal sealed class MarkerExamples(NativeSources sources)
{
    public const float Height = 28f;

    private const float Pad = 8f;
    private const float Icon = 22f;
    private const float Star = 18f;
    private const float Bar = 130f;
    private const float Count = 80f;
    private const float Coin = 20f;
    private const int Enough = 60; // lines looked at in a tab
    private const float Dim = 0.45f;

    private readonly List<Line> lines = [];
    private int? shown;

    /// <summary>At every update while they are in sight.</summary>
    public void Sync()
    {
        var ui = sources.Ui;
        var now = HashCode.Combine(HashCode.Combine(sources.UnlockVersion(), sources.Offers(0) is null), ui.WishlistVersion, ui.StarVersion, ui.TrackingVersion, ui.SpoilerVersion, lines.Aggregate(0, (all, line) => (all * 2) + (line.On() ? 1 : 0)));
        if (shown != now)
        {
            shown = now;
            var items = Pick();
            foreach (var line in lines)
            {
                Show(line, items[(int)line.Sample]);
            }
        }

        foreach (var line in lines)
        {
            line.Bar?.Sync(); // its look may be chosen on the same page
        }
    }

    private void Show(Line line, uint item)
    {
        var on = line.On();
        line.Holder.IsVisible = item != 0;
        line.Holder.Alpha = on ? 1f : Dim;
        line.Star.IsVisible = on && line.Bar is null;
        line.Name.X = Pad + Icon + Pad + (line.Star.IsVisible ? Star : 0f);
        line.Name.String = item == 0 ? string.Empty : sources.ItemName(item);
        line.Icon.IconId = item == 0 ? 0 : sources.ItemIcon(item);
        line.Zone.SetTooltip(item, string.Empty);
        if (line.Bar is { } bar)
        {
            var count = item == 0 ? null : sources.Loots.Contents(item);
            bar.IsVisible = line.Count.IsVisible = on && count is not null;
            bar.Progress = count?.Ratio ?? 0f;
            line.Count.String = count is null ? string.Empty : $"{count.Owned} / {count.Total}";
        }
        else
        {
            var price = PriceOf(item);
            line.Coin.IsVisible = line.Count.IsVisible = price is not null;
            line.Coin.IconId = price is { } asked ? sources.ItemIcon(asked.Currency) : 0;
            line.Count.String = price is { } paid ? QuestInfo.Number(paid.Count, L.Language) : string.Empty;
        }
    }

    /// <summary>R-2301: an item for each line, one that has this marker for the character when there is one; 0 for none.</summary>
    private uint[] Pick()
    {
        var chosen = sources.Ui.Config.StarTypes;
        var all = sources.Tabs.Where(t => t.Section != Sections.Outfit && StarTypes.All.Contains(t.Section)).ToList();
        IEnumerable<(uint Item, bool Owned)> Of(CollectibleTab tab)
            => tab.View.Entries.Select(e => (Item: tab.ItemOf(e.Item.Id), e.Owned)).Where(e => Showable(e.Item));
        IEnumerable<uint> Lines(bool owned, bool ofChosen = false) => all.Where(t => !ofChosen || chosen.Contains(t.Section)).SelectMany(t => Of(t).Where(e => e.Owned == owned).Take(Enough)).Select(e => e.Item);

        uint First(IEnumerable<uint> items, Func<uint, bool> fits) // sold somewhere if possible: the price comes with it
            => items.Where(i => PriceOf(i) is not null).FirstOrDefault(fits) is var sold and not 0 ? sold : items.FirstOrDefault(fits);

        var obtained = First(Lines(true), i => sources.Loots.Has(i) == true);
        var wished = First(sources.Logbook.Wishes().Where(Showable), i => sources.Loots.Has(i) != true);
        var wishes = sources.Logbook.Wishes().ToHashSet();
        var missing = chosen.Count == 0 ? 0 : First(Lines(false, true), i => !wishes.Contains(i) && sources.Loots.Has(i) == false);
        if (missing == 0 && chosen.Contains(Sections.Outfit))
        {
            missing = sources.Outfits.View.Entries.SelectMany(e => e.Set.Pieces).Select(p => p.ItemId).Where(i => Showable(i) && !wishes.Contains(i)).Take(5 * Enough).FirstOrDefault(i => sources.Loots.Has(i) == false);
        }

        // Without a character, or with nothing of the kind: any other one, only to show the marker.
        var used = new HashSet<uint> { obtained, wished };
        uint Any(bool owned)
        {
            var any = First(Lines(owned).Concat(Lines(!owned)), i => !used.Contains(i));
            used.Add(any);
            return any;
        }

        obtained = obtained != 0 ? obtained : Any(true); // the types chosen only change the last one
        wished = wished != 0 ? wished : Any(false);
        missing = missing != 0 ? missing : Any(false);
        return [wished, obtained, missing, Container()]; // as MarkerSample
    }

    /// <summary>R-2302: one that is begun, else any whose content is counted.</summary>
    private uint Container()
    {
        if (sources.Tabs.FirstOrDefault(t => t.Kind == CollectibleKind.Coffer) is not { } tab)
        {
            return 0;
        }

        var counted = tab.View.Entries.Select(e => tab.ItemOf(e.Item.Id)).Where(Showable).Take(Enough).Select(i => (Item: i, Count: sources.Loots.Contents(i))).Where(c => c.Count is not null).ToList();
        return counted.FirstOrDefault(c => c.Count is { Owned: > 0, Done: false }) is { Item: not 0 } begun ? begun.Item : counted.FirstOrDefault().Item;
    }

    /// <summary>R-2301: what a counter really asks for it; null when nobody sells it, or not for a single currency.</summary>
    private (uint Currency, uint Count)? PriceOf(uint item)
        => item != 0 && sources.Offers(item)?.FirstOrDefault(o => o.Costs is [{ Currency: not 0, Count: > 0 }]) is { } offer ? offer.Costs[0] : null;

    private bool Showable(uint item) => item != 0 && sources.ItemIcon(item) != 0 && !sources.Spoilers.HidesItem(item);

    /// <param name="on">Whether the setting does something.</param>
    public void Add(ResNode parent, Vector2 position, float width, MarkerSample sample, Func<bool> on)
    {
        // Those of NameMarks: the colours are rows of UIColor, in the theme of the game.
        var (star, colour) = sample switch { MarkerSample.Wished => ("★", 559u), MarkerSample.Obtained => ("★", 43u), MarkerSample.Missing => ("☆", 508u), _ => (string.Empty, 1u) };
        var holder = new ResNode { Position = position, Size = new Vector2(width, Height) };
        holder.AttachNode(parent);
        var back = InsetNode.Background(holder.Size);
        back.AttachNode(holder);
        var icon = new IconImageNode { FitTexture = true, Position = new Vector2(Pad, (Height - Icon) / 2f), Size = new Vector2(Icon, Icon) };
        icon.AttachNode(holder);
        var left = Pad + Icon + Pad;
        var mark = Told(holder, left, Star);
        mark.String = star;
        mark.TextColor = ColorHelper.GetColor(colour);
        var right = sample == MarkerSample.Container ? Bar + Count + (2 * Pad) : Count + Coin + Pad;
        var name = Told(holder, left, width - left - Star - right - Pad);
        name.TextColor = Inks.White;
        var count = Told(holder, width - Count - Pad - (sample == MarkerSample.Container ? 0f : Coin + 4f), Count);
        var coin = new IconImageNode { FitTexture = true, Position = new Vector2(width - Coin - Pad, (Height - Coin) / 2f), Size = new Vector2(Coin, Coin), IsVisible = false };
        coin.AttachNode(holder);
        count.TextColor = Inks.White;
        count.AlignmentType = AlignmentType.Right;
        StyledBar? bar = null;
        if (sample == MarkerSample.Container)
        {
            bar = new StyledBar { Position = new Vector2(width - Count - Bar - (2 * Pad), (Height - 12f) / 2f), Size = new Vector2(Bar, 12f), Progress = 0f };
            bar.AttachNode(holder);
        }

        var zone = new ItemZoneNode { Size = holder.Size };
        zone.AttachNode(holder);
        lines.Add(new Line(sample, holder, icon, mark, name, count, coin, bar, zone, on));
    }

    public void Release()
    {
        lines.Clear();
        shown = null;
    }

    private static TextNode Told(ResNode parent, float x, float width)
    {
        var node = new TextNode { Position = new Vector2(x, 0f), Size = new Vector2(width, Height), TextFlags = TextFlags.Ellipsis, AlignmentType = AlignmentType.Left };
        node.AttachNode(parent);
        return node;
    }

    private sealed record Line(MarkerSample Sample, ResNode Holder, IconImageNode Icon, TextNode Star, TextNode Name, TextNode Count, IconImageNode Coin, StyledBar? Bar, ItemZoneNode Zone, Func<bool> On);
}

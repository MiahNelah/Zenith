using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F182: the raids by series: a large card for each one, then its floors in the same place.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class RaidPage(NativeSources sources, PreviewLinks preview, Action toList) : NativePage
{
    private const int Shown = 2; // cards in the window
    private const float Longest = 0.1f; // s: after a pause of the game, the movement goes on from where it was
    private const float ModesWidth = 360f;

    private readonly RaidOverview raids = sources.Raids;
    private CircleButtonNode? list;
    private CircleButtonNode? back;
    private TabBarNode? modes;
    private TextNode? title;
    private ListNode<RaidCard, RaidCardNode>? cards;
    private TabBarNode? tiers;
    private ListNode<RaidFloorLine, RaidFloorNode>? floors;
    private IReadOnlyList<string> tierNames = [];
    private (RaidSeries Series, int Tier)? open; // R-1724
    private (int Version, RaidMode Mode, RaidSeries? Series, int Tier, BarLook Bars)? shown;
    private bool choosing; // the bars tell their own choices as clicks
    private long last;

    private RaidMode Mode
    {
        get => sources.Ui.Config.RaidMode;
        set
        {
            if (!choosing && sources.Ui.Config.RaidMode != value)
            {
                sources.Ui.Config.RaidMode = value;
                sources.Ui.Save();
            }
        }
    }

    protected override void Build(ResNode root, Vector2 size)
    {
        list = Button(root, CircleButtonIcon.Document, Text.ViewList, toList);
        back = Button(root, CircleButtonIcon.Undo, Text.RaidBack, Home);
        modes = new TabBarNode { Position = new Vector2(Bar + Gap, 0f), Size = new Vector2(ModesWidth, Bar) };
        modes.AttachNode(root);
        choosing = true;
        foreach (var mode in Enum.GetValues<RaidMode>())
        {
            modes.AddTab(LabelOf(mode), () => Mode = mode);
        }

        modes.SelectTab(LabelOf(Mode));
        choosing = false;
        var x = Bar + Gap + ModesWidth + (2f * Gap);
        title = AddText(root, new Vector2(x, 0f), new Vector2(size.X - x, Bar));
        title.FontSize = 16;

        var top = Bar + Gap;
        var room = size.Y - top;
        RaidCardNode.Room = MathF.Floor((room - (Shown * Gap)) / Shown) - 1f; // before the list, which asks for it
        cards = new ListNode<RaidCard, RaidCardNode>
        {
            Position = new Vector2(0f, top),
            Size = new Vector2(size.X, room),
            ItemSpacing = Gap,
            EnableSelection = false,
            AutoResetScroll = false,
            NodeReferenceData = new RaidLinks((series, tier) => open = (series, tier), sources.ExpansionName),
        };
        cards.AttachNode(root);
        tiers = new TabBarNode { Position = new Vector2(0f, top), Size = new Vector2(size.X, Bar), IsVisible = false };
        tiers.AttachNode(root);
        floors = new ListNode<RaidFloorLine, RaidFloorNode>
        {
            Position = new Vector2(0f, top + Bar + Gap),
            Size = new Vector2(size.X, room - Bar - Gap),
            ItemSpacing = Gap,
            EnableSelection = false,
            AutoResetScroll = false,
            NodeReferenceData = preview.Details,
            IsVisible = false,
        };
        floors.AttachNode(root);
    }

    protected override void ReleaseNodes()
    {
        (list, back, modes, title, cards, tiers, floors) = (null, null, null, null, null, null, null);
        tierNames = [];
        shown = null;
    }

    protected override void OnHidden()
    {
        foreach (var card in cards?.OptionNodes ?? [])
        {
            card.Restart();
        }

        foreach (var floor in floors?.OptionNodes ?? [])
        {
            floor.Leave();
        }

        last = 0;
    }

    /// <summary>R-1724: back to the series.</summary>
    public void Home() => open = null;

    /// <summary>R-1726: the tier of a raid; false when no series has it.</summary>
    public bool Reveal(uint duty)
    {
        if (RaidCards.Find(raids.Series, duty) is not { } found)
        {
            return false;
        }

        open = found;
        return true;
    }

    public override void Refresh()
    {
        if (cards is null || floors is null || tiers is null)
        {
            return;
        }

        var now = (sources.UnlockVersion(), Mode, open?.Series, open?.Tier ?? 0, NativeBars.Current);
        if (shown != now)
        {
            var before = shown;
            shown = now;
            Show(before?.Series != now.Series || before?.Tier != now.Item4 || before?.Mode != now.Mode, before?.Mode != now.Mode);
        }

        var time = Environment.TickCount64;
        var seconds = last == 0 ? 0f : Math.Min(Longest, (time - last) / 1000f);
        last = time;
        if (open is null)
        {
            foreach (var card in cards.OptionNodes.Where(c => c.IsVisible))
            {
                card.Tick(seconds);
            }
        }
        else
        {
            foreach (var floor in floors.OptionNodes.Where(f => f.IsVisible))
            {
                floor.Tick(seconds);
            }
        }
    }

    /// <param name="moved">Another series, tier or mode: the floors from the top.</param>
    private void Show(bool moved, bool filtered)
    {
        var card = open is { } at ? raids.Card(at.Series, Mode) : null;
        var inSeries = open is not null;
        list!.IsVisible = !inSeries;
        back!.IsVisible = inSeries;
        cards!.IsVisible = !inSeries;
        tiers!.IsVisible = inSeries;
        floors!.IsVisible = inSeries;
        if (open is not { } place)
        {
            title!.String = string.Empty;
            NativeLists.Show(cards, [.. raids.Cards(Mode)], filtered);
            return;
        }

        var held = card?.Tiles.Select(t => t.Tier).Distinct().ToList() ?? [];
        title!.String = card is null ? L.F(Text.RaidNoMode, LabelOf(Mode)) : card.Title;
        var tier = held.Contains(place.Tier) ? place.Tier : held.FirstOrDefault(); // the savage versions are not in every tier
        ShowTiers(card, held, tier);
        NativeLists.Show(floors, [.. (card?.Tiles ?? []).Where(t => t.Tier == tier).Select(t => new RaidFloorLine(card!.Series, t, [.. t.Versions.Select(raids.LootOf)]))], moved);
    }

    private void ShowTiers(RaidCard? card, List<int> held, int tier)
    {
        string NameOf(int one) => card!.Tiers[one] is { Length: > 0 } name ? name : card.Title;
        IReadOnlyList<string> names = [.. held.Select(NameOf)];
        choosing = true;
        if (!names.SequenceEqual(tierNames))
        {
            tiers!.Clear();
            foreach (var (one, name) in held.Zip(names).DistinctBy(n => n.Second))
            {
                tiers.AddTab(name, () => Choose(one));
            }

            tierNames = names;
        }

        if (held.Contains(tier))
        {
            tiers!.SelectTab(NameOf(tier));
        }

        choosing = false;
    }

    private void Choose(int tier)
    {
        if (!choosing && open is { } at)
        {
            open = at with { Tier = tier };
        }
    }

    private static string LabelOf(RaidMode mode) => L.T(mode switch { RaidMode.Normal => Text.RaidModeNormal, RaidMode.Savage => Text.RaidModeSavage, _ => Text.FacetAll });

    private static CircleButtonNode Button(ResNode root, CircleButtonIcon icon, Text tooltip, Action click)
    {
        var button = new CircleButtonNode { Size = new Vector2(Bar, Bar), Icon = icon, TextTooltip = L.T(tooltip), OnClick = click };
        button.AttachNode(root);
        return button;
    }
}

using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F182: the raids by series: a large card for each one, then its floors in the same place.</summary>
/// <param name="kind">R-1740, R-1750: the raids, the alliance raids, the dungeons or the trials.</param>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class RaidPage(CollectibleKind kind, NativeSources sources, PreviewLinks preview, Action toList) : CardPage
{
    private const int Shown = 2; // cards in the window
    private const int Fights = 3; // R-2252: the same, in a series
    private const float ModesWidth = 360f;

    private readonly RaidOverview raids = sources.Raids;
    private CircleButtonNode? list;
    private CircleButtonNode? back;
    private TabBarNode? modes;
    private TextNode? title;
    private ListNode<RaidCard, RaidCardNode>? cards;
    private TabBarNode? tiers;
    private ListNode<RaidFloorLine, RaidFloorNode>? floors;
    private IReadOnlyList<(int Tier, string Name)> tierTabs = [];
    private IReadOnlyList<DutyRow> onPage = []; // R-1790
    private (RaidSeries Series, int Tier)? open; // R-1724
    private (int Version, RaidMode Mode, StandingFilter Filter, RaidSeries? Series, int Tier, BarLook Bars)? shown;
    private float top; // under the bar of the page
    private float room;
    private bool choosing; // the bars tell their own choices as clicks

    private RaidMode Mode
    {
        get => kind == CollectibleKind.Raid ? sources.Ui.Config.RaidMode : RaidMode.All; // R-1742: the others have no other version
        set
        {
            if (!choosing && sources.Ui.Config.RaidMode != value)
            {
                sources.Ui.Config.RaidMode = value;
                sources.Ui.Save();
            }
        }
    }

    /// <summary>R-1752.</summary>
    private bool Filtered => kind is CollectibleKind.Dungeon or CollectibleKind.Trial;

    private StandingFilter Filter
    {
        get => Filtered ? sources.Ui.Config.StandingFilters.GetValueOrDefault(kind) : StandingFilter.All;
        set
        {
            if (!choosing && Filter != value)
            {
                sources.Ui.Config.StandingFilters[kind] = value;
                sources.Ui.Save();
            }
        }
    }

    protected override void Build(ResNode root, Vector2 size)
    {
        list = Button(root, CircleButtonIcon.Document, Text.ViewList, toList);
        back = Button(root, CircleButtonIcon.Undo, Filtered ? Text.DutyBack : Text.RaidBack, Home);
        WishMenu.Button(root, new Vector2(Bar + Gap, 0f), Bar, sources, () => sources.Missing.OfDuties(onPage)); // F189
        var x = (2f * Bar) + (3f * Gap);
        if (kind == CollectibleKind.Raid || Filtered)
        {
            modes = new TabBarNode { Position = new Vector2(2f * (Bar + Gap), 0f), Size = new Vector2(ModesWidth, Bar) };
            modes.AttachNode(root);
            choosing = true;
            if (Filtered)
            {
                foreach (var filter in Enum.GetValues<StandingFilter>())
                {
                    modes.AddTab(LabelOf(filter), () => Filter = filter);
                }

                modes.SelectTab(LabelOf(Filter));
            }
            else
            {
                foreach (var mode in Enum.GetValues<RaidMode>())
                {
                    modes.AddTab(LabelOf(mode), () => Mode = mode);
                }

                modes.SelectTab(LabelOf(Mode));
            }

            choosing = false;
            x += ModesWidth + Gap;
        }

        title = AddText(root, new Vector2(x, 0f), new Vector2(size.X - x, Bar));
        title.FontSize = 16;

        top = Bar + Gap;
        room = size.Y - top;
        RaidCardNode.Room = MathF.Floor((room - (Shown * Gap)) / Shown) - 1f; // before the list, which asks for it
        RaidFloorNode.Room = CardSizes.Share(room - Bar - Gap, Gap, Fights, RaidFloorNode.Least);
        cards = new ListNode<RaidCard, RaidCardNode>
        {
            Position = new Vector2(0f, top),
            Size = new Vector2(size.X, room),
            ItemSpacing = Gap,
            EnableSelection = false,
            AutoResetScroll = false,
            NodeReferenceData = new RaidLinks(Lead, sources.ExpansionName),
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
        tierTabs = [];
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

        base.OnHidden();
    }

    /// <summary>R-1724: the floors of a series.</summary>
    private void Lead(RaidSeries series, int tier) => open = (series, tier);

    /// <summary>R-1724: back to the series.</summary>
    public override void Home() => open = null;

    /// <summary>R-1726, R-1892: the tier of a raid; false when no series has it or when the filter leaves it out.</summary>
    public override bool Reveal(uint id)
    {
        if (RaidCards.Find(raids.Series, id) is not { } found || found.Series.Kind != kind || !RaidCards.Shows(raids.Card(found.Series, Mode, Filter), id))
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

        var now = (sources.UnlockVersion(), Mode, Filter, open?.Series, open?.Tier ?? 0, NativeBars.Current);
        if (shown != now)
        {
            var before = shown;
            shown = now;
            var filtered = before?.Mode != now.Mode || before?.Filter != now.Filter;
            Show(before?.Series != now.Series || before?.Tier != now.Item5 || filtered, filtered);
        }

        var seconds = Elapsed();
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
        var card = open is { } at ? raids.Card(at.Series, Mode, Filter) : null;
        var inSeries = open is not null;
        list!.IsVisible = !inSeries;
        back!.IsVisible = inSeries;
        cards!.IsVisible = !inSeries;
        floors!.IsVisible = inSeries;
        if (open is not { } place)
        {
            tiers!.IsVisible = false;
            var all = raids.Cards(kind, Mode, Filter);
            onPage = [.. all.SelectMany(c => c.Tiles).SelectMany(t => t.Versions).Where(v => !v.Masked).Select(v => v.Duty)];
            title!.String = all.Count == 0 ? Nothing() : string.Empty;
            NativeLists.Show(cards, [.. all], filtered);
            return;
        }

        var above = place.Series.Tiered ? Bar + Gap : 0f; // R-1742
        tiers!.IsVisible = place.Series.Tiered;
        if (floors.Y != top + above)
        {
            floors.Position = new Vector2(0f, top + above);
            floors.Size = new Vector2(floors.Width, room - above);
        }

        var held = card?.Tiles.Select(t => t.Tier).Distinct().ToList() ?? [];
        title!.String = card is null ? Nothing() : card.Title;
        var tier = held.Contains(place.Tier) ? place.Tier : held.FirstOrDefault(); // the savage versions are not in every tier
        if (place.Series.Tiered)
        {
            ShowTiers(card, held, tier);
        }

        var here = (card?.Tiles ?? []).Where(t => t.Tier == tier).ToList();
        onPage = [.. here.SelectMany(t => t.Versions).Where(v => !v.Masked).Select(v => v.Duty)];
        NativeLists.Show(floors, [.. here.Select(t => new RaidFloorLine(card!.Series, t, [.. t.Versions.Select(v => raids.LootOf(kind, v))]))], moved);
    }

    private void ShowTiers(RaidCard? card, List<int> held, int tier)
    {
        string NameOf(int one) => card!.Tiers[one] is { Length: > 0 } name ? name : card.Title;
        IReadOnlyList<(int Tier, string Name)> tabs = [.. held.Select(t => (t, NameOf(t))).DistinctBy(t => t.Item2)];
        choosing = true;
        if (!tabs.SequenceEqual(tierTabs)) // R-1890: the same names may lead to other tiers
        {
            tiers!.Clear();
            foreach (var (one, name) in tabs)
            {
                tiers.AddTab(name, () => Choose(one));
            }

            tierTabs = tabs;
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

    private string Nothing() => Filtered ? L.F(Text.StandingNone, LabelOf(Filter)) : L.F(Text.RaidNoMode, LabelOf(Mode));

    private static string LabelOf(StandingFilter filter) => L.T(filter switch { StandingFilter.Unfinished => Text.DutyLeft, StandingFilter.Finished => Text.DutyFinished, _ => Text.FacetAll });

    private static string LabelOf(RaidMode mode) => L.T(mode switch { RaidMode.Normal => Text.RaidModeNormal, RaidMode.Savage => Text.RaidModeSavage, _ => Text.FacetAll });
}

using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F183: the peoples, or the clients of the custom deliveries: a large card for each one, then their page in the same place.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class StandingPage(CollectibleKind kind, NativeSources sources, PreviewLinks preview, Action toList) : CardPage
{
    private const float FiltersWidth = 360f;

    private readonly StandingOverview people = sources.Standings;
    private CircleButtonNode? list;
    private CircleButtonNode? back;
    private TabBarNode? filters;
    private TextNode? note;
    private ListNode<StandingCard, StandingCardNode>? cards;
    private ListNode<StandingCard, StandingCardNode>? head; // a single card
    private ListNode<StandingLine, StandingRankNode>? ranks;
    private IReadOnlyList<uint> onPage = []; // R-1790
    private uint open; // 0 for all of them
    private (int Version, int Stock, uint Open, StandingFilter Filter, BarLook Bars)? shown;
    private bool choosing; // the bar tells its own choice as a click

    /// <summary>R-1743.</summary>
    private StandingFilter Filter
    {
        get => sources.Ui.Config.StandingFilters.GetValueOrDefault(kind);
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
        back = Button(root, CircleButtonIcon.Undo, Text.StandingBack, Home);
        WishMenu.Button(root, new Vector2(Bar + Gap, 0f), Bar, sources, () => sources.Missing.Of(kind, onPage)); // F189
        filters = new TabBarNode { Position = new Vector2(2f * (Bar + Gap), 0f), Size = new Vector2(FiltersWidth, Bar) };
        filters.AttachNode(root);
        choosing = true;
        foreach (var filter in Enum.GetValues<StandingFilter>())
        {
            filters.AddTab(LabelOf(filter), () => Filter = filter);
        }

        filters.SelectTab(LabelOf(Filter));
        choosing = false;
        var x = (2f * Bar) + FiltersWidth + (4f * Gap);
        note = AddText(root, new Vector2(x, 0f), new Vector2(size.X - x, Bar));
        var top = Bar + Gap;
        var room = size.Y - top;
        StandingCardNode.Room = CardSizes.Fit(room, Gap); // before the lists, which ask for it
        cards = Cards(root, new Vector2(0f, top), new Vector2(size.X, room), card => open = card.Row.Id);
        head = Cards(root, new Vector2(0f, top), new Vector2(size.X, StandingCardNode.Room + (2f * Gap)), card => preview.Details(PageOf(card.Row.Id)));
        var below = top + StandingCardNode.Room + (2f * Gap);
        StandingRankNode.Room = CardSizes.Fit(size.Y - below, Gap, StandingRankNode.Least);
        ranks = new ListNode<StandingLine, StandingRankNode>
        {
            Position = new Vector2(0f, below),
            Size = new Vector2(size.X, size.Y - below),
            ItemSpacing = Gap,
            EnableSelection = false,
            AutoResetScroll = false,
            NodeReferenceData = new StandingRankLinks(preview.Details, () => preview.Details(PageOf(open) with { Part = Standings.GoodsPage })),
        };
        ranks.AttachNode(root);
    }

    private InfoTarget PageOf(uint id) => new(InfoKind.Standing, id, kind);

    private ListNode<StandingCard, StandingCardNode> Cards(ResNode root, Vector2 at, Vector2 size, Action<StandingCard> click)
    {
        var node = new ListNode<StandingCard, StandingCardNode>
        {
            Position = at,
            Size = size,
            ItemSpacing = Gap,
            EnableSelection = false,
            AutoResetScroll = false,
            NodeReferenceData = new StandingLinks(click, quest =>
            {
                if (quest != 0)
                {
                    preview.Chain(quest);
                }
            }, preview.Details, people.Asked, sources.ExpansionName),
        };
        node.AttachNode(root);
        return node;
    }

    protected override void ReleaseNodes()
    {
        (list, back, filters, note, cards, head, ranks) = (null, null, null, null, null, null, null);
        shown = null;
    }

    protected override void OnHidden()
    {
        foreach (var card in (cards?.OptionNodes ?? []).Concat(head?.OptionNodes ?? []))
        {
            card.Restart();
        }

        base.OnHidden();
    }

    public override void Home() => open = 0;

    public override bool Reveal(uint id)
    {
        if (id == 0 || people.Card(kind, id) is not { Masked: false })
        {
            return false;
        }

        open = id;
        return true;
    }

    public override void Refresh()
    {
        if (cards is null || head is null || ranks is null)
        {
            return;
        }

        var now = (sources.UnlockVersion(), sources.StockVersion(), open, Filter, NativeBars.Current);
        if (shown != now)
        {
            var before = shown;
            shown = now;
            Show(before?.Open != open, before is { } last && last.Filter != now.Filter);
        }

        var seconds = Elapsed();
        foreach (var card in (open == 0 ? cards : head).OptionNodes.Where(c => c.IsVisible))
        {
            card.Tick(seconds);
        }
    }

    /// <param name="filtered">Another filter: the cards from the top.</param>
    private void Show(bool moved, bool filtered)
    {
        var one = open == 0 ? null : people.Card(kind, open);
        list!.IsVisible = cards!.IsVisible = one is null;
        back!.IsVisible = head!.IsVisible = ranks!.IsVisible = one is not null;
        if (one is null)
        {
            var all = people.Cards(kind);
            filters!.IsVisible = all.Any(c => c.Known);
            var some = StandingCards.Filter(all, Filter);
            onPage = [.. some.Where(c => !c.Masked).Select(c => c.Row.Id)];
            var week = kind == CollectibleKind.Delivery && StandingCards.UsedInWeek(all) is { } used ? $"{L.T(Text.StandingWeekly)} : {used} / {StandingCards.WeeklyDeliveries}" : string.Empty;
            note!.String = string.Join("  ·  ", new[] { week, some.Count == 0 && all.Count > 0 ? L.F(Text.StandingNone, LabelOf(Filter)) : string.Empty }.Where(t => t.Length > 0));
            NativeLists.Show(cards, [.. some], filtered);
            return;
        }

        onPage = one.Masked ? [] : [open];
        filters!.IsVisible = false;
        note!.String = string.Empty;
        NativeLists.Show(head, [one], false);
        NativeLists.Show(ranks, [.. people.Lines(one)], moved);
    }

    private static string LabelOf(StandingFilter filter) => L.T(filter switch { StandingFilter.Unfinished => Text.StandingUnfinished, StandingFilter.Finished => Text.StandingFinished, _ => Text.FacetAll });
}

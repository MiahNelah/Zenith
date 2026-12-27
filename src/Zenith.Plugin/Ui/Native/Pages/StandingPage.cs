using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F183: the peoples, or the clients of the custom deliveries: a large card for each one, then their page in the same place.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class StandingPage(CollectibleKind kind, NativeSources sources, PreviewLinks preview, Action toList) : CardPage
{
    private const int Shown = 3; // cards in the window

    private readonly StandingOverview people = sources.Standings;
    private CircleButtonNode? list;
    private CircleButtonNode? back;
    private TextNode? note;
    private ListNode<StandingCard, StandingCardNode>? cards;
    private ListNode<StandingCard, StandingCardNode>? head; // a single card
    private ListNode<StandingLine, StandingRankNode>? ranks;
    private uint open; // 0 for all of them
    private (int Version, int Stock, uint Open, BarLook Bars)? shown;

    protected override void Build(ResNode root, Vector2 size)
    {
        list = Button(root, CircleButtonIcon.Document, Text.ViewList, toList);
        back = Button(root, CircleButtonIcon.Undo, Text.StandingBack, Home);
        note = AddText(root, new Vector2(Bar + (2f * Gap), 0f), new Vector2(size.X - Bar - (2f * Gap), Bar));
        var top = Bar + Gap;
        var room = size.Y - top;
        StandingCardNode.Room = MathF.Floor((room - (Shown * Gap)) / Shown) - 1f; // before the lists, which ask for it
        cards = Cards(root, new Vector2(0f, top), new Vector2(size.X, room), card => open = card.Row.Id);
        head = Cards(root, new Vector2(0f, top), new Vector2(size.X, StandingCardNode.Room + (2f * Gap)), card => preview.Details(PageOf(card.Row.Id)));
        var below = top + StandingCardNode.Room + (2f * Gap);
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
        (list, back, note, cards, head, ranks) = (null, null, null, null, null, null);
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

        var now = (sources.UnlockVersion(), sources.StockVersion(), open, NativeBars.Current);
        if (shown != now)
        {
            var moved = shown?.Open != open;
            shown = now;
            Show(moved);
        }

        var seconds = Elapsed();
        foreach (var card in (open == 0 ? cards : head).OptionNodes.Where(c => c.IsVisible))
        {
            card.Tick(seconds);
        }
    }

    private void Show(bool moved)
    {
        var one = open == 0 ? null : people.Card(kind, open);
        list!.IsVisible = cards!.IsVisible = one is null;
        back!.IsVisible = head!.IsVisible = ranks!.IsVisible = one is not null;
        if (one is null)
        {
            var all = people.Cards(kind);
            note!.String = kind == CollectibleKind.Delivery && StandingCards.UsedInWeek(all) is { } used ? $"{L.T(Text.StandingWeekly)} : {used} / {StandingCards.WeeklyDeliveries}" : string.Empty;
            NativeLists.Show(cards, [.. all], false);
            return;
        }

        note!.String = string.Empty;
        NativeLists.Show(head, [one], false);
        NativeLists.Show(ranks, [.. people.Lines(one)], moved);
    }
}

using System.Globalization;
using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F197: a card for each zone and its aether currents; a click opens its sheet.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class CurrentPage(NativeSources sources, PreviewLinks preview, Action toList) : CardPage
{
    private const int Shown = 3; // of the highest cards, in the window
    private const float FiltersWidth = 360f;

    private TabBarNode? filters;
    private TextNode? note;
    private LootListNode? cards;
    private (int Version, StandingFilter Filter, BarLook Bars)? shown;
    private bool choosing; // the bar tells its own choice as a click

    private StandingFilter Filter
    {
        get => sources.Ui.Config.StandingFilters.GetValueOrDefault(CollectibleKind.AetherCurrent);
        set
        {
            if (!choosing && Filter != value)
            {
                sources.Ui.Config.StandingFilters[CollectibleKind.AetherCurrent] = value;
                sources.Ui.Save();
            }
        }
    }

    protected override void Build(ResNode root, Vector2 size)
    {
        Button(root, CircleButtonIcon.Document, Text.ViewList, toList);
        filters = new TabBarNode { Position = new Vector2(Bar + Gap, 0f), Size = new Vector2(FiltersWidth, Bar) };
        filters.AttachNode(root);
        choosing = true;
        foreach (var filter in Enum.GetValues<StandingFilter>())
        {
            filters.AddTab(LabelOf(filter), () => Filter = filter);
        }

        filters.SelectTab(LabelOf(Filter));
        choosing = false;
        var x = Bar + FiltersWidth + (3f * Gap);
        note = AddText(root, new Vector2(x, 0f), new Vector2(size.X - x, Bar));
        var top = Bar + Gap;
        var room = size.Y - top;
        cards = new LootListNode(Open, Gap)
        {
            Even = true,
            Highest = MathF.Floor((room - (Shown * Gap)) / Shown) - 1f,
            Position = new Vector2(0f, top),
            Size = new Vector2(size.X, room),
        };
        cards.AttachNode(root);
    }

    protected override void ReleaseNodes()
    {
        (filters, note, cards) = (null, null, null);
        shown = null;
    }

    protected override void OnHidden()
    {
        cards?.Restart();
        base.OnHidden();
    }

    public override void Home()
    {
    }

    /// <summary>The list shows the line.</summary>
    public override bool Reveal(uint id) => false;

    public override void Refresh()
    {
        if (cards is null)
        {
            return;
        }

        var now = (sources.UnlockVersion(), Filter, NativeBars.Current);
        if (shown != now)
        {
            var filtered = shown is { } last && last.Filter != now.Filter;
            shown = now;
            var some = CurrentCards.Filter(sources.Currents.Cards(), Filter);
            note!.String = some.Count == 0 ? L.F(Text.StandingNone, LabelOf(Filter)) : string.Empty;
            cards.Show([.. some.Select(Look)], filtered);
        }

        cards.Tick(Elapsed());
    }

    /// <summary>R-1870: the quest that gives a current, or its place on the map of the game.</summary>
    private void Open(LootItem current)
    {
        if (current.Quest != 0)
        {
            preview.Chain(current.Quest);
        }
        else if (current.Place is { } place)
        {
            sources.ShowOnMap(place);
        }
    }

    private LootCard Look(CurrentCard card)
    {
        var (done, total) = card.Progress;
        var zone = card.Zone;
        return new LootCard(zone.Id, card.Title, string.Join("  ·  ", new[] { sources.ExpansionName(zone.Expansion), card.Masked ? null : zone.Region?.Trim() }.Where(t => !string.IsNullOrEmpty(t))), card.Counts, card.Spots, RaidLooks.Accent(zone.Expansion ?? 0, false))
        {
            Corner = total > 0 ? $"{(done * 100 / total).ToString(CultureInfo.CurrentCulture)} %" : string.Empty,
            CornerDone = card.Done,
            Done = card.Done,
            Image = card.Image,
            Icon = SpotMap.Current,
            More = card.More,
            Open = card.Masked ? null : () => preview.Details(new InfoTarget(InfoKind.AetherCurrent, zone.Id, CollectibleKind.AetherCurrent)),
        };
    }

    private static string LabelOf(StandingFilter filter) => L.T(filter switch { StandingFilter.Unfinished => Text.StandingUnfinished, StandingFilter.Finished => Text.DutyFinished, _ => Text.FacetAll });
}

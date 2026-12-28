using System.Globalization;
using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F196: a card for each hunting log; a click opens the page to hunt for.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class HuntingLogPage(NativeSources sources, PreviewLinks preview, Action toList) : CardPage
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
        get => sources.Ui.Config.StandingFilters.GetValueOrDefault(CollectibleKind.HuntingLog);
        set
        {
            if (!choosing && Filter != value)
            {
                sources.Ui.Config.StandingFilters[CollectibleKind.HuntingLog] = value;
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
        cards = new LootListNode(one => preview.Details(one.Page), Gap)
        {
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
            var some = LogCards.Filter(sources.Logs.Cards(), Filter);
            note!.String = some.Count == 0 ? L.F(Text.StandingNone, LabelOf(Filter)) : string.Empty;
            cards.Show([.. some.Select(Look)], filtered);
        }

        cards.Tick(Elapsed());
    }

    private LootCard Look(LogCard card)
    {
        const uint Companies = 100; // after the classes
        var culture = CultureInfo.CurrentCulture;
        var (done, total) = card.Progress;
        return new LootCard(card.Owner + (card.Company ? Companies : 0), card.Title, $"{L.T(Text.VoyageRank)} {card.Rank.ToString(culture)} / {card.Ranks.ToString(culture)}", card.Counts, card.Left,
            sources.Logs.ClassOf(card) is { } job ? JobPage.Accent(job.Role) : CardColours.Soft)
        {
            Corner = total > 0 ? $"{(done * 100 / total).ToString(culture)} %" : string.Empty,
            CornerDone = card.Done,
            Foot = string.Join(", ", card.Zones),
            Done = card.Done,
            Image = sources.Logs.PictureOf(card),
            Icon = sources.Logs.IconOf(card),
            More = card.More,
            Open = () => preview.Details(new InfoTarget(InfoKind.HuntingLog, card.Next, CollectibleKind.HuntingLog)),
        };
    }

    private static string LabelOf(StandingFilter filter) => L.T(filter switch { StandingFilter.Unfinished => Text.StandingUnfinished, StandingFilter.Finished => Text.DutyFinished, _ => Text.FacetAll });
}

using System.Globalization;
using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F188, F194: a card for each variant or deep dungeon, as high as what it shows; a click opens its sheet.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class DungeonPage(CollectibleKind kind, NativeSources sources, PreviewLinks preview, Action toList) : CardPage
{
    private const int Shown = 3; // of the highest cards, in the window
    private const float FiltersWidth = 360f;

    private TabBarNode? filters;
    private TextNode? note;
    private LootListNode? cards;
    private IReadOnlyList<DutyRow> onPage = []; // R-1790
    private (int Version, StandingFilter Filter, BarLook Bars)? shown;
    private bool choosing; // the bar tells its own choice as a click

    /// <summary>R-1784.</summary>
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
        Button(root, CircleButtonIcon.Document, Text.ViewList, toList);
        WishMenu.Button(root, new Vector2(Bar + Gap, 0f), Bar, sources, () => sources.Missing.OfDuties(onPage)); // F189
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

    /// <summary>R-1892: the cards are all on the page, but for those that the filter leaves out.</summary>
    public override bool Reveal(uint id) => RaidCards.Find(sources.Raids.Series, id) is { } found && found.Series.Kind == kind && RaidCards.Shows(sources.Raids.Card(found.Series, RaidMode.All, Filter), id);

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
            var some = sources.Raids.Cards(kind, RaidMode.All, Filter);
            onPage = [.. some.SelectMany(c => c.Shown.Versions).Where(v => !v.Masked).Select(v => v.Duty)];
            note!.String = some.Count == 0 ? L.F(Text.StandingNone, LabelOf(Filter)) : string.Empty;
            cards.Show([.. some.Select(Look)], filtered);
        }

        cards.Tick(Elapsed());
    }

    private LootCard Look(RaidCard card)
    {
        var culture = CultureInfo.CurrentCulture;
        var duty = card.Shown.Versions[0].Duty;
        var (done, total) = card.Progress;
        var subtitle = string.Join("  ·  ", new[]
        {
            sources.ExpansionName(duty.Expansion),
            card.Level > 0 ? $"{L.T(Text.InfoLevel)} {card.Level.ToString(culture)}" : null,
        }.Where(t => !string.IsNullOrEmpty(t)));
        return new LootCard(duty.Id, card.Title, subtitle, card.Counts, card.Loot, RaidLooks.Accent(card.Series))
        {
            Corner = card.Known && total > 0 ? $"{(done * 100 / total).ToString(culture)} %" : string.Empty,
            CornerDone = done == total,
            Done = card.Done,
            Image = card.Shown.Image,
            Icon = duty.Icon,
            More = card.More,
            Open = card.Shown.Masked ? null : () => preview.Details(new InfoTarget(InfoKind.Duty, duty.Id, kind)),
        };
    }

    private static string LabelOf(StandingFilter filter) => L.T(filter switch { StandingFilter.Unfinished => Text.DutyLeft, StandingFilter.Finished => Text.DutyFinished, _ => Text.FacetAll });
}

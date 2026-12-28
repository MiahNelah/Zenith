using System.Globalization;
using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Spec F198: a card for each zone of the sightseeing log; a click on a vista opens its sheet.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class VistaPage(NativeSources sources, PreviewLinks preview, Action toList) : CardPage
{
    private const int Shown = 3; // of the highest cards, in the window
    private const float FiltersWidth = 360f;

    private TabBarNode? filters;
    private TextNode? note;
    private LootListNode? cards;
    private (int Version, int Hour, StandingFilter Filter, BarLook Bars)? shown;
    private bool choosing; // the bar tells its own choice as a click

    private StandingFilter Filter
    {
        get => sources.Ui.Config.StandingFilters.GetValueOrDefault(CollectibleKind.Vista);
        set
        {
            if (!choosing && Filter != value)
            {
                sources.Ui.Config.StandingFilters[CollectibleKind.Vista] = value;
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

        var minute = EorzeaClock.Minute(DateTimeOffset.UtcNow); // R-1881: the hours of the vistas are whole ones
        var now = (sources.UnlockVersion(), minute / 60, Filter, NativeBars.Current);
        if (shown != now)
        {
            var filtered = shown is { } last && last.Filter != Filter;
            shown = now;
            var some = VistaCards.Filter(sources.Vistas.Cards(minute), Filter);
            note!.String = some.Count == 0 ? L.F(Text.StandingNone, LabelOf(Filter)) : string.Empty;
            cards.Show([.. some.Select(Look)], filtered);
        }

        cards.Tick(Elapsed());
    }

    private void Open(LootItem vista)
    {
        if (vista.Name != Spoilers.Mask)
        {
            preview.Details(new InfoTarget(InfoKind.Sources, vista.Id, CollectibleKind.Vista));
        }
    }

    private LootCard Look(VistaCard card)
    {
        var (done, total) = card.Progress;
        var zone = card.Zone;
        var region = card.Masked || zone.Region == zone.Name ? null : zone.Region;
        return new LootCard(zone.Id, card.Title, string.Join("  ·  ", new[] { sources.ExpansionName(zone.Expansion), region }.Where(t => !string.IsNullOrEmpty(t))), card.Counts, card.Spots, RaidLooks.Accent(zone.Expansion ?? 0, false))
        {
            Corner = total > 0 ? $"{(done * 100 / total).ToString(CultureInfo.CurrentCulture)} %" : string.Empty,
            CornerDone = card.Done,
            Done = card.Done,
            Foot = string.Join("  ·  ", Foot(card)),
            FootColour = card.Open > 0 ? CardColours.Gold : CardColours.Soft,
            Image = card.Image,
            More = card.More,
        };
    }

    /// <summary>R-1881, R-1883: the first zones have hours and no experience, the others the contrary.</summary>
    private static IEnumerable<string> Foot(VistaCard card)
    {
        if (card.Open > 0)
        {
            yield return L.F(Text.VistaNow, card.Open);
        }

        var (total, left) = card.Experience;
        if (total > 0)
        {
            yield return L.F(Text.VistaExperience, total.ToString("N0", CultureInfo.CurrentCulture));
            if (left > 0 && left < total)
            {
                yield return L.F(Text.VistaExperienceLeft, left.ToString("N0", CultureInfo.CurrentCulture));
            }
        }
    }

    private static string LabelOf(StandingFilter filter) => L.T(filter switch { StandingFilter.Unfinished => Text.StandingUnfinished, StandingFilter.Finished => Text.DutyFinished, _ => Text.FacetAll });
}

using System.Globalization;
using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F192: a card for each event; a click opens its sheet.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class EventPage(NativeSources sources, PreviewLinks preview, Action toList) : CardPage
{
    private const int Shown = 3; // of the highest cards, in the window
    private const float FiltersWidth = 460f;

    private TabBarNode? filters;
    private TextNode? note;
    private LootListNode? cards;
    private IReadOnlyList<EventRow> onPage = []; // R-1790
    private (int Version, DateOnly Day, EventFilter Filter, BarLook Bars)? shown;
    private bool choosing; // the bar tells its own choice as a click

    private EventFilter Filter
    {
        get => sources.Ui.Config.EventFilter;
        set
        {
            if (!choosing && Filter != value)
            {
                sources.Ui.Config.EventFilter = value;
                sources.Ui.Save();
            }
        }
    }

    protected override void Build(ResNode root, Vector2 size)
    {
        Button(root, CircleButtonIcon.Document, Text.ViewList, toList);
        WishMenu.Button(root, new Vector2(Bar + Gap, 0f), Bar, sources, () => sources.Missing.OfRuns(onPage)); // F189
        filters = new TabBarNode { Position = new Vector2(2f * (Bar + Gap), 0f), Size = new Vector2(FiltersWidth, Bar) };
        filters.AttachNode(root);
        choosing = true;
        foreach (var filter in Enum.GetValues<EventFilter>())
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

    /// <summary>The list shows the line.</summary>
    public override bool Reveal(uint id) => false;

    public override void Refresh()
    {
        if (cards is null)
        {
            return;
        }

        var now = (sources.UnlockVersion(), DateOnly.FromDateTime(DateTime.UtcNow), Filter, NativeBars.Current);
        if (shown != now)
        {
            var filtered = shown is { } last && last.Filter != now.Filter;
            shown = now;
            var some = EventCards.Filter(sources.Events.Cards(now.Item2), Filter);
            onPage = [.. some.Where(c => !c.Masked).Select(c => c.Run)];
            note!.String = some.Count == 0 ? L.F(Text.StandingNone, LabelOf(Filter)) : string.Empty;
            cards.Show([.. some.Select(Look)], filtered);
        }

        cards.Tick(Elapsed());
    }

    /// <summary>A colour for each type; neither the green nor the yellow of the states.</summary>
    private static Vector4 Accent(string? type) => type switch
    {
        GameEvents.Seasonal => new Vector4(0.46f, 0.70f, 0.98f, 1f),
        GameEvents.Collaboration => new Vector4(0.72f, 0.52f, 0.98f, 1f),
        _ => new Vector4(0.98f, 0.48f, 0.76f, 1f),
    };

    private LootCard Look(EventCard card)
    {
        var (owned, total) = card.Progress;
        var line = card.Line;
        return new LootCard(line.Id, card.Title, $"{L.T(GameEvents.Labels[line.Type])}  ·  {GameEvents.Years(line.Runs.Select(r => Core.Sources.EventCalendar.YearOf(r.Period)))}", card.Counts, card.Loot, Accent(line.Type))
        {
            Corner = total > 0 ? $"{(owned * 100 / total).ToString(CultureInfo.CurrentCulture)} %" : string.Empty,
            CornerDone = card.Done,
            Foot = string.Join("  ·  ", new[] { card.Dated ? GameEvents.Dates(card.Run.Period, L.Language) : null, card.State is { } state ? L.T(state) : null }.OfType<string>()),
            FootColour = card.State switch { Text.EventNow or Text.EventLasting => Labels.Green, Text.EventComing => Labels.Yellow, _ => CardColours.Soft },
            Done = card.Done,
            Image = card.Image,
            Icon = card.Masked ? 0 : card.Run.Icon,
            More = card.More,
            Open = card.Masked ? null : () => preview.Details(GameEvents.Page(line.Id) with { Part = (int)card.Run.Id }),
        };
    }

    private static string LabelOf(EventFilter filter) => L.T(filter switch { EventFilter.Ongoing => Text.EventNow, EventFilter.ToDo => Text.DutyLeft, EventFilter.Finished => Text.DutyFinished, _ => Text.FacetAll });
}

using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Spec F192: a card for each event; a click opens its sheet.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class EventPage(NativeSources sources, PreviewLinks preview, Action toList) : CardListPage<EventCard, EventFilter>(sources, preview, toList)
{
    /// <summary>A colour for each type; neither the green nor the yellow of the states.</summary>
    private static Vector4 Accent(string? type) => type switch
    {
        GameEvents.Seasonal => new Vector4(0.46f, 0.70f, 0.98f, 1f),
        GameEvents.Collaboration => new Vector4(0.72f, 0.52f, 0.98f, 1f),
        _ => new Vector4(0.98f, 0.48f, 0.76f, 1f),
    };

    protected override EventFilter Kept
    {
        get => Sources.Ui.Config.EventFilter;
        set => Sources.Ui.Config.EventFilter = value;
    }

    protected override string LabelOf(EventFilter filter) => L.T(filter switch { EventFilter.Ongoing => Text.EventNow, EventFilter.ToDo => Text.DutyLeft, EventFilter.Finished => Text.DutyFinished, _ => Text.FacetAll });

    protected override float FiltersWidth => 460f;

    protected override int Moment => Today.DayNumber;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    protected override Func<IReadOnlyList<MissingWish>> Wishes => () => Sources.Missing.OfRuns(Listed.Where(c => !c.Masked).Select(c => c.Run));

    protected override IReadOnlyList<EventCard> Read(EventFilter filter) => EventCards.Filter(Sources.Events.Cards(Today), filter);

    protected override LootCard Look(EventCard card)
    {
        var (owned, total) = card.Progress;
        var line = card.Line;
        return new LootCard(line.Id, card.Title, $"{L.T(GameEvents.Labels[line.Type])}  ·  {GameEvents.Years(line.Runs.Select(r => Core.Sources.EventCalendar.YearOf(r.Period)))}", card.Counts, card.Loot, Accent(line.Type))
        {
            Corner = Percent(owned, total),
            CornerDone = card.Done,
            Foot = Joined(card.Dated ? GameEvents.Dates(card.Run.Period, L.Language) : null, card.State is { } state ? L.T(state) : null),
            FootColour = card.State switch { Text.EventNow or Text.EventLasting => Labels.Green, Text.EventComing => Labels.Yellow, _ => CardColours.Soft },
            Done = card.Done,
            Image = card.Image,
            Icon = card.Masked ? 0 : card.Run.Icon,
            More = card.More,
            Open = card.Masked ? null : () => Preview.Details(GameEvents.Page(line.Id) with { Part = (int)card.Run.Id }),
        };
    }
}

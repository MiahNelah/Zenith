using Zenith.Core.Collectibles;
using Zenith.Core.Overview;
using Zenith.Game;

namespace Zenith.Ui;

/// <summary>Spec F192: what the cards of the events say. Framework thread only.</summary>
internal sealed class EventOverview(GameDataCatalog catalog, SpoilerGuard spoilers, DetailCards details, Func<IReadOnlyList<CollectibleTab>> tabs)
{
    /// <summary>In the order of the tab: the last one held first.</summary>
    public IReadOnlyList<EventCard> Cards(DateOnly today)
    {
        var tab = tabs().FirstOrDefault(t => t.Kind == CollectibleKind.Event);
        return [.. catalog.Events.Rows.Select(r => catalog.Events.Lines[r.Id]).Select(line => EventCards.Card(
            line, today, tab is not null && spoilers.Hides(tab, line.Id), catalog.Events.Festivals, details.RewardCount, q => details.QuestStateOf(q)?.Status,
            details.RewardsOf([EventCards.RunOf(line, today)], today).Where(i => !spoilers.HidesItem(i.Id)), L.Language))];
    }
}

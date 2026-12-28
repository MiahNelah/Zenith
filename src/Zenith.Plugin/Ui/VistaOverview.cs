using Zenith.Core.Collectibles;
using Zenith.Game;
using Zenith.Services;

namespace Zenith.Ui;

/// <summary>Spec F198: what the cards of the sightseeing log say. Framework thread only.</summary>
internal sealed class VistaOverview(GameDataCatalog catalog, SpoilerGuard spoilers, CollectibleTracker tracker, Func<IReadOnlyList<CollectibleTab>> tabs)
{
    /// <param name="minute">Of the Eorzean day.</param>
    public IReadOnlyList<VistaCard> Cards(int minute)
    {
        var tab = tabs().FirstOrDefault(t => t.Kind == CollectibleKind.Vista);
        var seen = tracker.UnlockTest(CollectibleKind.Vista);
        return [.. catalog.Vistas.Zones.Select(z => VistaCards.Card(z, seen, id => tab is not null && spoilers.Hides(tab, id), id => Vistas.IsOpen(catalog.Vistas.Sources.For(id), minute), L.Language))];
    }
}

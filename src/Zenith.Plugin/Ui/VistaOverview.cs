using Zenith.Core.Collectibles;
using Zenith.Game;
using Zenith.Services;

namespace Zenith.Ui;

/// <summary>Spec F198: what the cards of the sightseeing log say. Framework thread only.</summary>
internal sealed class VistaOverview(GameDataCatalog catalog, SpoilerGuard spoilers, CollectibleTracker tracker, Func<IReadOnlyList<CollectibleTab>> tabs)
{
    /// <summary>R-2131.</summary>
    public Func<SeenWeather?> Seen { get; init; } = () => null;

    /// <summary>R-2490: what a vista waits for before its hours and its weather, null for nothing.</summary>
    public Func<uint, string?> Awaits { get; init; } = _ => null;

    public IReadOnlyList<VistaCard> Cards(DateTimeOffset now)
    {
        var sky = Seen();
        var tab = tabs().FirstOrDefault(t => t.Kind == CollectibleKind.Vista);
        var seen = tracker.UnlockTest(CollectibleKind.Vista);
        return [.. catalog.Vistas.Zones.Select(z => VistaCards.Card(z, seen, id => tab is not null && spoilers.Hides(tab, id), id => Vistas.IsOpen(catalog.Vistas.Sources.For(id), now, sky), L.Language, Awaits))];
    }
}

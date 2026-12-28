using Zenith.Core.Collectibles;
using Zenith.Game;

namespace Zenith.Ui;

/// <summary>Spec F197: what the cards of the aether currents say. Framework thread only.</summary>
internal sealed class CurrentOverview(GameDataCatalog catalog, SpoilerGuard spoilers, DetailCards details, Func<IReadOnlyList<CollectibleTab>> tabs)
{
    public IReadOnlyList<CurrentCard> Cards()
    {
        var tab = tabs().FirstOrDefault(t => t.Kind == CollectibleKind.AetherCurrent);
        var unlocked = details.OwnedCurrents();
        return [.. catalog.Currents.Rows.Select(r => catalog.Currents.Details[r.Id]).Select(z => CurrentCards.Card(z, unlocked, tab is not null && spoilers.Hides(tab, z.Id), spoilers.HidesQuest, L.Language))];
    }
}

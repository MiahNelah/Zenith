using System.Numerics;
using CollectionTracker.Core.Collectibles;
using Dalamud.Plugin.Services;

namespace CollectionTracker.Services;

/// <summary>R-626, R-699: opens the game's map on a quest giver, a monster, a merchant, a FATE, a harvest place or a vista, as a link in the chat does. Only on a click.</summary>
internal sealed class QuestMap(IGameGui gui)
{
    public void Show(QuestPlace place) => gui.OpenMapWithMapLink(place.Territory, place.Map, new Vector3(place.X, place.Y, place.Z));
}

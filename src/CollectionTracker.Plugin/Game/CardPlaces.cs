using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Sources;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>R-757: where the opponent that gives a Triple Triad card is, from the sheets, else from the zone files.</summary>
internal static class CardPlaces
{
    public static Dictionary<uint, QuestPlace> Load(IDataManager data, IReadOnlyDictionary<(CollectibleKind Kind, uint Id), uint> unlockItems, SourceMetadata sources)
    {
        const byte Person = 8; // Level.Type
        const uint Game = 0x23; // the upper half of a TripleTriad row
        var games = data.GetExcelSheet<TripleTriad>();
        var opponents = new Dictionary<uint, List<uint>>(); // item → people
        foreach (var person in data.GetExcelSheet<ENpcBase>())
        {
            foreach (var handler in person.ENpcData.Where(h => h.RowId >> 16 == Game))
            {
                if (games.GetRowOrDefault(handler.RowId) is { } game)
                {
                    foreach (var reward in game.ItemPossibleReward.Where(r => r.RowId != 0))
                    {
                        if (!opponents.TryGetValue(reward.RowId, out var list))
                        {
                            opponents[reward.RowId] = list = [];
                        }

                        list.Add(person.RowId);
                    }
                }
            }
        }

        var wanted = opponents.Values.SelectMany(o => o).ToHashSet();
        var places = new Dictionary<uint, QuestPlace>();
        foreach (var level in data.GetExcelSheet<Level>().Where(l => l.Type == Person && wanted.Contains(l.Object.RowId)))
        {
            if (MapPlaces.AtLevel(level) is { } place)
            {
                places.TryAdd(level.Object.RowId, place);
            }
        }

        foreach (var (person, at) in ZonePlaces.Find(data, wanted.Where(w => !places.ContainsKey(w)).ToHashSet(), ZoneObject.Person))
        {
            if (MapPlaces.At(at.Territory, at.X, at.Z) is { } place)
            {
                places[person] = place;
            }
        }

        var names = data.GetExcelSheet<ENpcResident>();
        var result = new Dictionary<uint, QuestPlace>();
        foreach (var ((kind, card), item) in unlockItems)
        {
            if (kind != CollectibleKind.TripleTriadCard || !opponents.TryGetValue(item, out var people))
            {
                continue;
            }

            var labels = sources.For(card).Select(s => s.Label.Trim()).ToList();
            var first = people.Where(places.ContainsKey).OrderBy(p => labels.FindIndex(l => string.Equals(l, names.GetRowOrDefault(p)?.Singular.ExtractText(), StringComparison.OrdinalIgnoreCase)) is var i and >= 0 ? i : int.MaxValue).FirstOrDefault();
            if (first != 0)
            {
                result[card] = places[first];
            }
        }

        return result;
    }
}

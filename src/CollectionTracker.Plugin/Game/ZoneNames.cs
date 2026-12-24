using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Sources;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>Spec R-706: the open zones by name, in the client's language and in English, the language of the texts without translation.</summary>
internal sealed class ZoneNames
{
    private readonly Dictionary<string, TerritoryType> zones = new(StringComparer.Ordinal);

    public ZoneNames(IDataManager data)
    {
        const uint OpenZone = 1; // TerritoryIntendedUse
        var open = data.GetExcelSheet<TerritoryType>().Where(t => t.TerritoryIntendedUse.RowId == OpenZone && t.Map.RowId != 0 && t.PlaceName.RowId != 0).ToList();
        foreach (var names in new[] { data.GetExcelSheet<PlaceName>(), data.GetExcelSheet<PlaceName>(ClientLanguage.English) })
        {
            foreach (var zone in open)
            {
                if (names.GetRowOrDefault(zone.PlaceName.RowId)?.Name.ExtractText() is { Length: > 0 } name)
                {
                    zones.TryAdd(PlaceTexts.Key(name), zone);
                }
            }
        }
    }

    public SourceMetadata Locate(SourceMetadata sources)
        => PlaceTexts.Locate(sources, (zone, x, y) => zones.TryGetValue(zone, out var found) ? MapPlaces.AtCoordinates(found, x, y) : null);
}

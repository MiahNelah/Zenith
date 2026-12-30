using Zenith.Core.Collectibles;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>R-699: places the game's map can show; null when the zone has no map.</summary>
internal static class MapPlaces
{
    /// <param name="x">World position, as <paramref name="z"/>.</param>
    public static QuestPlace? At(TerritoryType? territory, float x, float z) => territory is { } zone && zone.Map.RowId != 0 && zone.Map.ValueNullable is { } map ? At(map, zone.RowId, x, z) : null;

    /// <summary>A story version of a zone shares its map: the map tells its own zone.</summary>
    public static QuestPlace At(Map map, uint territory, float x, float z)
        => new(null, map.PlaceName.ValueNullable?.Name.ExtractText(), x, 0, z, map.TerritoryType.RowId != 0 ? map.TerritoryType.RowId : territory, map.RowId, map.SizeFactor, map.OffsetX, map.OffsetY);

    /// <summary>R-1191: the game's image of a map, null without one.</summary>
    public static Func<uint, Task<IDalamudTextureWrap>?> Images(IDataManager data, ITextureProvider textures)
        => map => TreasureMaps.Image(data.GetExcelSheet<Map>().GetRowOrDefault(map)?.Id.ExtractText()) is { } path && data.FileExists(path) ? textures.GetFromGame(path).RentAsync() : null;

    /// <summary>R-2340: the aetherytes the game draws on a map; the small ones of the cities are not there.</summary>
    public static Func<uint, IReadOnlyList<MapAetheryte>> Aetherytes(IDataManager data)
    {
        const byte Aetheryte = 3; // MapMarker.DataType
        var known = new Dictionary<uint, IReadOnlyList<MapAetheryte>>();
        var aetherytes = data.GetExcelSheet<Aetheryte>();
        return id =>
        {
            if (known.TryGetValue(id, out var ready))
            {
                return ready;
            }

            var found = new List<MapAetheryte>();
            if (data.GetExcelSheet<Map>().GetRowOrDefault(id) is { } map && data.GetSubrowExcelSheet<MapMarker>().GetRowOrDefault(map.MapMarkerRange) is { } markers)
            {
                foreach (var marker in markers)
                {
                    if (marker.DataType == Aetheryte && aetherytes.GetRowOrDefault(marker.DataKey.RowId) is { IsAetheryte: true } aetheryte && aetheryte.PlaceName.ValueNullable?.Name.ExtractText() is { Length: > 0 } name)
                    {
                        found.Add(new MapAetheryte(aetheryte.RowId, name, At(map, aetheryte.Territory.RowId, QuestPlace.WorldOfPixel(marker.X, map.OffsetX, map.SizeFactor), QuestPlace.WorldOfPixel(marker.Y, map.OffsetY, map.SizeFactor))));
                    }
                }
            }

            return known[id] = found;
        };
    }

    /// <summary>R-2341: what each aetheryte of the player costs from here; an estate is not one of a map. Nothing during a loading screen.</summary>
    public static IReadOnlyDictionary<uint, uint> Fares(IAetheryteList aetherytes)
    {
        var fares = new Dictionary<uint, uint>();
        var count = aetherytes.Length; // asked once: the game makes its whole list again each time, and "foreach" asks twice for each
        for (var i = 0; i < count; i++)
        {
            if (aetherytes[i] is { SubIndex: 0, Ward: 0, Plot: 0 } entry)
            {
                fares.TryAdd(entry.AetheryteId, entry.GilCost);
            }
        }

        return fares;
    }

    /// <summary>R-704: a position of the Level sheet.</summary>
    public static QuestPlace? AtLevel(Level? level) => level is { } at && at.Map.RowId != 0 && at.Map.ValueNullable is { } map ? At(map, at.Territory.RowId, at.X, at.Z) : null;

    /// <summary>From what the player reads on the map: a coordinate is cut to a tenth, its middle is the best guess.</summary>
    public static QuestPlace? AtCoordinates(TerritoryType? territory, double x, double y)
        => territory?.Map.ValueNullable is { } map ? At(territory, QuestPlace.World(x + 0.05, map.OffsetX, map.SizeFactor), QuestPlace.World(y + 0.05, map.OffsetY, map.SizeFactor)) : null;

    /// <summary>R-2351: a fishing hole or a spearfishing one, with its extent.</summary>
    /// <param name="radius">That of the sheet.</param>
    public static QuestPlace? AtHole(TerritoryType? territory, int x, int y, int radius)
    {
        const float Unit = 7f; // of the sheet, in one of the world
        return AtPixels(territory, x, y) is { } place ? place with { Radius = radius / Unit } : null;
    }

    /// <summary>From a point of the map's image, as fishing spots are.</summary>
    public static QuestPlace? AtPixels(TerritoryType? territory, int x, int y)
        => (x | y) != 0 && territory?.Map.ValueNullable is { } map
            ? At(territory, QuestPlace.WorldOfPixel(x, map.OffsetX, map.SizeFactor), QuestPlace.WorldOfPixel(y, map.OffsetY, map.SizeFactor))
            : null;
}

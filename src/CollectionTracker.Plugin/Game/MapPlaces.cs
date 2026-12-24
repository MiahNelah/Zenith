using CollectionTracker.Core.Collectibles;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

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

    /// <summary>R-704: a position of the Level sheet.</summary>
    public static QuestPlace? AtLevel(Level? level) => level is { } at && at.Map.RowId != 0 && at.Map.ValueNullable is { } map ? At(map, at.Territory.RowId, at.X, at.Z) : null;

    /// <summary>From what the player reads on the map: a coordinate is cut to a tenth, its middle is the best guess.</summary>
    public static QuestPlace? AtCoordinates(TerritoryType? territory, double x, double y)
        => territory?.Map.ValueNullable is { } map ? At(territory, QuestPlace.World(x + 0.05, map.OffsetX, map.SizeFactor), QuestPlace.World(y + 0.05, map.OffsetY, map.SizeFactor)) : null;

    /// <summary>From a point of the map's image, as fishing spots are.</summary>
    public static QuestPlace? AtPixels(TerritoryType? territory, int x, int y)
        => (x | y) != 0 && territory?.Map.ValueNullable is { } map
            ? At(territory, QuestPlace.WorldOfPixel(x, map.OffsetX, map.SizeFactor), QuestPlace.WorldOfPixel(y, map.OffsetY, map.SizeFactor))
            : null;
}

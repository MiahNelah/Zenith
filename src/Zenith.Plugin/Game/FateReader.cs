using Zenith.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>R-696: the FATEs with a known loot; their places are in the game's zone files, not in its sheets.</summary>
internal static class FateReader
{
    public static FateCatalog Load(IDataManager data, Supplement supplement)
    {
        var sheet = data.GetExcelSheet<Fate>();
        var items = data.GetExcelSheet<Item>();
        var rows = supplement.Fates.Keys.Select(id => sheet.GetRowOrDefault(id)).OfType<Fate>().ToList();
        var radii = new Dictionary<uint, float>();
        var places = ZonePlaces.Find(data, rows.Where(f => f.Location != 0).Select(f => f.Location).ToHashSet(), ZoneObject.Area, radii: radii);
        return Fates.Build(
            rows.Select(f =>
            {
                TerritoryType? territory = places.TryGetValue(f.Location, out var at) ? at.Territory : null;
                var map = territory?.Map.ValueNullable;
                return new FateRow(
                    f.RowId,
                    f.Name.ExtractText(),
                    f.MapIcon != 0 ? f.MapIcon : f.Icon,
                    f.ClassJobLevel,
                    territory?.PlaceName.ValueNullable?.Name.ExtractText(),
                    territory?.PlaceNameRegion.ValueNullable?.Name.ExtractText(),
                    territory is { } zone ? (int)zone.ExVersion.RowId : null,
                    map is { } m ? QuestPlace.Coordinate(at.X, m.OffsetX, m.SizeFactor) : 0,
                    map is { } n ? QuestPlace.Coordinate(at.Z, n.OffsetY, n.SizeFactor) : 0,
                    [.. supplement.Fates[f.RowId].Select(i => (i, items.GetRowOrDefault(i)?.Name.ExtractText() ?? string.Empty)).Where(i => i.Item2.Length > 0)])
                {
                    Place = MapPlaces.At(territory, at.X, at.Z) is { } place ? place with { Radius = radii.GetValueOrDefault(f.Location) } : null, // R-699, R-2352
                };
            }),
            Ui.L.Language);
    }
}

using Zenith.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>R-694, R-696: where FATEs and people are, from the game's zone files (read as any other data file).</summary>
internal static class ZonePlaces
{
    private static readonly string[] Files = ["planevent.lgb", "planmap.lgb", "planlive.lgb"];

    /// <summary>TerritoryIntendedUse: towns, open world, Diadem, Eureka, Bozja, Occult Crescent.</summary>
    private static readonly HashSet<uint> Uses = [0, 1, 47, 41, 48, 61];

    /// <summary>R-841: outposts, housing, inns and headquarters, Gold Saucer, Firmament, Cosmic Exploration.</summary>
    private static readonly HashSet<uint> OtherUses = [.. Uses, 7, 13, 15, 21, 23, 60];

    /// <param name="radii">R-2352: filled with those of the areas.</param>
    /// <param name="everywhere">R-841: also the other inhabited zones and the files of second rank.</param>
    public static Dictionary<uint, (TerritoryType Territory, float X, float Z)> Find(IDataManager data, IReadOnlySet<uint> wanted, ZoneObject kind, bool everywhere = false, Dictionary<uint, float>? radii = null)
    {
        if (wanted.Count == 0)
        {
            return [];
        }

        var found = new Dictionary<uint, (TerritoryType Territory, float X, float Z)>();
        var zones = data.GetExcelSheet<TerritoryType>()
            .Where(t => t.PlaceName.RowId != 0 && t.Map.RowId != 0)
            .Select(t => (Territory: t, Path: t.Bg.ExtractText()))
            .Where(t => t.Path.Contains('/', StringComparison.Ordinal)
                        && ((everywhere ? OtherUses : Uses).Contains(t.Territory.TerritoryIntendedUse.RowId) || t.Path.Contains("/fld/", StringComparison.Ordinal) || t.Path.Contains("/bah/", StringComparison.Ordinal)))
            .GroupBy(t => t.Path[..(t.Path.LastIndexOf('/') + 1)], StringComparer.Ordinal);
        foreach (var zone in zones)
        {
            var territory = zone.MinBy(t => t.Territory.RowId).Territory; // the story versions of a zone come after it
            foreach (var name in everywhere ? [.. Files, "planner.lgb"] : Files)
            {
                if (data.GetFile($"bg/{zone.Key}{name}") is not { } file)
                {
                    continue;
                }

                foreach (var (id, (x, z)) in ZoneFiles.FindPlaces(file.Data, wanted, kind))
                {
                    found.TryAdd(id, (territory, x, z));
                }

                if (radii is not null)
                {
                    foreach (var (id, radius) in ZoneFiles.FindRadii(file.Data, wanted))
                    {
                        radii.TryAdd(id, radius);
                    }
                }
            }
        }

        return found;
    }
}

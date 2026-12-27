using Zenith.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Spec F116, F117: the zones of the field operations and side contents; the spots of the treasure maps.</summary>
internal static class AreaReader
{
    private const uint DiademZone = 939; // TerritoryType

    /// <summary>R-1180: the only content the source categories do not name.</summary>
    public static string DiademName(IDataManager data) => NameOf(data.GetExcelSheet<TerritoryType>().GetRowOrDefault(DiademZone));

    private static string NameOf(TerritoryType? zone) => zone?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;

    public static IReadOnlyDictionary<CollectibleKind, AreaCatalog> Load(IDataManager data)
        => Areas.Kinds.ToDictionary(k => k, k => Areas.Build(
            Areas.All.Where(a => a.Tab == k).Select(a => Read(data, a)).OfType<AreaRow>(),
            group => group == Areas.Diadem ? DiademName(data) : Ui.L.Category(group)));

    private static AreaRow? Read(IDataManager data, AreaSource source)
    {
        if (data.GetExcelSheet<TerritoryType>().GetRowOrDefault(source.Territories[0]) is not { } zone)
        {
            return null;
        }

        var content = source.Content == 0 ? null : data.GetExcelSheet<ContentFinderCondition>().GetRowOrDefault(source.Content);
        var asked = source.Quest != 0 ? source.Quest : content is { } c && c.UnlockCriteria.Is<Quest>() ? c.UnlockCriteria.RowId : 0;
        var quest = asked == 0 ? null : data.GetExcelSheet<Quest>().GetRowOrDefault(asked);
        return new AreaRow(source.Territories[0], NameOf(zone), source.Group)
        {
            Icon = data.GetExcelSheet<ContentType>().GetRowOrDefault(source.Type)?.Icon ?? 0,
            Image = content is { Image: not 0 } pictured ? (uint)pictured.Image : (uint)(quest?.Icon ?? 0),
            Level = content?.ClassJobLevelRequired ?? quest?.ClassJobLevel[0] ?? 0,
            Expansion = (int)Math.Max(zone.ExVersion.RowId, quest?.Expansion.RowId ?? 0),
            Region = zone.PlaceNameRegion.ValueNullable?.Name.ExtractText(),
            Quest = quest?.RowId ?? 0,
            QuestName = quest?.Name.ExtractText().TrimStart('\uE0BE', '\uE0BF', ' '),
            Territories = source.Territories,
        };
    }

    /// <summary>R-1190: a treasure map → every spot the game may choose.</summary>
    public static IReadOnlyDictionary<uint, IReadOnlyList<QuestPlace>> TreasureSpots(IDataManager data)
    {
        var sheet = data.GetSubrowExcelSheet<TreasureSpot>();
        var spots = new Dictionary<uint, List<QuestPlace>>();
        foreach (var rank in data.GetExcelSheet<TreasureHuntRank>().Where(r => r.ItemName.RowId != 0))
        {
            if (!sheet.TryGetRow(rank.RowId, out var lines))
            {
                continue;
            }

            foreach (var line in lines.Where(l => l.Location.RowId != 0))
            {
                if (MapPlaces.AtLevel(line.Location.ValueNullable) is not { } place)
                {
                    continue;
                }

                if (!spots.TryGetValue(rank.ItemName.RowId, out var known))
                {
                    spots[rank.ItemName.RowId] = known = [];
                }

                known.Add(place);
            }
        }

        return spots.ToDictionary(s => s.Key, s => (IReadOnlyList<QuestPlace>)[.. s.Value.Distinct()]);
    }
}

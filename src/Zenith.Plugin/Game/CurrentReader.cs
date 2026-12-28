using Zenith.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Spec F147: the aether currents of the sheets, and their places from the game's zone files.</summary>
internal static class CurrentReader
{
    public static CurrentCatalog Load(IDataManager data)
    {
        var currents = data.GetExcelSheet<AetherCurrent>().Select(c => c.RowId).Where(c => c != 0).ToHashSet();
        var things = data.GetExcelSheet<EObj>().Where(e => currents.Contains(e.Data.RowId)).GroupBy(e => e.Data.RowId).ToDictionary(g => g.Key, g => g.First().RowId);
        var places = ZonePlaces.Find(data, things.Values.ToHashSet(), ZoneObject.Thing);
        var expansions = data.GetExcelSheet<ExVersion>();

        AetherCurrentSpot SpotOf(AetherCurrent current)
        {
            if (current.Quest.RowId != 0 && current.Quest.ValueNullable is { } quest)
            {
                return new AetherCurrentSpot(current.RowId, MapPlaces.AtLevel(quest.IssuerLocation.ValueNullable), quest.RowId, NpcReader.QuestOf(quest).Name);
            }

            return new AetherCurrentSpot(current.RowId, things.TryGetValue(current.RowId, out var thing) && places.TryGetValue(thing, out var at) ? MapPlaces.At(at.Territory, at.X, at.Z) : null);
        }

        return AetherCurrents.Build(
            data.GetExcelSheet<AetherCurrentCompFlgSet>().Where(s => s.Territory.RowId != 0).Select(s => (Set: s, Zone: s.Territory.ValueNullable)).Where(s => s.Zone is not null)
                .Select(s => new CurrentZone(
                    s.Set.RowId,
                    s.Zone!.Value.PlaceName.ValueNullable?.Name.ExtractText(),
                    s.Zone!.Value.PlaceNameRegion.ValueNullable?.Name.ExtractText(),
                    (int)s.Zone!.Value.ExVersion.RowId,
                    [.. s.Set.AetherCurrents.Where(c => c.RowId != 0).Select(c => c.ValueNullable).OfType<AetherCurrent>().Select(SpotOf)])
                {
                    Picture = ZonePicture.Of(s.Zone!.Value.LoadingImage.ValueNullable?.FileName.ExtractText()),
                }),
            e => expansions.GetRowOrDefault((uint)e)?.Name.ExtractText() ?? "?");
    }
}

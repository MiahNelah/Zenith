using Zenith.Core.Collectibles;
using Zenith.Services;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Spec F130, F131: the sectors of the voyages, the quests of the events.</summary>
internal static class VoyageReader
{
    public static VoyageCatalog Load(IDataManager data)
    {
        const uint FirstSubmersible = 100; // ItemUICategory: the parts of the airships, then those of the submersibles
        var parts = data.GetExcelSheet<Item>().Where(i => i.Icon != 0 && MiscItems.KindOf(i.ItemUICategory.RowId) == CollectibleKind.Vessel).ToList();
        uint IconOf(bool airship) => parts.Where(i => i.ItemUICategory.RowId < FirstSubmersible == airship).Select(i => (uint)i.Icon).FirstOrDefault();
        var (sea, sky) = (IconOf(false), IconOf(true));
        return Voyages.Build(
            [
                .. data.GetExcelSheet<SubmarineExploration>().Where(s => !s.StartingPoint)
                    .Select(s => new SectorRow(s.RowId, false, s.Destination.ExtractText(), s.Map.ValueNullable?.Name.ExtractText(), s.RankReq, s.SurveyDurationmin, sea)),
                .. data.GetExcelSheet<AirshipExplorationPoint>().Where(p => !p.Passengers) /* the former Diadem */.Select(p => (Point: p, Name: p.Name.ExtractText()))
                    .Select(p => new SectorRow(Voyages.AirshipLine(p.Point.RowId), true, p.Name, Voyages.SeaOf(p.Name), p.Point.RankReq, p.Point.SurveyDurationmin, sky)),
            ],
            EmbeddedSources.LoadVoyages(),
            Ui.L.Language);
    }

    public static EventCatalog Events(IDataManager data)
    {
        const uint Trials = 61804; // the icon of their type: the other collaborations are fights
        const string Tomestone = "Irregular Tomestone";
        var tomestones = data.GetExcelSheet<Item>(Dalamud.Game.ClientLanguage.English).Where(i => i.Icon != 0).Select(i => (Name: i.Name.ExtractText(), i.Icon)).Where(i => i.Name.StartsWith(Tomestone, StringComparison.Ordinal)).ToList();
        uint IconOf(Core.Sources.EventPeriod run)
        {
            if (!run.Name.StartsWith(Core.Sources.EventCalendar.TreasureTrove, StringComparison.Ordinal))
            {
                return Trials;
            }

            var word = Core.Sources.EventCalendar.NameOnly(run.Name).Split(' ')[^1]; // "The Hunt for Allegory"
            return tomestones.Where(t => t.Name.Contains(word, StringComparison.OrdinalIgnoreCase)).Concat(tomestones).Select(t => (uint)t.Icon).DefaultIfEmpty(Trials).First();
        }

        var festivals = data.GetExcelSheet<Quest>().Where(q => q.Festival.RowId != 0 && q.JournalGenre.RowId != 0 && !q.Name.IsEmpty).GroupBy(q => q.Festival.RowId).ToDictionary(g => g.Key, g =>
        {
            var genres = g.Select(q => q.JournalGenre.ValueNullable?.Name.ExtractText().Trim()).Distinct().ToList();
            var quests = g.Select(NpcReader.QuestOf).ToList();
            return new FestivalQuests(genres.Count == 1 ? genres[0] : null, g.Select(q => (uint)q.IconSpecial).FirstOrDefault(i => i != 0), quests) { Pictures = [.. g.Select(q => (uint)q.Icon)] };
        });
        return GameEvents.Build(EmbeddedSources.Events, festivals, IconOf, Ui.L.Language);
    }
}

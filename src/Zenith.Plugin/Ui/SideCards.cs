using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Game;
using Zenith.Services;

namespace Zenith.Ui;

/// <summary>Spec F174: what the cards of the side contents say. Framework thread only.</summary>
internal sealed class SideCards(IDataManager data, GameDataCatalog catalog, CraftState character, SpoilerGuard spoilers, DetailCards details, QuestCards states, Func<IReadOnlyList<CollectibleTab>> tabs, UiContext ui)
{
    private const long Pause = 1000; // ms

    private readonly Lazy<IReadOnlyDictionary<SideChain, IReadOnlyList<SideQuest>>> quests = new(() => SideReader.Quests(data));
    private readonly Lazy<IReadOnlyList<SupportJob>> jobs = new(() => [.. data.GetExcelSheet<MKDSupportJob>().Where(j => !j.Name.IsEmpty).Select(j => new SupportJob(j.RowId, j.Name.ExtractText(), j.LevelMax))]);
    private long next;
    private int version;

    /// <summary>Changes with the quests of these contents, some of which are in no tab; looked at once a second.</summary>
    public int Version
    {
        get
        {
            if (Environment.TickCount64 >= next)
            {
                next = Environment.TickCount64 + Pause;
                var hash = default(HashCode);
                foreach (var quest in quests.Value.Values.SelectMany(q => q).Select(q => q.Id).Concat(SideContents.All.SelectMany(ZonesOf).Select(z => z.Area.Quest)))
                {
                    hash.Add(Done(quest));
                }

                hash.Add(character.SideLevels.Version); // R-1650
                version = hash.ToHashCode();
            }

            return version;
        }
    }

    public IReadOnlyList<SideCard> All()
    {
        var known = character.HasLoaded && !ui.Config.TrackingOff;
        return [.. SideContents.All.Select(source =>
        {
            IReadOnlyList<SideZone> zones = [.. ZonesOf(source).Select(z => new SideZone(z.Area, z.Tab, known ? z.Area.Quest == 0 || Done(z.Area.Quest) == true : null, tabs().FirstOrDefault(t => t.Kind == z.Tab) is { } tab && spoilers.Hides(tab, z.Area.Id)))];
            return SideContents.Card(
                source,
                source.Id == SideContent.Ishgard && source.Story is { } story ? SideReader.GenreName(data, story.Genre) ?? string.Empty : L.Category(source.Groups[0]),
                zones,
                chain => quests.Value.GetValueOrDefault(chain) ?? [],
                known ? id => Done(id) == true : null,
                spoilers.HidesQuest,
                known ? details.SideCount(source.Id, [.. zones.Select(z => z.Area)]) : null,
                source.Id == SideContent.Bozja ? Raids() : [],
                L.Language) is { } card
                ? card with { Ranks = known && !zones.All(z => z.Masked) ? SideLevels.Of(source.Id, character.SideLevels.Seen, jobs.Value, L.Language) : [] } : null;
        }).OfType<SideCard>()];
    }

    private IEnumerable<(AreaRow Area, CollectibleKind Tab)> ZonesOf(SideSource source)
        => source.Groups.SelectMany(g => catalog.Areas.SelectMany(a => a.Value.Rows.Select(r => a.Value.Details[r.Id]).Where(z => z.Group == g).Select(z => (z, a.Key))));

    private bool? Done(uint quest) => quest != 0 && data.GetExcelSheet<Quest>().GetRowOrDefault(quest) is { } row ? character.Done(row) : null;

    /// <summary>R-1641: null states, of a tab that is not followed, are not counted.</summary>
    private IReadOnlyList<SideCount> Raids()
        => CraftRecipes.Opened(catalog.Raids.Details.Values.Where(d => d.Public).Select(d => states.State((CollectibleKind.Raid, d.Id)))) is { } raids ? [new SideCount(L.T(Text.TabRaids), raids.Owned, raids.Total)] : [];
}

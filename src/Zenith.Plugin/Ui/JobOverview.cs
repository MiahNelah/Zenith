using Zenith.Core.Collectibles;
using Zenith.Game;
using Zenith.Services;

namespace Zenith.Ui;

/// <summary>Spec F193: what the cards of the classes and jobs say. Framework thread only.</summary>
internal sealed class JobOverview(GameDataCatalog catalog, SpoilerGuard spoilers, DetailCards details, CollectibleTracker tracker, Func<IReadOnlyList<CollectibleTab>> tabs)
{
    /// <summary>In the order of the tab, without the classes whose job is unlocked (R-1563).</summary>
    public IReadOnlyList<JobCard> Cards()
    {
        var tab = tabs().FirstOrDefault(t => t.Kind == CollectibleKind.Job);
        return [.. catalog.Jobs.Rows.Where(r => tracker.CountsJob(r.Id)).Select(r => catalog.Jobs.Details[r.Id]).Select(job => JobCards.Card(
            job, details.JobLevels()?.GetValueOrDefault(job.Id), catalog.Jobs.Experience, tab is not null && spoilers.Hides(tab, job.Id), QuestsOf(job), details.OutfitsWorn(job.Outfits.Where(o => !spoilers.HidesItem(o))), L.Language))];
    }

    /// <summary>R-1860: the picture of a class.</summary>
    public uint PictureOf(JobRow job) => JobCards.ImageOf(QuestsOf(job));

    /// <summary>Each line once, without what a choice made impossible.</summary>
    private List<(uint Picture, Core.Overview.RowStatus? State)> QuestsOf(JobRow job)
        => [.. job.Quests.Select((q, i) => (Line: catalog.Quests.LineOf(q.Id)?.Id ?? 0, Picture: job.Pictures.ElementAtOrDefault(i))).Where(q => q.Line != 0 && tracker.QuestCounted(q.Line)).DistinctBy(q => q.Line)
            .Select(q => (spoilers.HidesQuest(q.Line) ? 0 : q.Picture, details.QuestStateOf(q.Line)?.Status))];
}

using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>R-1830: a class or a job. <see cref="Level"/>: null when nothing is known, 0 while it is locked.</summary>
/// <param name="Counts">The experience of the level, the quests, the outfits.</param>
/// <param name="Outfits">The missing ones first.</param>
public sealed record JobCard(JobRow Row, string Title, bool Masked, int? Level, uint Image, IReadOnlyList<SideCount> Counts, IReadOnlyList<LootItem> Outfits, bool QuestsDone)
{
    public bool AtCap => Level >= Row.Cap;

    /// <summary>R-1831: the outfits do not count.</summary>
    public bool Done => AtCap && QuestsDone;

    public int More => Math.Max(0, Outfits.Count - EventCards.MostLoot);
}

/// <summary>Spec F193.</summary>
public static class JobCards
{
    /// <param name="quests">Those that count, with their states: null when it is not followed.</param>
    /// <param name="outfits">With their states.</param>
    public static JobCard Card(
        JobRow row, JobLevel? at, IReadOnlyDictionary<int, int> experience, bool masked, IReadOnlyList<(uint Picture, RowStatus? State)> quests, IEnumerable<LootItem> outfits, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(outfits);
        var known = quests.Where(q => q.State is not null).ToList();
        var done = known.Count(q => q.State == RowStatus.Owned);
        var all = outfits.DistinctBy(o => o.Id).ToList();
        var followed = all.Where(o => o.State is { Status: not RowStatus.Unknown }).ToList();
        return new JobCard(
            row,
            masked ? Spoilers.Mask : row.Name?.Trim() ?? string.Empty,
            masked,
            at is null ? null : Jobs.LevelOf(row, at),
            masked ? 0 : ImageOf(quests),
            [.. new[]
            {
                Jobs.Next(row, at, experience) is { } next ? new SideCount(Loc.Get(language, Text.ColumnExperience), next.Points, next.Required) : null,
                known.Count == 0 ? null : new SideCount(Loc.Get(language, Text.TabQuests), done, known.Count),
                followed.Count == 0 ? null : new SideCount(Loc.Get(language, Text.TabOutfits), followed.Count(o => o.State!.Status == RowStatus.Owned), followed.Count),
            }.OfType<SideCount>()],
            masked ? [] : [.. all.OrderBy(o => o.State?.Status == RowStatus.Owned)],
            done == known.Count);
    }

    /// <summary>The picture of the last quest done, else of the first one.</summary>
    private static uint ImageOf(IReadOnlyList<(uint Picture, RowStatus? State)> quests)
        => quests.LastOrDefault(q => q is { Picture: not 0, State: RowStatus.Owned }).Picture is > 0 and var last ? last : quests.FirstOrDefault(q => q.Picture != 0).Picture;

    /// <summary>R-1831: all of them when nothing is known.</summary>
    public static IReadOnlyList<JobCard> Filter(IReadOnlyList<JobCard> cards, StandingFilter filter)
    {
        ArgumentNullException.ThrowIfNull(cards);
        return filter == StandingFilter.All || cards.All(c => c.Level is null) ? cards : [.. cards.Where(c => c.Done == (filter == StandingFilter.Finished))];
    }
}

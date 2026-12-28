using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>A quest of the story of a people, with its picture. <see cref="State"/>: null when it is not followed.</summary>
public sealed record StandingStep(NpcQuest Quest, uint Picture, RowStatus? State, bool Masked)
{
    public string Name => Masked ? Spoilers.Mask : Quest.Name;

    public uint Image => Masked ? 0 : Picture;
}

/// <summary>R-1730: a people or a client. <see cref="Rank"/>: null when nothing is known.</summary>
/// <param name="Counts">The esteem, then the story, then what is sold.</param>
/// <param name="Week">The deliveries of the week, null for none.</param>
public sealed record StandingCard(CollectibleKind Kind, StandingRow Row, string Title, bool Masked, int? Rank, IReadOnlyList<SideCount> Counts, SideCount? Week, IReadOnlyList<StandingStep> Steps)
{
    public bool Known => Rank is not null;

    /// <summary>The week is not a progress.</summary>
    public bool Done => Known && Rank >= Row.Last && Counts.All(c => c.Done);

    /// <summary>The picture of the last quest done, else of the first one.</summary>
    public uint Image => (Steps.LastOrDefault(s => s is { State: RowStatus.Owned, Image: not 0 }) ?? Steps.FirstOrDefault(s => s.Image != 0))?.Image ?? 0;

    /// <summary>How much of its currency the character has, null when unknown.</summary>
    public int? Held { get; init; }

    /// <summary>R-1733: the rank whose requests are told.</summary>
    public int AskedRank => Math.Clamp(Rank ?? 1, 1, Math.Max(1, Row.Last));
}

/// <summary>R-1732: a rank in the page of a people or a client, and what it gives. <see cref="Reached"/>: null when nothing is known.</summary>
/// <param name="Rank">0 for what has another condition.</param>
public sealed record StandingLine(int Rank, string Name, string Needs, bool? Reached, bool Current, IReadOnlyList<LootItem> Items);

/// <summary>R-1743: the cards shown.</summary>
public enum StandingFilter
{
    All,
    Unfinished,
    Finished,
}

/// <summary>Spec F183.</summary>
public static class StandingCards
{
    public const int MostCounts = 3;

    /// <summary>The deliveries that all the clients take in a week.</summary>
    public const int WeeklyDeliveries = 12;

    /// <param name="stateOf">The state of a quest, null when it is not followed.</param>
    /// <param name="goods">What is sold, with its states.</param>
    public static StandingCard Card(
        CollectibleKind kind, StandingRow row, Standing? standing, bool masked, Func<uint, RowStatus?> stateOf, Func<uint, bool> hidesQuest, IEnumerable<LootItem> goods, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(stateOf);
        ArgumentNullException.ThrowIfNull(hidesQuest);
        ArgumentNullException.ThrowIfNull(goods);
        var rank = Standings.RankOf(row, standing);
        var story = row.Quests.Where(q => !q.Daily).DistinctBy(q => q.Quest.Id).ToList();
        bool Done(uint quest) => stateOf(quest) == RowStatus.Owned;
        var open = story.Where(q => Done(q.Quest.Id) || !q.Locks.Any(Done)).ToList(); // R-1810: without what a choice made impossible
        var asked = open.DistinctBy(q => q.Locks.Where(l => open.Any(o => o.Quest.Id == l && o.Locks.Contains(q.Quest.Id))).Append(q.Quest.Id).Min()).Count(); // one for each choice
        IReadOnlyList<StandingStep> steps = [.. open.Select(q => new StandingStep(q.Quest, q.Picture, stateOf(q.Quest.Id), masked || hidesQuest(q.Quest.Id)))];
        var sold = goods.Where(RaidCards.IsCounted).DistinctBy(g => g.Id).ToList();
        return new StandingCard(
            kind,
            row,
            masked ? Spoilers.Mask : row.Name?.Trim() ?? string.Empty,
            masked,
            rank,
            [.. new[]
            {
                Esteem(row, standing, language),
                steps.Count == 0 || steps.All(s => s.State is null) ? null : new SideCount(Loc.Get(language, Text.SideStory), steps.Count(s => s.State == RowStatus.Owned), asked),
                sold.Count == 0 ? null : new SideCount(Loc.Get(language, Text.PageGoods), sold.Count(g => g.State!.Status == RowStatus.Owned), sold.Count),
            }.OfType<SideCount>()],
            row.Weekly > 0 ? new SideCount(Loc.Get(language, Text.StandingWeekly), rank is null ? 0 : Math.Clamp(standing!.Used, 0, row.Weekly), row.Weekly) : null,
            steps);
    }

    /// <summary>R-1731: the points of the rank; the ranks before the first one, at the last one, and when nothing is known.</summary>
    private static SideCount Esteem(StandingRow row, Standing? standing, Language language)
    {
        var rank = Standings.RankOf(row, standing) ?? 0;
        var label = NameOf(row, rank, language);
        return Standings.Next(row, standing) is { } next ? new SideCount(label, next.Points, next.Required) : new SideCount(label, rank, row.Last);
    }

    /// <summary>"4 - Estimé", "Rang 3".</summary>
    private static string NameOf(StandingRow row, int rank, Language language)
        => row.Ranks.FirstOrDefault(r => r.Rank == rank && rank > 0)?.Name?.Trim() is { Length: > 0 } name ? $"{rank} - {name}" : rank > 0 ? $"{Loc.Get(language, Text.VoyageRank)} {rank}" : Loc.Get(language, Text.VoyageRank);

    /// <summary>R-1732: rank by rank: what is sold, or what is asked for and what the next rank gives; then what asks for something else.</summary>
    /// <param name="item">Null for an item that is not to be shown.</param>
    public static IReadOnlyList<StandingLine> Lines(StandingRow row, Standing? standing, Func<uint, LootItem?> item, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(item);
        var rank = Standings.RankOf(row, standing);
        var next = Standings.Next(row, standing);
        IReadOnlyList<LootItem> Known(IEnumerable<uint> ids) => [.. ids.Where(i => i != 0).Distinct().Select(item).OfType<LootItem>()];
        var lines = row.Ranks.Where(r => r.Rank > 0).OrderBy(r => r.Rank).Select(r =>
        {
            var before = row.Ranks.FirstOrDefault(b => b.Rank == r.Rank - 1);
            var needs = rank >= r.Rank || before is not { Required: > 0 } ? string.Empty
                : next is { } now && rank == before.Rank ? $"{QuestInfo.Number(now.Points, language)} / {QuestInfo.Number(now.Required, language)}" : QuestInfo.Number(before.Required, language);
            return new StandingLine(
                r.Rank,
                NameOf(row, r.Rank, language),
                needs,
                rank is { } known ? known >= r.Rank : null,
                rank == r.Rank,
                row.Requests.Count > 0 ? Known([.. row.Requests.Where(q => q.Rank == r.Rank).OrderBy(q => q.Kind).Select(q => q.Item), .. r.Rewards.Where(g => g.Count > 0).Select(g => g.Item)])
                    : RaidCards.Sorted(Known(row.Goods.Where(g => RankOf(row, g) == r.Rank).Select(g => g.Item))));
        }).ToList();
        var others = RaidCards.Sorted(Known(row.Goods.Where(g => RankOf(row, g) == 0).Select(g => g.Item).Except(row.Goods.Where(g => RankOf(row, g) > 0).Select(g => g.Item))));
        return others.Count == 0 ? lines : [.. lines, new StandingLine(0, Loc.Get(language, Text.StandingOthers), string.Empty, null, false, others)];
    }

    private static int RankOf(StandingRow row, StandingGood good) => good.Rank <= 0 ? 0 : Math.Min(good.Rank, row.Last);

    /// <summary>R-1733: what a client asks for at a rank, by kind.</summary>
    public static IReadOnlyList<(RequestKind Kind, IReadOnlyList<LootItem> Items)> Asked(StandingCard card, Func<uint, LootItem?> item)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(item);
        return card.Masked ? [] : [.. card.Row.Requests.Where(r => r.Rank == card.AskedRank).GroupBy(r => r.Kind).OrderBy(g => g.Key)
            .Select(g => (g.Key, (IReadOnlyList<LootItem>)[.. g.Select(r => r.Item).Distinct().Select(item).OfType<LootItem>()])).Where(g => g.Item2.Count > 0)];
    }

    /// <summary>R-1743: all of them when nothing is known.</summary>
    public static IReadOnlyList<StandingCard> Filter(IReadOnlyList<StandingCard> cards, StandingFilter filter)
    {
        ArgumentNullException.ThrowIfNull(cards);
        return filter == StandingFilter.All || !cards.Any(c => c.Known) ? cards : [.. cards.Where(c => c.Done == (filter == StandingFilter.Finished))];
    }

    /// <summary>R-1734: the deliveries of the week, all clients together; null when nothing is known.</summary>
    public static int? UsedInWeek(IEnumerable<StandingCard> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        var known = cards.Where(c => c is { Known: true, Week: not null }).ToList();
        return known.Count == 0 ? null : Math.Min(WeeklyDeliveries, known.Sum(c => c.Week!.Owned));
    }
}

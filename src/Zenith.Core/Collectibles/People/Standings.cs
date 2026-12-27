using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

/// <summary>R-1543: a rank. <see cref="Required"/>: the points to earn at this rank to reach the next one; <see cref="Rewards"/>: what reaching the next one gives.</summary>
public sealed record StandingRank(int Rank, string? Name, int Required)
{
    public IReadOnlyList<(uint Item, int Count, bool Quality)> Rewards { get; init; } = [];
}

/// <summary>R-1552. <see cref="Rank"/>: the one it asks for.</summary>
public sealed record StandingQuest(NpcQuest Quest, int Rank, bool Daily);

/// <summary>R-1540: someone, or a people, whose esteem is earned. <see cref="Index"/>: its place in what the game knows of the character.</summary>
public sealed record StandingRow(uint Id, string? Name, uint Icon, int Index, IReadOnlyList<StandingRank> Ranks)
{
    public int Level { get; init; }

    public int? Expansion { get; init; }

    public string? ExpansionName { get; init; }

    public string? Region { get; init; }

    public QuestPlace? Place { get; init; }

    public NpcQuest? Unlock { get; init; }

    /// <summary>ENpcResident row, 0 for none.</summary>
    public uint Npc { get; init; }

    /// <summary>R-1551.</summary>
    public (uint Item, string Name, uint Icon)? Currency { get; init; }

    /// <summary>R-1552.</summary>
    public IReadOnlyList<StandingQuest> Quests { get; init; } = [];

    /// <summary>The deliveries of a week, 0 for none.</summary>
    public int Weekly { get; init; }

    public int Last => Ranks.Count == 0 ? 0 : Ranks.Max(r => r.Rank);
}

/// <summary>What the game knows of the character: the rank, the points earned at this rank, the deliveries of the week.</summary>
public sealed record Standing(int Rank, int Points, int Used = 0);

public sealed record StandingCatalog(IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets, IReadOnlyDictionary<uint, StandingRow> Details);

/// <summary>Specs F164, F165: ranks earned from someone.</summary>
public static class Standings
{
    /// <summary>R-1552: the page of the quests.</summary>
    public const int QuestPage = 1;

    /// <summary>What separates the rank from the points in the note of a line.</summary>
    public const string Joint = " · ";

    /// <summary>R-1541: locked, in progress, then at the last rank; a job has levels (R-1562).</summary>
    public static bool IsRanked(CollectibleKind kind) => kind is CollectibleKind.Delivery or CollectibleKind.Tribe or CollectibleKind.Job;

    public static StandingCatalog Build(IEnumerable<StandingRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var all = rows.Where(r => r.Id != 0 && r.Last > 0 && !string.IsNullOrWhiteSpace(r.Name)).DistinctBy(r => r.Id).ToList();
        return new StandingCatalog(
            [.. all.Select((r, i) => new RawCollectible(r.Id, r.Name!.Trim(), r.Icon, i + 1))],
            new SourceMetadata(all.ToDictionary(r => r.Id, r => (IReadOnlyList<SetSource>)
                [new SetSource(r.Region?.Trim() ?? string.Empty, r.Place?.Zone?.Trim() ?? string.Empty) { Place = r.Place, Facts = new SourceFacts { Place = r.Place?.Zone?.Trim(), Expansion = r.ExpansionName, Level = r.Level } }])),
            all.Where(r => r.Expansion is >= 0).ToDictionary(r => r.Id, r => Expansions.Patch(r.Expansion!.Value)),
            [FacetBuilder.Region([.. all.Select(r => (r.Id, r.Region, r.Expansion))])],
            all.ToDictionary(r => r.Id));
    }

    /// <summary>R-1545: only zeros is what the game has before it knows.</summary>
    public static bool IsRead(IReadOnlyDictionary<int, Standing> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        return read.Values.Any(s => s.Rank != 0 || s.Points != 0);
    }

    /// <summary>R-1544: null when it says nothing.</summary>
    public static int? RankOf(StandingRow row, Standing? standing)
    {
        ArgumentNullException.ThrowIfNull(row);
        return standing is { Rank: >= 0 } known ? Math.Min(known.Rank, row.Last) : null;
    }

    /// <summary>R-1540: null at the last rank, before the first one, and when nothing is known.</summary>
    public static (int Points, int Required)? Next(StandingRow row, Standing? standing)
        => RankOf(row, standing) is { } rank && rank > 0 && rank < row.Last && row.Ranks.FirstOrDefault(r => r.Rank == rank) is { Required: > 0 } at
            ? (Math.Clamp(standing!.Points, 0, at.Required), at.Required) : null;

    /// <summary>R-1541: the lines at their last rank, and those begun.</summary>
    public static (IReadOnlySet<uint> Done, IReadOnlySet<uint> Begun) States(StandingCatalog catalog, IReadOnlyDictionary<int, Standing> read)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(read);
        var ranks = catalog.Details.Values.Select(r => (r.Id, r.Last, Rank: RankOf(r, read.GetValueOrDefault(r.Index)) ?? 0)).ToList();
        return (ranks.Where(r => r.Rank >= r.Last).Select(r => r.Id).ToHashSet(), ranks.Where(r => r.Rank > 0 && r.Rank < r.Last).Select(r => r.Id).ToHashSet());
    }

    /// <summary>R-1540: "3 / 5 · 120 / 780", null when nothing is known.</summary>
    public static string? Note(StandingRow row, Standing? standing)
        => RankOf(row, standing) is not { } rank ? null : Next(row, standing) is { } next ? $"{rank} / {row.Last}{Joint}{next.Points} / {next.Required}" : $"{rank} / {row.Last}";

    /// <summary>R-1543: what stays at the top.</summary>
    /// <param name="questState">The state of a quest, null when unknown or not followed.</param>
    public static IReadOnlyList<QuestInfoRow> Fixed(StandingRow row, Standing? standing, Func<uint, QuestState?> questState, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(questState);
        string T(Text text) => Loc.Get(language, text);
        var known = RankOf(row, standing);
        var lines = new List<QuestInfoRow>();
        if (known is { } rank)
        {
            var name = row.Ranks.FirstOrDefault(r => r.Rank == rank)?.Name?.Trim();
            lines.Add(new QuestInfoRow(T(Text.VoyageRank), string.IsNullOrEmpty(name) ? $"{rank} / {row.Last}" : $"{name} ({rank} / {row.Last})") { Met = rank >= row.Last ? true : null });
        }

        if (Next(row, standing) is { } next)
        {
            lines.Add(new QuestInfoRow(T(Text.ColumnProgress), $"{QuestInfo.Number(next.Points, language)} / {QuestInfo.Number(next.Required, language)}"));
        }

        if (row.Weekly > 0 && known > 0)
        {
            lines.Add(new QuestInfoRow(T(Text.StandingWeekly), $"{Math.Clamp(standing!.Used, 0, row.Weekly)} / {row.Weekly}"));
        }

        if (row.Level > 0)
        {
            lines.Add(new QuestInfoRow(T(Text.InfoLevel), QuestInfo.Number(row.Level, language)));
        }

        if (row.Unlock is { } quest)
        {
            lines.Add(new QuestInfoRow(T(Text.AreaUnlock), quest.Name) { Quest = quest.Id, Icon = quest.Icon, State = questState(quest.Id) });
        }

        if (row.Currency is { Item: not 0 } currency)
        {
            lines.Add(new QuestInfoRow(T(Text.StandingCurrency), currency.Name) { Icon = currency.Icon, ItemId = currency.Item, Inside = new InfoTarget(InfoKind.Item, currency.Item) }); // R-1551
        }

        if (row.Place is { Zone: { Length: > 0 } zone })
        {
            lines.Add(new QuestInfoRow(T(Text.InfoPlace), zone) { Place = row.Place });
        }

        return lines;
    }

    /// <summary>R-1543: the ranks, then who it is.</summary>
    /// <param name="item">The name and the icon of a reward, null for an unknown one.</param>
    public static IReadOnlyList<QuestInfoRow> Rows(StandingRow row, Standing? standing, Func<uint, (string Name, uint Icon)?> item, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(item);
        var rank = RankOf(row, standing);
        var next = Next(row, standing);
        IReadOnlyList<(QuestInfoRow, IReadOnlyList<InfoCell>)> lines =
        [
            .. row.Ranks.Where(r => r.Rank > 0).OrderBy(r => r.Rank).Select(r =>
            {
                var before = row.Ranks.FirstOrDefault(b => b.Rank == r.Rank - 1);
                var name = NameOf(row, r.Rank);
                var needs = before is not { Required: > 0 } ? string.Empty
                    : next is { } now && rank == before.Rank ? $"{QuestInfo.Number(now.Points, language)} / {QuestInfo.Number(now.Required, language)}" : QuestInfo.Number(before.Required, language);
                IReadOnlyList<PriceTag> gifts = [.. (before?.Rewards ?? []).Where(g => g.Item != 0 && g.Count > 0).Select(g => (Gift: g, Known: item(g.Item))).Where(g => g.Known is not null)
                    .Select(g => new PriceTag(g.Gift.Item, g.Known!.Value.Name, g.Known.Value.Icon, $"x{g.Gift.Count}"))];
                return (new QuestInfoRow(string.Empty, name) { Tint = rank >= r.Rank ? RowStatus.Owned : null }, (IReadOnlyList<InfoCell>)[new InfoCell(name), new InfoCell(needs), new InfoCell(string.Empty) { Tags = gifts }]);
            }),
        ];
        return Areas.Sections(row.Name?.Trim() ?? string.Empty,
        [
            (string.Empty, InfoTable.Section(string.Empty, [new(Text.VoyageRank, 0f, true), new(Text.StandingNeeds, 0.4f), new(Text.InfoRewards, 0.65f)], lines, language)),
            (Loc.Get(language, Text.TabNpcs), row.Npc == 0 ? [] : [new QuestInfoRow(string.Empty, row.Name!.Trim()) { Inside = new InfoTarget(InfoKind.Merchant, row.Npc) }]),
        ]);
    }

    /// <summary>R-1552: those of the story, then the daily ones.</summary>
    public static IReadOnlyList<QuestInfoRow> Quests(StandingRow row, Func<uint, QuestState?> questState, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(questState);
        IReadOnlyList<QuestInfoRow> Part(Text title, bool daily)
        {
            var quests = row.Quests.Where(q => q.Daily == daily).DistinctBy(q => q.Quest.Id).OrderBy(q => q.Rank).ToList(); // stable
            return quests.Count == 0 ? [] : InfoTable.Section(
                Loc.Get(language, title),
                [new(Text.OriginQuest, 0f, true), new(Text.VoyageRank, 0.7f)],
                [.. quests.Select(q => (new QuestInfoRow(string.Empty, q.Quest.Name) { Quest = q.Quest.Id, Icon = q.Quest.Icon, State = questState(q.Quest.Id) },
                    (IReadOnlyList<InfoCell>)[new InfoCell(q.Quest.Name, q.Quest.Icon), new InfoCell(NameOf(row, q.Rank))]))],
                language);
        }

        return [new QuestInfoRow(row.Name?.Trim() ?? string.Empty) { IsHeader = true }, .. Part(Text.TabQuests, false), .. Part(Text.StandingDaily, true)];
    }

    /// <summary>"2 - Recognized", empty before the first one.</summary>
    private static string NameOf(StandingRow row, int rank)
        => rank <= 0 ? string.Empty : row.Ranks.FirstOrDefault(r => r.Rank == rank)?.Name?.Trim() is { Length: > 0 } name ? $"{rank} - {name}" : $"{rank}";

    public static IReadOnlyList<QuestInfoRow> Spots(StandingRow row, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        return SpotMap.Rows(string.Empty, [new MapSpot(row.Place, row.Name?.Trim() ?? string.Empty, SpotMap.Person) { Inside = row.Npc == 0 ? null : new InfoTarget(InfoKind.Merchant, row.Npc) }], language);
    }
}

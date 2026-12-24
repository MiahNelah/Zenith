using System.Globalization;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1415: a monster to slay. <see cref="Monster"/>: its BNpcName row; <see cref="Place"/>: its zone and where in it.</summary>
public sealed record LogTarget(uint Monster, string Name, uint Icon, int Count, string? Zone = null, string? Place = null);

/// <summary>R-1415: a page. <see cref="Log"/>: the number of its log in the game; <see cref="Position"/>: from 0 in the log.</summary>
public sealed record LogPage(uint Id, string? Name, int Log, int Position, string? Owner, bool Company, IReadOnlyList<LogTarget> Targets)
{
    public int Rank => Position / HuntingLogs.PagesOfRank;

    public int Slot => Position % HuntingLogs.PagesOfRank;
}

/// <summary>R-1416: where a log is: its rank from 0, and what was slain for each page of this rank.</summary>
public sealed record LogProgress(int Rank, IReadOnlyList<IReadOnlyList<int>> Slain);

public sealed record LogCatalog(IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets, IReadOnlyDictionary<uint, LogPage> Details);

/// <summary>Spec F149: the hunting logs of the classes and of the grand companies.</summary>
public static class HuntingLogs
{
    public const int PagesOfRank = 10;
    public const string RankFacet = "log.rank";

    /// <summary>One more than the last rank: the log is over.</summary>
    private const int MostRanks = 5;

    public static LogCatalog Build(IEnumerable<LogPage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        var all = pages.Where(p => p.Id != 0 && p.Targets.Count > 0 && !string.IsNullOrWhiteSpace(p.Name)).DistinctBy(p => p.Id).OrderBy(p => p.Id).ToList();
        var owners = all.Select(p => p.Owner?.Trim() ?? string.Empty).Distinct(StringComparer.Ordinal).ToList();
        string Where(LogPage page) => string.Join(", ", page.Targets.Select(t => t.Zone?.Trim()).Where(z => !string.IsNullOrEmpty(z)).Distinct(StringComparer.Ordinal));
        return new LogCatalog(
            [.. all.Select((p, i) => new RawCollectible(p.Id, p.Name!.Trim(), p.Targets[0].Icon, i + 1))],
            new SourceMetadata(all.ToDictionary(p => p.Id, p => (IReadOnlyList<SetSource>)[new SetSource(p.Owner?.Trim() ?? string.Empty, Where(p))])),
            all.ToDictionary(p => p.Id, _ => Expansions.Patch(0)),
            [
                FacetBuilder.Job(all.ToDictionary(p => p.Id, p => (IReadOnlyList<string>)[p.Owner?.Trim() ?? string.Empty]), owners),
                FacetBuilder.Numbers(RankFacet, Text.VoyageRank, all.Select(p => (p.Id, (uint)p.Rank + 1))) with { Shown = true },
            ],
            all.ToDictionary(p => p.Id));
    }

    /// <summary>R-1416: null when not known.</summary>
    public static int? Slain(LogPage page, int target, LogProgress? progress)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (progress is not { Rank: >= 0 and <= MostRanks } || page.Targets.ElementAtOrDefault(target) is not { } wanted)
        {
            return null;
        }

        return progress.Rank > page.Rank ? wanted.Count
            : progress.Rank < page.Rank ? 0
            : Math.Clamp(progress.Slain.ElementAtOrDefault(page.Slot)?.ElementAtOrDefault(target) ?? 0, 0, wanted.Count);
    }

    /// <summary>R-1416: the pages whose targets all have their count.</summary>
    public static IReadOnlySet<uint> Done(LogCatalog catalog, IReadOnlyDictionary<int, LogProgress> progress)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(progress);
        return catalog.Details.Values.Where(p => p.Targets.Index().All(t => Slain(p, t.Index, progress.GetValueOrDefault(p.Log)) >= t.Item.Count)).Select(p => p.Id).ToHashSet();
    }

    /// <summary>R-1417: what stays at the top.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(LogPage page, Language language)
    {
        ArgumentNullException.ThrowIfNull(page);
        var rank = new QuestInfoRow(Loc.Get(language, Text.VoyageRank), (page.Rank + 1).ToString(CultureInfo.InvariantCulture));
        return string.IsNullOrWhiteSpace(page.Owner) ? [rank] : [new QuestInfoRow(Loc.Get(language, page.Company ? Text.InfoCompany : Text.ColumnClass), page.Owner.Trim()), rank];
    }

    /// <summary>R-1417.</summary>
    /// <param name="done">What the cache keeps of the page, null without character.</param>
    public static IReadOnlyList<QuestInfoRow> Rows(LogPage page, LogProgress? progress, bool? done, Language language)
    {
        ArgumentNullException.ThrowIfNull(page);
        return
        [
            new QuestInfoRow(page.Name?.Trim() ?? string.Empty) { IsHeader = true },
            .. InfoTable.Section(
                string.Empty,
                [new(Text.TabMonsters, 0f, true), new(Text.HuntSlain, 0.6f), new(Text.InfoPlace, 1.6f)],
                [.. page.Targets.Select((t, i) => (new QuestInfoRow(string.Empty, NameOf(t)) { Icon = t.Icon, Inside = new InfoTarget(InfoKind.Monster, t.Monster), Tint = Held(page, i, progress, done) >= t.Count ? RowStatus.Owned : null },
                    (IReadOnlyList<InfoCell>)[new InfoCell(NameOf(t), t.Icon), new InfoCell(Held(page, i, progress, done) is { } slain ? $"{slain} / {t.Count}" : $"x{t.Count}"), new InfoCell(string.Join(" - ", new[] { t.Zone, t.Place }.Where(p => !string.IsNullOrWhiteSpace(p))))]))],
                language),
        ];
    }

    /// <summary>R-1417: the known places of the monsters, in the zone that is asked for when it is told.</summary>
    public static IReadOnlyList<QuestInfoRow> Spots(LogPage page, LogProgress? progress, bool? done, Func<uint, IReadOnlyList<MonsterZone>> zonesOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(zonesOf);
        return SpotMap.Rows(
            string.Empty,
            page.Targets.SelectMany((t, i) =>
            {
                var known = zonesOf(t.Monster);
                var asked = known.Where(z => t.Zone is { } zone && zone.Split(", ").Contains(z.Name)).SelectMany(z => z.Places).ToList();
                return (asked.Count > 0 ? asked : known.SelectMany(z => z.Places)).Select(p => new MapSpot(p, NameOf(t), Held(page, i, progress, done) >= t.Count ? SpotMap.Done : SpotMap.Monster) { Inside = new InfoTarget(InfoKind.Monster, t.Monster) });
            }),
            language);
    }

    private static int? Held(LogPage page, int target, LogProgress? progress, bool? done) => done == true ? page.Targets[target].Count : done is null ? null : Slain(page, target, progress);

    private static string NameOf(LogTarget target) => Names.Capitalize(target.Name.Trim()) ?? string.Empty;
}

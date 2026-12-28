using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>R-1860: the log of a class or of a company. <see cref="Rank"/>: the one to hunt for, from 1, the last one when all is done.</summary>
/// <param name="Known">False when the log is not followed or not read.</param>
/// <param name="Foreign">The log of a company that is not the character's.</param>
/// <param name="Counts">The pages of the rank, then all of them.</param>
/// <param name="Left">The monsters of the rank that are left, in the order of its pages.</param>
/// <param name="Zones">Where they are.</param>
/// <param name="Next">The page to open: the first one that is not done, else the first one.</param>
public sealed record LogCard(
    uint Owner, bool Company, string Title, bool Known, bool Foreign, int Rank, int Ranks, IReadOnlyList<SideCount> Counts, IReadOnlyList<LootItem> Left, IReadOnlyList<string> Zones, uint Next)
{
    public (int Done, int Total) Progress => Known ? (Counts[^1].Owned, Counts[^1].Total) : default;

    public bool Done => Known && Counts[^1].Done;

    public int More => Math.Max(0, Left.Count - EventCards.MostLoot);
}

/// <summary>Spec F196.</summary>
public static class LogCards
{
    /// <summary>The ClassJob or GrandCompany row of a page (R-1415).</summary>
    public static uint OwnerOf(LogPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        const uint OfClass = 10000;
        const uint OfCompany = 1000000;
        return page.Id / (page.Company ? OfCompany : OfClass);
    }

    /// <param name="progress">Null when it was not read.</param>
    /// <param name="done">What the cache keeps of a page, null when it is not followed.</param>
    /// <param name="company">The character's, 0 for none.</param>
    public static IReadOnlyList<LogCard> Build(LogCatalog catalog, Func<LogPage, LogProgress?> progress, Func<LogPage, bool?> done, uint company, Language language)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(done);
        return [.. catalog.Rows.Select(r => catalog.Details[r.Id]).GroupBy(p => (p.Company, Owner: OwnerOf(p))).Select(g => Card([.. g.OrderBy(p => p.Position)]))];

        LogCard Card(List<LogPage> pages)
        {
            var first = pages[0];
            var known = pages.TrueForAll(p => done(p) is not null);
            bool IsDone(LogPage page) => done(page) == true;
            var next = pages.Find(p => !IsDone(p));
            var rank = (next ?? pages[^1]).Rank;
            var here = pages.Where(p => p.Rank == rank).ToList();
            var left = here.Where(p => !IsDone(p)).SelectMany(p => p.Targets.Select((t, i) => (Page: p, Target: t, Slain: HuntingLogs.Held(p, i, progress(p), done(p))))).Where(t => t.Slain is null || t.Slain < t.Target.Count).ToList();
            return new LogCard(
                OwnerOf(first),
                first.Company,
                first.Owner?.Trim() ?? string.Empty,
                known,
                first.Company && OwnerOf(first) != company,
                rank + 1,
                pages.Max(p => p.Rank) + 1,
                known ? [new SideCount($"{Loc.Get(language, Text.VoyageRank)} {rank + 1}", here.Count(IsDone), here.Count), new SideCount(Loc.Get(language, Text.LogPages), pages.Count(IsDone), pages.Count)] : [],
                [.. left.Select(t => Monster(t.Page, t.Target, t.Slain))],
                [.. left.Select(t => t.Target.Zone?.Trim() ?? string.Empty).Where(z => z.Length > 0).SelectMany(z => z.Split(", ")).Distinct(StringComparer.Ordinal)],
                (next ?? first).Id);
        }
    }

    private static LootItem Monster(LogPage page, LogTarget target, int? slain)
    {
        var name = HuntingLogs.NameOf(target);
        return new LootItem(target.Monster, name, target.Icon, false, slain is null ? null : new QuestState(RowStatus.Missing, string.Empty, new WishLink(nameof(CollectibleKind.HuntingLog), 0, null) { Item = page.Id }))
        {
            Kind = InfoKind.Monster,
            Hint = string.Join('\n', new[] { slain is null ? $"{name} x{target.Count}" : $"{name} : {slain} / {target.Count}", target.Zone, target.Place }.Where(t => !string.IsNullOrWhiteSpace(t))),
        };
    }

    /// <summary>R-1861: the logs of the other companies are never in progress; all of them when nothing is known.</summary>
    public static IReadOnlyList<LogCard> Filter(IReadOnlyList<LogCard> cards, StandingFilter filter)
    {
        ArgumentNullException.ThrowIfNull(cards);
        return filter == StandingFilter.All || cards.All(c => !c.Known) ? cards : [.. cards.Where(c => filter == StandingFilter.Finished ? c.Done : !c.Done && !c.Foreign)];
    }
}

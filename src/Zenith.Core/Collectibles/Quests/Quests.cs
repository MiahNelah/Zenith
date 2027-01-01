using System.Globalization;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

/// <summary>R-560: a Quest row. <see cref="Section"/>, <see cref="Category"/> and <see cref="Genre"/> are its places in the journal.</summary>
public sealed record QuestRow(uint Id, string? Name, uint Icon, int Sort, int Level, int? Expansion)
{
    public IReadOnlyList<uint> Previous { get; init; } = [];

    /// <summary>One of <see cref="Previous"/> is enough.</summary>
    public bool AnyPrevious { get; init; }

    /// <summary>Quests that forbid this one once completed.</summary>
    public IReadOnlyList<uint> Locks { get; init; } = [];

    public uint Section { get; init; }

    /// <summary>English name, the filter by source; null: not in the journal.</summary>
    public string? SectionKey { get; init; }

    public string? SectionName { get; init; }

    public uint Category { get; init; }

    public string? CategoryName { get; init; }

    public uint Genre { get; init; }

    public string? GenreName { get; init; }

    public string? Region { get; init; }

    /// <summary>Classes and jobs that can take it, empty for any.</summary>
    public IReadOnlyList<uint> Jobs { get; init; } = [];

    public IReadOnlyList<string> JobNames { get; init; } = [];

    public uint Company { get; init; }

    public string? CompanyName { get; init; }

    public IReadOnlyList<uint> Instances { get; init; } = [];

    public IReadOnlyList<string> InstanceNames { get; init; } = [];

    /// <summary>R-2511.</summary>
    public IReadOnlyList<QuestGate> Gates { get; init; } = [];

    /// <summary>R-2515: one of <see cref="Previous"/> that only has to be at this step, 0 for none.</summary>
    public (uint Quest, int Step) Begun { get; init; }

    /// <summary>R-563: what is asked of it is in <see cref="Gates"/>.</summary>
    public string? Reputation { get; init; }

    public bool Repeatable { get; init; }

    public bool Event { get; init; }

    /// <summary>R-1161: the last day of its event, null when it is not known.</summary>
    public DateOnly? LastDay { get; init; }

    /// <summary>R-1450: no longer in the game.</summary>
    public bool Retired { get; init; }

    /// <summary>R-583: a blue quest.</summary>
    public bool Unlocks { get; init; }

    public bool Listed => !string.IsNullOrWhiteSpace(SectionKey) && Category != 0;
}

/// <summary>R-583, in display order.</summary>
public enum QuestType
{
    Main,
    Chronicles,
    Unlock,
    Side,
    Tribal,
    Job,
    Company,
    Event,
}

/// <summary>R-562: what the character has done; <see cref="LevelOf"/>: best level among some jobs (all when empty).</summary>
public sealed record QuestProgress(Func<uint, bool> Done, Func<IReadOnlyList<uint>, int> LevelOf, uint Company, Func<uint, bool> InstanceDone)
{
    /// <summary>R-2511.</summary>
    public Func<QuestGate, GateState> Gate { get; init; } = _ => default;

    /// <summary>R-2515: whether a quest is at this step, or further.</summary>
    public Func<uint, int, bool> Begun { get; init; } = (_, _) => false;
}

public sealed record QuestCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets, QuestGraph Graph)
{
    /// <summary>The quests as the game has them, before R-580; the character's states are about these.</summary>
    public required QuestGraph Raw { get; init; }

    /// <summary>R-592: names of the sources that are not the game's.</summary>
    public IReadOnlyDictionary<string, string> SourceNames { get; init; } = new Dictionary<string, string>();

    /// <summary>R-612: the line that shows a quest, null when none does.</summary>
    public RawCollectible? LineOf(uint quest) => (lines ??= LinesByQuest()).GetValueOrDefault(quest);

    private Dictionary<uint, RawCollectible>? lines; // asked for every visible line

    private Dictionary<uint, RawCollectible> LinesByQuest()
    {
        var result = new Dictionary<uint, RawCollectible>();
        foreach (var row in Rows)
        {
            foreach (var quest in Of(row.Id))
            {
                result.TryAdd(quest, row);
            }
        }

        return result;
    }

    /// <summary>R-600: the sources that have a group of their own.</summary>
    public IReadOnlyDictionary<string, SourcePlace> SourcePlaces { get; init; } = new Dictionary<string, SourcePlace>();

    /// <summary>R-580: the game's quests behind each line.</summary>
    public required IReadOnlyDictionary<uint, IReadOnlyList<uint>> Variants { get; init; }

    public bool Done(uint id, Func<uint, bool> done) => Of(id).Any(done);

    /// <summary>R-625: the game's quest to describe for a line.</summary>
    public uint VariantFor(uint id, Func<uint, bool>? done, uint company)
    {
        var variants = Of(id);
        return done is not null && variants.Any(done) ? variants.First(done)
            : company != 0 && variants.FirstOrDefault(v => Raw.Rows.TryGetValue(v, out var q) && q.Company == company) is var own and not 0 ? own
            : variants.Count > 0 ? variants[0] : id;
    }

    /// <summary>R-582.</summary>
    public bool Possible(uint id, Func<uint, bool> done)
        => Of(id).Any(v => Raw.Rows.TryGetValue(v, out var q) && (done(v) || (!q.Retired && !q.Locks.Any(done))));

    /// <summary>R-1451: the event of all its versions is over.</summary>
    public bool Gone(uint id, DateOnly today) => Of(id) is { Count: > 0 } all && all.All(v => Raw.Rows.TryGetValue(v, out var q) && q.Event && q.LastDay < today);

    /// <summary>R-564, R-580, R-582. <paramref name="company"/>: the character's, 0 when unknown.</summary>
    public bool Counted(uint id, Func<uint, bool>? done, uint company = 0)
        => Of(id).Any(v => Quests.Counted(Raw, v, done) && (company == 0 || done is null || done(v) || Raw.Rows[v].Company is 0 || Raw.Rows[v].Company == company));

    /// <summary>R-562, R-580.</summary>
    public HashSet<uint> Available(QuestProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var raw = Quests.Available(Raw, progress);
        return Variants.Where(v => v.Value.Any(raw.Contains) && !v.Value.Any(progress.Done)).Select(v => v.Key).ToHashSet();
    }

    private IReadOnlyList<uint> Of(uint id) => Variants.GetValueOrDefault(id) ?? [];
}

/// <summary>R-565: one line of the chain window.</summary>
public sealed record ChainRow(uint Id, uint Icon, string Name, string Detail, string Tooltip, RowStatus Status, string? StatusText, bool Current, bool Last)
{
    /// <summary>R-933.</summary>
    public bool Masked { get; init; }
}

/// <summary>R-565: the lines.</summary>
public sealed record ChainView(IReadOnlyList<ChainRow> Rows);

/// <summary>R-567.</summary>
public sealed record QuestNeed(uint Id, string Name, uint Icon, RowStatus Status, string? StatusText);

/// <summary>R-567: the quests asked directly, how many are left in all, and the ordered way to the quest: those done, then those left.</summary>
public sealed record QuestNeeds(IReadOnlyList<QuestNeed> Direct, bool OneIsEnough = false, int Remaining = 0, IReadOnlyList<QuestNeed>? Way = null, bool Possible = true)
{
    public IReadOnlyList<QuestNeed> Way { get; init; } = Way ?? [];

    public static readonly QuestNeeds None = new([]);
}

/// <summary>Every named quest and its links (R-561).</summary>
public sealed class QuestGraph
{
    private readonly Dictionary<uint, QuestRow> rows;
    private readonly Dictionary<uint, IReadOnlyList<uint>> before; // R-1470: asked thousands of times
    private readonly Dictionary<uint, List<uint>> followers = [];
    private readonly Dictionary<uint, int> depth = [];
    private readonly Dictionary<uint, int> height = [];

    public QuestGraph(IEnumerable<QuestRow> quests)
    {
        rows = quests.Where(q => q.Id != 0 && !string.IsNullOrWhiteSpace(q.Name)).DistinctBy(q => q.Id).ToDictionary(q => q.Id);
        before = rows.Values.ToDictionary(q => q.Id, Known);
        foreach (var quest in rows.Values)
        {
            foreach (var previous in Previous(quest))
            {
                if (!followers.TryGetValue(previous, out var list))
                {
                    followers[previous] = list = [];
                }

                list.Add(quest.Id);
            }
        }

        // Longest way from the start (depth) and to an end (height), level by level: no recursion on chains of 900 quests.
        // A quest in a loop, or after one, keeps 0.
        var waiting = rows.Values.ToDictionary(q => q.Id, q => Previous(q).Count);
        var order = new List<uint>(rows.Count);
        order.AddRange(waiting.Where(w => w.Value == 0).Select(w => w.Key));
        for (var i = 0; i < order.Count; i++)
        {
            foreach (var next in Next(order[i]))
            {
                depth[next] = Math.Max(depth.GetValueOrDefault(next), depth.GetValueOrDefault(order[i]) + 1);
                if (--waiting[next] == 0)
                {
                    order.Add(next);
                }
            }
        }

        for (var i = order.Count - 1; i >= 0; i--)
        {
            height[order[i]] = Next(order[i]).Select(n => height.GetValueOrDefault(n) + 1).DefaultIfEmpty(0).Max();
        }
    }

    public IReadOnlyDictionary<uint, QuestRow> Rows => rows;

    /// <summary>The known quests required before this one.</summary>
    public IReadOnlyList<uint> Previous(QuestRow quest) => rows.TryGetValue(quest.Id, out var own) && ReferenceEquals(own, quest) ? before[quest.Id] : Known(quest);

    private IReadOnlyList<uint> Known(QuestRow quest) => quest.Previous.Count == 0 ? [] : [.. quest.Previous.Where(p => p != quest.Id && rows.ContainsKey(p)).Distinct()];

    public IReadOnlyList<uint> Next(uint id) => followers.GetValueOrDefault(id) ?? [];

    public int Depth(uint id) => depth.GetValueOrDefault(id);

    /// <summary>R-566: the previous quest of the same story: same genre, category or section, else the latest one.</summary>
    public uint? MainPrevious(uint id, Func<uint, bool> done, Func<uint, bool>? possible = null)
        => rows.TryGetValue(id, out var quest)
            ? Previous(quest).Select(p => rows[p])
                .OrderByDescending(p => quest.AnyPrevious && done(p.Id))
                .ThenByDescending(p => possible?.Invoke(p.Id) != false) // R-582
                .ThenByDescending(p => Near(p, quest)).ThenByDescending(p => Depth(p.Id)).ThenBy(p => p.Id)
                .Select(p => (uint?)p.Id).FirstOrDefault()
            : null;

    /// <summary>R-566: the next quest of the same story, else the one that leads furthest.</summary>
    public uint? MainNext(uint id, Func<uint, bool>? possible = null)
        => rows.TryGetValue(id, out var quest)
            ? Next(id).Select(n => rows[n])
                .OrderByDescending(n => possible?.Invoke(n.Id) != false).ThenByDescending(n => Near(n, quest)).ThenByDescending(n => height.GetValueOrDefault(n.Id)).ThenBy(n => n.Sort).ThenBy(n => n.Id)
                .Select(n => (uint?)n.Id).FirstOrDefault()
            : null;

    /// <summary>What still blocks a quest directly (R-561).</summary>
    public IReadOnlyList<uint> Needs(QuestRow quest, Func<uint, bool> done, Func<uint, bool>? possible = null)
    {
        var previous = Previous(quest);
        return !quest.AnyPrevious ? [.. previous.Where(p => !done(p) && !rows[p].Retired)] // R-1450
            : previous.Count == 0 || previous.Any(done) ? []
            : [MainPrevious(quest.Id, done, possible)!.Value];
    }

    /// <summary>R-567: every quest to do before this one, in order.</summary>
    public IReadOnlyList<uint> Remaining(uint id, Func<uint, bool> done, Func<uint, bool>? possible = null)
    {
        if (!rows.TryGetValue(id, out var target) || done(id))
        {
            return [];
        }

        var found = new HashSet<uint>();
        var todo = new Stack<uint>(Needs(target, done, possible));
        while (todo.TryPop(out var quest))
        {
            if (quest != id && found.Add(quest))
            {
                foreach (var need in Needs(rows[quest], done, possible))
                {
                    todo.Push(need);
                }
            }
        }

        return [.. found.OrderBy(Depth).ThenBy(q => rows[q].Sort).ThenBy(q => q)];
    }

    private static int Near(QuestRow a, QuestRow b)
        => a.Genre != 0 && a.Genre == b.Genre ? 3 : a.Category != 0 && a.Category == b.Category ? 2 : a.SectionKey is not null && a.SectionKey == b.SectionKey ? 1 : 0;
}

/// <summary>Spec F52.</summary>
public static class Quests
{
    public const string JournalFacet = "journal";

    /// <summary>R-565: lines of the chain window.</summary>
    public const int Window = 5;

    public static QuestCatalog Build(IEnumerable<QuestRow> quests, IReadOnlyList<string> jobOrder, Language language, Func<int, string>? expansionName = null)
    {
        ArgumentNullException.ThrowIfNull(quests);
        var (graph, raw, variants) = QuestVariants.Merge(quests);
        var journalled = graph.Rows.Values.Where(q => q.Listed).ToList();
        var listed = journalled.Where(q => !IsDaily(q)) // R-1800
            .OrderBy(q => q.Section).ThenBy(q => q.Category).ThenBy(q => q.Genre).ThenBy(q => q.Sort).ThenBy(q => q.Id).ToList();
        var journal = new Facet(JournalFacet, Text.GroupJournal,
            [.. listed.DistinctBy(q => q.Category).Select(q => new FacetOption(Key(q.Category), JournalLabel(q)))],
            listed.ToDictionary(q => q.Id, q => (IReadOnlyList<string>)[Key(q.Category)])) { GroupOnly = true };
        return new QuestCatalog(
            [.. listed.Select((q, i) => new RawCollectible(q.Id, q.Name, q.Icon, i + 1, Description: Conditions(q, language)))],
            new SourceMetadata(listed.ToDictionary(q => q.Id, q => (IReadOnlyList<SetSource>)[new SetSource(SourceOf(q), Place(q, language))
            {
                LastDay = q.LastDay,
                Facts = new SourceFacts { Type = TypeName(q, language, null), Expansion = q.Expansion is { } expansion ? expansionName?.Invoke(expansion) : null, Place = q.GenreName?.Trim(), Level = q.Level },
            }])),
            journalled.Where(q => q.Expansion is >= 0).ToDictionary(q => q.Id, /* R-1800: the daily ones too, for the spoilers */ q => Expansions.Patch(q.Expansion!.Value)),
            [
                journal,
                TypeFacet(listed, language, expansionName),
                FacetBuilder.Region([.. listed.Select(q => (q.Id, q.Region, q.Expansion))]),
                Weapons.LevelFacetOf([.. listed.Select(q => (q.Id, q.Level))]),
                FacetBuilder.Job(listed.ToDictionary(q => q.Id, q => q.JobNames), jobOrder),
            ],
            graph) { Raw = raw, Variants = variants, SourceNames = SourceNamesOf(listed, language, expansionName), SourcePlaces = SourcePlacesOf(listed, language, expansionName) };
    }

    /// <summary>R-562: the quests that can be taken now.</summary>
    public static HashSet<uint> Available(QuestGraph graph, QuestProgress progress)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(progress);
        return graph.Rows.Values
            .Where(q => q is { Event: false, Retired: false } && !progress.Done(q.Id) && !q.Locks.Any(progress.Done)
                        && graph.Needs(q, progress.Done).All(n => n == q.Begun.Quest && progress.Begun(n, q.Begun.Step)) // R-2515
                        && (q.Company == 0 || q.Company == progress.Company)
                        && q.Instances.All(progress.InstanceDone)
                        && (q.Level <= 1 || progress.LevelOf(q.Jobs) >= q.Level)
                        && q.Gates.All(g => progress.Gate(g).Met != false)) // R-2511
            .Select(q => q.Id).ToHashSet();
    }

    /// <summary>R-564: part of the progress; neither events nor repeatable quests, nor what a choice made impossible.</summary>
    public static bool Counted(QuestGraph graph, uint id, Func<uint, bool>? done)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return graph.Rows.TryGetValue(id, out var q) && !q.Event && !q.Repeatable && (done?.Invoke(id) == true || (!q.Retired && (done is null || !q.Locks.Any(done))));
    }

    /// <summary>R-565: how many lines before and after, sliding at both ends.</summary>
    public static (int Before, int After) Slide(int before, int after)
    {
        const int Half = Window / 2;
        before = Math.Max(0, before);
        after = Math.Max(0, after);
        var shownBefore = Math.Min(before, Math.Max(Half, Window - 1 - after));
        return (shownBefore, Math.Min(after, Window - 1 - shownBefore));
    }

    /// <summary>R-567. <paramref name="done"/>: null without character.</summary>
    public static QuestNeeds Needs(QuestGraph graph, uint id, Func<uint, bool>? done, Func<uint, bool>? available, Language language, Func<uint, bool>? possible = null, Func<uint, bool>? gone = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (!graph.Rows.TryGetValue(id, out var quest))
        {
            return QuestNeeds.None;
        }

        QuestNeed Of(uint q)
        {
            var status = StatusOf(q, done, available);
            return new QuestNeed(q, Title(graph.Rows[q]), graph.Rows[q].Icon, status, DisplayRows.StatusLabel(CollectibleKind.Quest, status, gone?.Invoke(q) == true) is { } text ? Loc.Get(language, text) : null);
        }

        var direct = graph.Previous(quest);
        var reachable = done?.Invoke(id) == true || possible?.Invoke(id) != false;
        IReadOnlyList<uint> remaining = done is null || !reachable ? [] : graph.Remaining(id, done, possible);
        return new QuestNeeds([.. direct.Select(Of)], quest.AnyPrevious && direct.Count > 1, remaining.Count, done is null || !reachable ? [] : [.. direct.Where(done).OrderBy(graph.Depth).ThenBy(q => graph.Rows[q].Sort).ThenBy(q => q).Concat(remaining).Select(Of)], reachable);
    }

    private static RowStatus StatusOf(uint id, Func<uint, bool>? done, Func<uint, bool>? available)
        => done is null ? RowStatus.Unknown : done(id) ? RowStatus.Owned : available?.Invoke(id) == true ? RowStatus.Available : RowStatus.Missing;

    /// <summary>R-565, R-566; null for an unknown quest. <paramref name="done"/>: null without character.</summary>
    public static ChainView? Chain(QuestGraph graph, uint id, Func<uint, bool>? done, Func<uint, bool>? available, Language language, Func<uint, bool>? possible = null, Func<uint, bool>? gone = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (!graph.Rows.ContainsKey(id))
        {
            return null;
        }

        var isDone = done ?? (_ => false);
        var seen = new HashSet<uint> { id };
        List<uint> Follow(Func<uint, uint?> step)
        {
            var found = new List<uint>();
            for (var at = step(id); at is { } quest && found.Count < Window - 1 && seen.Add(quest); at = step(quest))
            {
                found.Add(quest);
            }

            return found;
        }

        var before = Follow(q => graph.MainPrevious(q, isDone, possible));
        var after = Follow(q => graph.MainNext(q, possible));
        var (shownBefore, shownAfter) = Slide(before.Count, after.Count);
        List<uint> line = [.. before.Take(shownBefore).Reverse(), id, .. after.Take(shownAfter)];
        var rows = line.Select((quest, i) => Row(graph, graph.Rows[quest], i > 0 ? line[i - 1] : 0, i + 1 < line.Count ? line[i + 1] : 0, done, available, quest == id, language, gone)).ToList();
        return new ChainView(rows);
    }

    private static ChainRow Row(QuestGraph graph, QuestRow q, uint previous, uint next, Func<uint, bool>? done, Func<uint, bool>? available, bool current, Language language, Func<uint, bool>? gone)
    {
        const int MaxNames = 8;
        string Names(IReadOnlyList<uint> ids)
            => string.Join("\n", ids.Take(MaxNames).Select(i => "  " + Title(graph.Rows[i]))) + (ids.Count > MaxNames ? "\n  …" : string.Empty);

        List<uint> otherBefore = [.. graph.Previous(q).Where(p => p != previous)];
        List<uint> otherAfter = [.. graph.Next(q.Id).Where(n => n != next)];
        var details = new List<string> { Place(q, language) };
        var tooltip = new List<string>();
        if (otherBefore.Count > 0)
        {
            var label = Loc.Format(language, q.AnyPrevious ? Text.ChainOtherBeforeAny : Text.ChainOtherBefore, otherBefore.Count);
            details.Add(label);
            tooltip.Add($"{label}\n{Names(otherBefore)}");
        }

        if (otherAfter.Count > 0)
        {
            var label = Loc.Format(language, Text.ChainOtherAfter, otherAfter.Count);
            details.Add(label);
            tooltip.Add($"{label}\n{Names(otherAfter)}");
        }

        if (Conditions(q, language) is { } conditions)
        {
            tooltip.Add(conditions);
        }

        var status = StatusOf(q.Id, done, available);
        return new ChainRow(q.Id, q.Icon, Title(q), string.Join(", ", details.Where(d => d.Length > 0)), string.Join("\n\n", tooltip), status,
            DisplayRows.StatusLabel(CollectibleKind.Quest, status, gone?.Invoke(q.Id) == true) is { } text ? Loc.Get(language, text) : null, current, next == 0);
    }

    /// <summary>R-583.</summary>
    public static QuestType TypeOf(QuestRow q)
    {
        ArgumentNullException.ThrowIfNull(q);
        const uint CompanyCategory = 96;
        const uint EventCategory = 97;
        return q switch
        {
            { Event: true } or { Category: EventCategory } => QuestType.Event,
            { Category: CompanyCategory } => QuestType.Company,
            { Section: 0 or 1 } => QuestType.Main,
            { Section: 2 } => QuestType.Chronicles,
            { Section: 4 or 5 } => QuestType.Tribal,
            { Section: 6 } => QuestType.Job,
            { Unlocks: true } => QuestType.Unlock,
            _ => QuestType.Side,
        };
    }

    /// <summary>R-1800: a daily quest of an allied society: nothing to follow, only the sheet of its people lists it.</summary>
    public static bool IsDaily(QuestRow q)
    {
        ArgumentNullException.ThrowIfNull(q);
        return q.Repeatable && TypeOf(q) == QuestType.Tribal;
    }

    /// <summary>R-592: the main scenario and the allied societies go by expansion; the keys sort in that order.</summary>
    private static string TypeKey(QuestRow q)
        => TypeOf(q) is var type && type is QuestType.Main or QuestType.Tribal && q.Expansion is { } expansion
            ? $"{type} {expansion.ToString("00", CultureInfo.InvariantCulture)}"
            : TypeOf(q).ToString();

    private static string SourceOf(QuestRow q) => TypeOf(q) switch
    {
        QuestType.Event => SourceCategories.Event,
        QuestType.Main or QuestType.Tribal => $"Quest {TypeKey(q)}",
        _ => q.SectionKey!,
    };

    public static string TypeName(QuestRow q, Language language, Func<int, string>? expansionName)
    {
        var type = TypeOf(q);
        var name = Loc.Get(language, type switch
        {
            QuestType.Main => Text.QuestMain,
            QuestType.Chronicles => Text.QuestChronicles,
            QuestType.Unlock => Text.QuestUnlock,
            QuestType.Tribal => Text.QuestTribal,
            QuestType.Job => Text.QuestJob,
            QuestType.Company => Text.QuestCompany,
            QuestType.Event => Text.QuestEvent,
            _ => Text.QuestSide,
        });
        return type is QuestType.Main or QuestType.Tribal && q.Expansion is { } expansion && expansionName is not null ? $"{name} — {expansionName(expansion)}" : name;
    }

    private static Dictionary<string, string> SourceNamesOf(List<QuestRow> listed, Language language, Func<int, string>? expansionName)
        => listed.Where(q => TypeOf(q) is QuestType.Main or QuestType.Tribal).DistinctBy(SourceOf).ToDictionary(SourceOf, q => TypeName(q, language, expansionName));

    /// <summary>R-600.</summary>
    private static Dictionary<string, SourcePlace> SourcePlacesOf(List<QuestRow> listed, Language language, Func<int, string>? expansionName)
        => listed.Where(q => TypeOf(q) is QuestType.Main or QuestType.Tribal).DistinctBy(SourceOf).ToDictionary(
            SourceOf,
            q =>
            {
                var group = Loc.Get(language, TypeOf(q) == QuestType.Main ? Text.QuestMain : Text.QuestTribal);
                return new SourcePlace(group, q.Expansion is { } expansion && expansionName is not null ? expansionName(expansion) : group, (int)TypeOf(q));
            },
            StringComparer.OrdinalIgnoreCase);

    private static Facet TypeFacet(List<QuestRow> listed, Language language, Func<int, string>? expansionName)
        => new(FacetBuilder.TypeFacet, Text.FacetType,
            [.. listed.DistinctBy(TypeKey).OrderBy(TypeOf).ThenBy(q => q.Expansion ?? int.MaxValue).Select(q => new FacetOption(TypeKey(q), TypeName(q, language, expansionName)))],
            listed.ToDictionary(q => q.Id, q => (IReadOnlyList<string>)[TypeKey(q)]));

    private static string Title(QuestRow q) => Names.Capitalize(q.Name!.Trim())!;

    private static string Key(uint category) => category.ToString(CultureInfo.InvariantCulture);

    private static string JournalLabel(QuestRow q)
        => string.IsNullOrWhiteSpace(q.CategoryName) ? q.SectionName ?? q.SectionKey! : q.CategoryName.Trim();

    private static string Place(QuestRow q, Language language)
        => string.Join(", ", new[] { q.GenreName?.Trim(), q.Level > 0 ? Loc.Format(language, Text.FishLevel, q.Level) : null }.Where(p => !string.IsNullOrEmpty(p)));

    /// <summary>R-563.</summary>
    private static string? Conditions(QuestRow q, Language language)
    {
        var lines = new List<string>();
        if (q.Event)
        {
            lines.Add(Loc.Get(language, Text.QuestEvent));
        }

        if (q.Company != 0 && !string.IsNullOrWhiteSpace(q.CompanyName))
        {
            lines.Add(Loc.Format(language, Text.QuestNeedsCompany, q.CompanyName));
        }

        if (q.InstanceNames.Count > 0)
        {
            lines.Add(Loc.Format(language, Text.QuestNeedsDuty, string.Join(", ", q.InstanceNames)));
        }

        if (!string.IsNullOrWhiteSpace(q.Reputation))
        {
            lines.Add(Loc.Format(language, Text.QuestNeedsReputation, q.Reputation));
        }

        lines.AddRange(q.Gates.Where(g => g.Kind != QuestGateKind.Tribe).Select(g => QuestGates.Told(g, language)).Select(g => $"{g.Label}{(language == Language.French ? " : " : ": ")}{g.Value}")); // R-2513
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }
}

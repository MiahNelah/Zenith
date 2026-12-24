using System.Text.RegularExpressions;

namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec R-580, R-581, R-590, R-591.</summary>
internal static partial class QuestVariants
{
    /// <summary>R-581: a character arrives in one city only.</summary>
    private static readonly uint[] Arrivals = [65575, 65643, 66130];

    /// <returns>The graph of the lines, the graph of the game's quests, the game's quests behind each line.</returns>
    public static (QuestGraph Merged, QuestGraph Raw, IReadOnlyDictionary<uint, IReadOnlyList<uint>> Variants) Merge(IEnumerable<QuestRow> quests)
    {
        var graph = new QuestGraph(quests);
        var groups = graph.Rows.Values
            .GroupBy(q => q.Listed && q.Genre != 0 ? (q.Genre, q.Name!.Trim(), 0u) : (0u, string.Empty, q.Id))
            .SelectMany(g => AreVariants(graph, [.. g]) ? [g.OrderBy(q => q.Sort).ThenBy(q => q.Id).ToList()] : g.Select(q => new List<QuestRow> { q }))
            .GroupBy(g => g.Count == 1 && g[0].Listed && BaseName(g[0]) is { } name ? (name, 0u) : (string.Empty, g[0].Id))
            .SelectMany(g => Exclusive(graph, [.. g.Select(x => x[0])]) ? [g.Select(x => x[0]).OrderBy(q => q.Sort).ThenBy(q => q.Id).ToList()] : g.AsEnumerable()) // R-590
            .ToList();
        var raw = new QuestGraph(WithChoices(graph, [.. groups.Where(g => g.Count > 1).Select(g => g.Select(q => q.Id).ToArray()), .. MutualLocks(graph), Arrivals]));
        var lineOf = groups.SelectMany(g => g.Select(q => (q.Id, Line: g[0].Id))).ToDictionary(q => q.Id, q => q.Line);
        return (new QuestGraph(groups.Select(g => Line(g, lineOf, graph))), raw, groups.ToDictionary(g => g[0].Id, g => (IReadOnlyList<uint>)[.. g.Select(q => q.Id)]));
    }

    /// <summary>R-590: "Name (one of several)" without the parenthesis; null when there is none.</summary>
    private static string? BaseName(QuestRow quest) => LastParenthesis().Match(quest.Name!) is { Success: true } match ? match.Groups[1].Value : null;

    [GeneratedRegex(@"^(.*\S)\s*[(（][^()（）]*[)）]\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex LastParenthesis();

    /// <summary>R-590: each forbids all the others, or belongs to its own Grand Company.</summary>
    private static bool Exclusive(QuestGraph graph, List<QuestRow> same)
        => AreVariants(graph, same)
           && (same.All(q => same.All(o => o.Id == q.Id || q.Locks.Contains(o.Id)))
               || (same.All(q => q.Company != 0) && same.DistinctBy(q => q.Company).Count() == same.Count));

    /// <summary>R-591.</summary>
    private static IEnumerable<uint[]> MutualLocks(QuestGraph graph)
        => graph.Rows.Values.Where(q => q.Locks.Count > 0)
            .Select(q => q.Locks.Where(l => l != q.Id && graph.Rows.TryGetValue(l, out var other) && other.Locks.Contains(q.Id)).Append(q.Id).Distinct().Order().ToArray())
            .Where(c => c.Length > 1)
            .DistinctBy(c => string.Join(',', c));

    /// <summary>Quests of the same name that need one another are the parts of a story.</summary>
    private static bool AreVariants(QuestGraph graph, List<QuestRow> same)
    {
        if (same.Count < 2)
        {
            return false;
        }

        var ids = same.Select(q => q.Id).ToHashSet();
        return !same.Any(q => Ancestors(graph, q).Any(ids.Contains));
    }

    private static HashSet<uint> Ancestors(QuestGraph graph, QuestRow quest)
    {
        var found = new HashSet<uint>();
        var todo = new Stack<uint>(graph.Previous(quest));
        while (todo.TryPop(out var id))
        {
            if (found.Add(id))
            {
                foreach (var previous in graph.Previous(graph.Rows[id]))
                {
                    todo.Push(previous);
                }
            }
        }

        return found;
    }

    /// <summary>R-581: what cannot be done without one choice is locked by the others.</summary>
    private static List<QuestRow> WithChoices(QuestGraph graph, IReadOnlyList<uint[]> choices)
    {
        var locks = new Dictionary<uint, HashSet<uint>>();
        var ways = new Ways(graph);
        var all = ways.Without(0);
        foreach (var choice in choices)
        {
            var known = choice.Where(graph.Rows.ContainsKey).ToList();
            foreach (var one in known.Where(_ => known.Count > 1))
            {
                var left = ways.Without(one);
                for (var i = 0; i < left.Length; i++)
                {
                    if (!all[i] || left[i])
                    {
                        continue;
                    }

                    var id = ways.Ids[i];
                    if (!locks.TryGetValue(id, out var others))
                    {
                        locks[id] = others = [];
                    }

                    others.UnionWith(known.Where(k => k != one));
                }
            }
        }

        return [.. graph.Rows.Values.Select(q => locks.TryGetValue(q.Id, out var more) ? q with { Locks = [.. q.Locks.Union(more)] } : q)];
    }

    /// <summary>What can be done, in time, without one quest. Asked for every choice: by index, without a set for each (R-1470).</summary>
    private sealed class Ways
    {
        private readonly int[] missing;
        private readonly int[][] next;

        public Ways(QuestGraph graph)
        {
            Ids = [.. graph.Rows.Keys];
            var index = Ids.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
            next = [.. Ids.Select(id => graph.Next(id).Select(n => index[n]).ToArray())];
            missing = [.. Ids.Select(id => graph.Rows[id] is { AnyPrevious: true } any ? Math.Min(1, graph.Previous(any).Count) : graph.Previous(graph.Rows[id]).Count)];
        }

        public uint[] Ids { get; }

        public bool[] Without(uint quest)
        {
            var waiting = (int[])missing.Clone();
            var found = new bool[Ids.Length];
            var todo = new Queue<int>(Enumerable.Range(0, Ids.Length).Where(i => missing[i] == 0));
            while (todo.TryDequeue(out var at))
            {
                if (Ids[at] == quest || found[at])
                {
                    continue;
                }

                found[at] = true;
                foreach (var after in next[at])
                {
                    if (--waiting[after] == 0)
                    {
                        todo.Enqueue(after);
                    }
                }
            }

            return found;
        }
    }

    private static QuestRow Line(List<QuestRow> variants, Dictionary<uint, uint> lineOf, QuestGraph graph)
    {
        var first = variants[0];
        var needs = variants.Select(q => graph.Previous(q).Select(p => lineOf[p]).Distinct().ToList()).ToList();
        if (variants.Count == 1)
        {
            return first with { Previous = needs[0] };
        }

        bool Same<T>(Func<QuestRow, T> of) => variants.All(q => EqualityComparer<T>.Default.Equals(of(q), of(first)));
        first = first with
        {
            Name = Same(q => q.Name!.Trim()) ? first.Name : BaseName(first) ?? first.Name,
            JobNames = [.. variants.SelectMany(q => q.JobNames).Distinct()],
            Locks = [],
            GenreName = Same(q => q.Genre) ? first.GenreName : Same(q => q.Category) ? first.CategoryName : null,
            Region = Same(q => q.Region) ? first.Region : null,
            Company = Same(q => q.Company) ? first.Company : 0,
            CompanyName = Same(q => q.Company) ? first.CompanyName : null,
        };
        if (needs.Any(n => n.Count == 0))
        {
            return first with { Previous = [], AnyPrevious = false };
        }

        List<uint> shared = [.. needs.Aggregate((IEnumerable<uint>)needs[0], (a, b) => a.Intersect(b))];
        return shared.Count > 0 && variants.All(q => !q.AnyPrevious)
            ? first with { Previous = shared, AnyPrevious = false }
            : first with { Previous = [.. needs.SelectMany(n => n).Distinct()], AnyPrevious = true };
    }
}

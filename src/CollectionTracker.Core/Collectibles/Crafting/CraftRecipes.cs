using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Collectibles;

/// <summary>A crafting recipe: result item and ingredient items.</summary>
public sealed record CraftRecipe(uint ResultItem, IReadOnlyList<uint> Ingredients);

/// <summary>Spec R-150: faded copy recipes of each orchestrion roll.</summary>
public static class CraftRecipes
{
    /// <param name="collectibleOf">Unlock item → collectible id (orchestrion roll item → Orchestrion row).</param>
    /// <param name="precursors">Precursor items (faded copies).</param>
    public static IReadOnlyDictionary<uint, IReadOnlyList<IReadOnlyList<uint>>> PrecursorRecipes(
        IEnumerable<CraftRecipe> recipes, IReadOnlyDictionary<uint, uint> collectibleOf, IReadOnlySet<uint> precursors)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(collectibleOf);
        ArgumentNullException.ThrowIfNull(precursors);

        var result = new SortedDictionary<uint, List<IReadOnlyList<uint>>>();
        foreach (var recipe in recipes)
        {
            if (!collectibleOf.TryGetValue(recipe.ResultItem, out var target))
            {
                continue;
            }

            uint[] needed = [.. recipe.Ingredients.Where(precursors.Contains).Distinct().Order()];
            if (needed.Length > 0)
            {
                result.TryAdd(target, []);
                result[target].Add(needed);
            }
        }

        return result.ToDictionary(kv => kv.Key, kv => Normalize(kv.Value));
    }

    /// <summary>R-1201: how much of what a coffer gives is obtained; what is not followed does not count, null when nothing is.</summary>
    public static (int Owned, int Total)? Opened(IEnumerable<QuestState?> contents)
    {
        ArgumentNullException.ThrowIfNull(contents);
        var known = contents.OfType<QuestState>().Where(s => s.Status != RowStatus.Unknown).ToList();
        return known.Count == 0 ? null : (known.Count(s => s.Status == RowStatus.Owned), known.Count);
    }

    /// <summary>R-1201: yellow once something is obtained.</summary>
    public static RowStatus StatusOf((int Owned, int Total) opened)
        => opened.Owned >= opened.Total ? RowStatus.Owned : opened.Owned > 0 ? RowStatus.Available : RowStatus.Missing;

    /// <summary>R-1364: everything that is followed is obtained, and something is followed.</summary>
    public static bool IsWhole((int Owned, int Total)? opened) => opened is { Total: > 0 } known && known.Owned >= known.Total;

    /// <summary>Spec R-155: ingredients of the family of unlock items that no recipe can produce (faded copies).</summary>
    /// <param name="collectibleOf">Unlock item → collectible id.</param>
    /// <param name="sameFamily">Whether an item is in the unlock items' category.</param>
    public static IReadOnlySet<uint> FindPrecursors(
        IReadOnlyCollection<CraftRecipe> recipes, IReadOnlyDictionary<uint, uint> collectibleOf, Func<uint, bool> sameFamily)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(collectibleOf);
        ArgumentNullException.ThrowIfNull(sameFamily);

        var craftable = recipes.Select(r => r.ResultItem).ToHashSet();
        return recipes
            .Where(r => collectibleOf.ContainsKey(r.ResultItem))
            .SelectMany(r => r.Ingredients)
            .Where(id => id != 0 && !collectibleOf.ContainsKey(id) && !craftable.Contains(id) && sameFamily(id))
            .ToHashSet();
    }

    /// <summary>R-1050: the lines that each precursor helps to make.</summary>
    public static IReadOnlyDictionary<uint, IReadOnlyList<uint>> MadeFrom(IEnumerable<Collectible> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return lines.SelectMany(l => l.RecipeList.SelectMany(r => r).Distinct().Select(item => (Item: item, Line: l.Id)))
            .GroupBy(p => p.Item, p => p.Line).ToDictionary(g => g.Key, g => (IReadOnlyList<uint>)[.. g]);
    }

    /// <summary>R-1050: the state of a precursor from those of what it makes, null without any.</summary>
    public static QuestState? StateOf(IEnumerable<QuestState?> made)
    {
        ArgumentNullException.ThrowIfNull(made);
        var known = made.OfType<QuestState>().OrderBy(s => s.Status == RowStatus.Unknown).ToList(); // R-1127: what is not followed says nothing
        return known.Find(s => s.Status is not (RowStatus.Owned or RowStatus.Unknown)) ?? known.FirstOrDefault();
    }

    /// <summary>Spec R-151: sorted ids, no 0, no empty or duplicate recipe, lexicographic order.</summary>
    internal static IReadOnlyList<IReadOnlyList<uint>> Normalize(IEnumerable<IReadOnlyList<uint>> recipes)
        => [.. recipes
            .Select(r => (IReadOnlyList<uint>)[.. r.Where(id => id != 0).Distinct().Order()])
            .Where(r => r.Count > 0)
            .DistinctBy(r => string.Join(',', r))
            .Order(Lexicographic.Instance)];

    private sealed class Lexicographic : IComparer<IReadOnlyList<uint>>
    {
        public static Lexicographic Instance { get; } = new();

        public int Compare(IReadOnlyList<uint>? x, IReadOnlyList<uint>? y)
        {
            x ??= [];
            y ??= [];
            for (var i = 0; i < Math.Min(x.Count, y.Count); i++)
            {
                var c = x[i].CompareTo(y[i]);
                if (c != 0)
                {
                    return c;
                }
            }

            return x.Count.CompareTo(y.Count);
        }
    }
}

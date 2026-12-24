using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Outfits;

/// <summary>A set with everything the list view needs.</summary>
public sealed record SetEntry(SetProgress Progress, SetGender Gender, IReadOnlyList<SetSource> Sources, bool Excluded = false)
{
    public OutfitSet Set => Progress.Set;

    /// <summary>R-1114.</summary>
    public GlobalFilter Filters { get; init; }

    /// <summary>R-1123.</summary>
    public TrackingRule Rules { get; init; }

    /// <summary>R-1121: counts in the progress.</summary>
    public bool Followed => Rules == TrackingRule.None;

    /// <summary>Without state to show.</summary>
    internal bool Stateless => !Followed || Progress.Completion == CompletionState.NotApplicable;
}

public enum SetSortOrder : byte
{
    SetId,
    Name,
    Progress,

    /// <summary>R-1013.</summary>
    State,

    /// <summary>R-1014: how many pieces, owned or not.</summary>
    Pieces,
}

public sealed record SetQuery(
    string? Text = null,
    IReadOnlySet<CompletionState>? States = null,
    GenderFilter Gender = GenderFilter.Any,
    IReadOnlySet<string>? IncludeCategories = null,
    IReadOnlySet<string>? ExcludeCategories = null,
    SetSortOrder Sort = SetSortOrder.SetId,
    bool Descending = false)
{
    public static SetQuery Neutral { get; } = new();

    /// <summary>F153.</summary>
    public OtherNames Others { get; init; } = OtherNames.None;
}

/// <summary>Spec F8.</summary>
public static class SetQueryEngine
{
    public static IReadOnlyList<SetEntry> Apply(IEnumerable<SetEntry> entries, SetQuery query, Gender? character)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(query);

        var text = TextSearch.Clean(query.Text);
        var states = query.States is { Count: > 0 } s ? s : null;
        var categories = new CategoryFilter(query.IncludeCategories, query.ExcludeCategories);

        var filtered = entries.Where(e =>
            !e.Excluded                                                                                  // R-232
            && (states is null || (e.Followed && states.Contains(e.Progress.Completion)))                     // R-72, R-1121
            && GenderRules.Matches(e.Gender, query.Gender, character)                                    // R-54
            && categories.Matches(e.Sources)                                                             // R-73, R-74
            && (TextSearch.Contains(e.Set.Name, text) || e.Set.Pieces.Any(p => TextSearch.Contains(p.Name, text)) // R-70, R-71
                || query.Others.HasItem(e.Set.SetId, text) || e.Set.Pieces.Any(p => query.Others.HasItem(p.ItemId, text)))); // R-1440

        return Sort(filtered, query.Sort, query.Descending);
    }

    private static List<SetEntry> Sort(IEnumerable<SetEntry> entries, SetSortOrder sort, bool descending)
    {
        var direction = descending ? -1 : 1;
        var list = entries.ToList();
        list.Sort((a, b) =>
        {
            if (sort == SetSortOrder.State && a.Stateless != b.Stateless)
            {
                return a.Stateless ? 1 : -1; // R-1013: last both ways
            }

            var primary = sort switch
            {
                SetSortOrder.Name => TextSearch.NameComparer.Compare(a.Set.Name, b.Set.Name),
                SetSortOrder.Progress => a.Progress.Ratio.CompareTo(b.Progress.Ratio),
                SetSortOrder.Pieces => Size(a).CompareTo(Size(b)),
                SetSortOrder.State => b.Progress.Completion.CompareTo(a.Progress.Completion), // the most advanced first
                _ => a.Set.SetId.CompareTo(b.Set.SetId),
            };
            return primary != 0 ? primary * direction : a.Set.SetId.CompareTo(b.Set.SetId); // R-75 ties by id
        });
        return list;
    }

    /// <summary>R-1014: as shown, R-376.</summary>
    private static int Size(SetEntry entry) => entry.Progress.Total + entry.Progress.Pieces.Count(p => p.Counting == PieceCounting.ExcludedArmoire);
}

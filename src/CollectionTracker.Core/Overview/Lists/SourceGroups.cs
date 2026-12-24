namespace CollectionTracker.Core.Overview;

/// <summary>Where a source goes: its group, its name inside it, the order of the group.</summary>
public sealed record SourcePlace(string Group, string Label, int Order);

/// <summary>A line of the sources: one source, or a group and all its sources.</summary>
public sealed record SourceLine(string Label, IReadOnlyList<string> Categories, bool IsGroup)
{
    /// <summary>The group it belongs to, null outside the groups.</summary>
    public string? Group { get; init; }
}

/// <summary>Spec R-600, R-601.</summary>
public static class SourceGroups
{
    /// <summary>The sources without a place first, then the groups.</summary>
    public static IReadOnlyList<SourceLine> Lines(IReadOnlyList<string> categories, IReadOnlyDictionary<string, SourcePlace> places, Func<string, string> label)
    {
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(label);
        return [.. categories
            .Where(c => !places.ContainsKey(c)).Select(c => new SourceLine(label(c), [c], false)),
            .. categories
            .Where(places.ContainsKey).Select(c => (Category: c, Place: places[c]))
            .GroupBy(x => (x.Place.Order, x.Place.Group))
            .OrderBy(g => g.Key.Order)
            .SelectMany(g => g.Select(x => new SourceLine(x.Place.Label, [x.Category], false) { Group = g.Key.Group })
                .Prepend(new SourceLine(g.Key.Group, [.. g.Select(x => x.Category)], true) { Group = g.Key.Group }))];
    }

    /// <summary>R-603: without the sources of the folded groups.</summary>
    public static IReadOnlyList<SourceLine> Visible(IReadOnlyList<SourceLine> lines, IReadOnlySet<string> open)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(open);
        return [.. lines.Where(l => l.IsGroup || l.Group is not { } group || open.Contains(group))];
    }

    /// <summary>The common choice; null when they differ.</summary>
    public static FilterChoice? Choice(IReadOnlyList<CategoryRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows.Select(FilterChoices.Of).Distinct().Take(2).ToList() is [var only] ? only : null;
    }

    /// <summary>What to change so that every source has <paramref name="choice"/>.</summary>
    public static IReadOnlyList<(string Category, bool Include, bool On)> Changes(IReadOnlyList<CategoryRow> rows, FilterChoice choice)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var changed = rows.Where(r => FilterChoices.Of(r) != choice);
        return choice != FilterChoice.Any
            ? [.. changed.Select(r => (r.Category, choice == FilterChoice.Include, true))]
            : [.. changed.SelectMany(r => new[] { (r.Category, true, r.Included), (r.Category, false, r.Excluded) }.Where(c => c.Item3).Select(c => (c.Category, c.Item2, false)))];
    }
}

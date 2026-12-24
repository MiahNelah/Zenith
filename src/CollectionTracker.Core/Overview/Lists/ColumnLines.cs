namespace CollectionTracker.Core.Overview;

/// <summary>R-981: a line of the choice of columns, a title or one of them.</summary>
public sealed record ColumnLine<T>(string? Title, T? Item)
    where T : class;

public static class ColumnLines
{
    public static IReadOnlyList<ColumnLine<T>> Of<T>(IReadOnlyList<T> columns, IReadOnlyList<T> stats, string title)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(stats);
        return [.. Block(columns), .. columns.Count > 0 && stats.Count > 0 ? [new ColumnLine<T>(title, null)] : (ColumnLine<T>[])[], .. Block(stats)];
    }

    private static IEnumerable<ColumnLine<T>> Block<T>(IReadOnlyList<T> all)
        where T : class
        => all.Select(o => new ColumnLine<T>(null, o));
}

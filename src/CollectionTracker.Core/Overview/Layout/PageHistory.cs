namespace CollectionTracker.Core.Overview;

/// <summary>R-1141: the pages shown before the current one, whatever their window.</summary>
public sealed class PageHistory<T>
    where T : class
{
    private readonly Stack<T> before = new();

    public T? Current { get; private set; }

    public bool CanGoBack => before.Count > 0;

    /// <summary>Opened from a list: the way back starts again.</summary>
    public void Restart(T page)
    {
        before.Clear();
        Current = page;
    }

    /// <summary>Opened from another page; the same page again changes nothing.</summary>
    public void Follow(T page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (Current is { } last && !last.Equals(page))
        {
            before.Push(last);
        }

        Current = page;
    }

    /// <summary>null when there is nothing before.</summary>
    public T? Back() => before.TryPop(out var page) ? Current = page : null;

    /// <summary>Nothing is shown any more.</summary>
    public void Clear()
    {
        before.Clear();
        Current = null;
    }
}

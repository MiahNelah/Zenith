namespace CollectionTracker.Core.Overview;

/// <summary>Spec F48.</summary>
public static class TabOrder
{
    /// <summary>R-521, I-520.</summary>
    public static IReadOnlyList<string> Apply(IReadOnlyList<string>? saved, IReadOnlyList<string> tabs)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        var order = (saved ?? []).Where(id => tabs.Contains(id, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
        for (var i = 0; i < tabs.Count; i++)
        {
            if (!order.Contains(tabs[i], StringComparer.Ordinal))
            {
                order.Insert(i == 0 ? 0 : order.IndexOf(tabs[i - 1]) + 1, tabs[i]); // the previous one is always there by now
            }
        }

        return order;
    }

    /// <summary>R-724: the tabs of the second group after the others, each group in its order.</summary>
    public static IReadOnlyList<string> Grouped(IReadOnlyList<string> order, Func<string, bool> second)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(second);
        return [.. order.OrderBy(second)]; // stable
    }

    /// <summary>R-522: one place up (-1) or down (+1); unchanged at the ends.</summary>
    public static IReadOnlyList<string> Move(IReadOnlyList<string> order, int index, int step)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (step is not (1 or -1) || index < 0 || index >= order.Count || index + step < 0 || index + step >= order.Count)
        {
            return order;
        }

        var moved = order.ToList();
        (moved[index], moved[index + step]) = (moved[index + step], moved[index]);
        return moved;
    }
}

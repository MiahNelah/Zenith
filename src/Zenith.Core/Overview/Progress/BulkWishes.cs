using Zenith.Core.Collectibles;

namespace Zenith.Core.Overview;

/// <summary>R-1790: something missing that can be wished. <see cref="Group"/>: the section that names its type; <see cref="Section"/>: that of the wish.</summary>
public sealed record MissingWish(string Group, string Section, uint Id);

/// <summary>R-1790: what a page lacks of one type, or of all of them when <see cref="Group"/> is null. <see cref="Left"/>: how many are not wished yet.</summary>
public sealed record WishGroup(string? Group, IReadOnlyList<MissingWish> Missing, int Left)
{
    /// <summary>R-1791: everything is wished, the action takes it back.</summary>
    public bool Removes => Left == 0;

    /// <summary>What the action changes.</summary>
    public int Count => Removes ? Missing.Count : Left;
}

/// <summary>Spec F189: the wishes for all that a page lacks.</summary>
public static class BulkWishes
{
    /// <summary>In the order of the tabs, all of them first when there are several.</summary>
    public static IReadOnlyList<WishGroup> Groups(IEnumerable<MissingWish> missing, Func<string, uint, bool> wished)
    {
        ArgumentNullException.ThrowIfNull(missing);
        ArgumentNullException.ThrowIfNull(wished);
        WishGroup Of(string? name, IReadOnlyList<MissingWish> some) => new(name, some, some.Count(m => !wished(m.Section, m.Id)));
        var all = missing.Where(m => m.Id != 0).DistinctBy(m => (m.Section, m.Id)).ToList();
        var order = Sections.DefaultOrder.ToList();
        var groups = all.GroupBy(m => m.Group, StringComparer.Ordinal).OrderBy(g => order.IndexOf(g.Key) is var at and >= 0 ? at : int.MaxValue).Select(g => Of(g.Key, [.. g])).ToList();
        return groups.Count > 1 ? [Of(null, all), .. groups] : groups;
    }

    /// <summary>R-1791.</summary>
    public static void Apply(ISet<string> list, WishGroup group)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(group);
        foreach (var key in group.Missing.Select(m => Wishlist.Key(m.Section, m.Id)))
        {
            _ = group.Removes ? list.Remove(key) : list.Add(key);
        }
    }

    /// <summary>R-1792: the tabs whose lines give things; the others that have a state are collections themselves.</summary>
    public static bool Gives(CollectibleKind kind) => Duties.IsDuty(kind) || kind is CollectibleKind.Tribe or CollectibleKind.Delivery or CollectibleKind.Fate or CollectibleKind.Event or CollectibleKind.Quest;
}

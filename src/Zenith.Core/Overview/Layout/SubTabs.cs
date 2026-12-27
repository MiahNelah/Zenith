using Zenith.Core.Collectibles;

namespace Zenith.Core.Overview;

/// <summary>A tab of the side bar and those under it, which it does not show itself.</summary>
public sealed record TabGroup(IReadOnlyList<string> Members)
{
    public string Leader => Members[0];
}

/// <summary>Spec F120, R-1250: the tabs under another one.</summary>
public static class SubTabs
{
    public static IReadOnlyList<TabGroup> Groups { get; } =
    [
        Group(CollectibleKind.Instance, CollectibleKind.Dungeon, CollectibleKind.Trial, CollectibleKind.Raid), // R-1570
        Group(CollectibleKind.Fish, CollectibleKind.Tackle),
        Group(CollectibleKind.Orchestrion, CollectibleKind.FadedRoll),
        Group([.. Areas.Kinds]),
        Group([.. MiscItems.Furnishings]),
        Group(CollectibleKind.Misc, CollectibleKind.OtherMisc, CollectibleKind.Currency, CollectibleKind.Coffer, CollectibleKind.TreasureMap),
    ];

    /// <summary>null for a tab that is alone.</summary>
    public static TabGroup? GroupOf(string? section) => Groups.FirstOrDefault(g => g.Members.Contains(section, StringComparer.Ordinal));

    /// <summary>The tab it is under, itself for the others.</summary>
    public static string LeaderOf(string section) => GroupOf(section)?.Leader ?? section;

    /// <summary>The tabs that are under no other.</summary>
    public static IReadOnlyList<string> Leaders(IEnumerable<string> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        return [.. order.Where(s => LeaderOf(s) == s)];
    }

    /// <summary>R-1250, R-1261: the side bar, each tab followed by those under it, but for the folded ones.</summary>
    /// <param name="folded">The tabs whose own are not shown.</param>
    public static IReadOnlyList<(string Section, bool Under)> Tree(IEnumerable<string> order, IReadOnlySet<string>? folded = null)
        => [.. Leaders(order).SelectMany(s => (GroupOf(s) is { } group && folded?.Contains(s) != true ? group.Members : [s]).Select(m => (m, m != s)))];

    /// <summary>R-1261: the entry of a tab, the one above when it is folded.</summary>
    public static string EntryOf(string section, IReadOnlySet<string> folded)
    {
        ArgumentNullException.ThrowIfNull(folded);
        return LeaderOf(section) is var leader && folded.Contains(leader) ? leader : section;
    }

    private static TabGroup Group(params CollectibleKind[] kinds) => new([.. kinds.Select(k => k.ToString())]);
}

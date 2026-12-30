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
        Group(CollectibleKind.Instance, CollectibleKind.Dungeon, CollectibleKind.VariantDungeon, CollectibleKind.DeepDungeon, CollectibleKind.TreasureDungeon, CollectibleKind.Trial, CollectibleKind.Raid, CollectibleKind.AllianceRaid), // R-1570, R-1740, R-1780
        Group(CollectibleKind.Fish, CollectibleKind.Tackle),
        Group(CollectibleKind.Orchestrion, CollectibleKind.FadedRoll),
        Group(CollectibleKind.PortraitFrame, CollectibleKind.PortraitKit), // R-1632
        Group([.. Areas.Kinds]),
        Group([.. MiscItems.Furnishings, CollectibleKind.Gardening, CollectibleKind.Vessel]), // R-2200
        Group(CollectibleKind.Misc, CollectibleKind.OtherMisc, CollectibleKind.Currency),
    ];

    /// <summary>null for a tab that is alone.</summary>
    public static TabGroup? GroupOf(string? section) => Groups.FirstOrDefault(g => g.Members.Contains(section, StringComparer.Ordinal));

    /// <summary>The tab it is under, itself for the others.</summary>
    public static string LeaderOf(string section) => GroupOf(section)?.Leader ?? section;

    /// <summary>R-1261: the entry of a tab, the one above when it is folded.</summary>
    public static string EntryOf(string section, IReadOnlySet<string> folded)
    {
        ArgumentNullException.ThrowIfNull(folded);
        return LeaderOf(section) is var leader && (folded.Contains(leader) || SideContents.Replaced(section)) ? leader : section;
    }

    /// <summary>R-1646: the page that shows a tab: the cards for one they replace.</summary>
    public static string PageOf(string section) => SideContents.Replaced(section) ? LeaderOf(section) : section;

    /// <summary>R-1590: the entries of the side bar whose whole content is obtained; a folded one also answers for those it hides.</summary>
    /// <param name="sections">The followed tabs, with their progress.</param>
    public static IReadOnlySet<string> Finished(IEnumerable<SectionProgress> sections, IReadOnlySet<string> folded)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(folded);
        return sections.Where(s => s.Progress.Total > 0).GroupBy(s => EntryOf(s.Section, folded), StringComparer.Ordinal)
            .Where(g => g.All(s => s.Known && s.Progress.Owned >= s.Progress.Total)).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
    }

    private static TabGroup Group(params CollectibleKind[] kinds) => new([.. kinds.Select(k => k.ToString())]);
}

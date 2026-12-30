using Zenith.Core.Collectibles;

namespace Zenith.Core.Overview;

/// <summary>Spec F239: the tabs and the families the player hides. Only what the window lists changes, not what is followed.</summary>
public static class TabVisibility
{
    /// <summary>R-2283: neither the tab, nor its family, nor the tab it is under (R-1925) is hidden.</summary>
    /// <param name="hidden">Tabs and families; anything else is ignored.</param>
    public static bool Shows(IReadOnlySet<string> hidden, string section)
    {
        ArgumentNullException.ThrowIfNull(hidden);
        var page = SubTabs.PageOf(section); // R-1646
        return !hidden.Contains(page)
            && (page != Sections.Of(CollectibleKind.SideContent) || SideContents.All.Any(s => !hidden.Contains(SideContents.IdOf(s.Id)))) // R-2286
            && (TabFamilies.Of(page) is not { } family || (!hidden.Contains(family.Id) && (family.OneGroup || !hidden.Contains(SubTabs.LeaderOf(page)))));
    }

    /// <summary>R-2286: a card of the side contents, by its id.</summary>
    public static bool ShowsCard(IReadOnlySet<string> hidden, string card)
    {
        ArgumentNullException.ThrowIfNull(hidden);
        return !hidden.Contains(card) && Shows(hidden, Sections.Of(CollectibleKind.SideContent));
    }

    /// <summary>R-2284: the tabs to list, in the same order; the one displayed is there even when it is hidden, with the one it is under.</summary>
    public static IReadOnlyList<string> Listed(IReadOnlySet<string> hidden, IEnumerable<string> tabs, string? current)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        var above = TabFamilies.Of(current) is { OneGroup: false } ? SubTabs.LeaderOf(current!) : current;
        return [.. tabs.Where(t => t == current || t == above || Shows(hidden, t))];
    }
}

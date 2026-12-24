namespace CollectionTracker.Core.Overview;

/// <summary>R-890, R-913: a category of the filters window or of the settings of a tab, in the order shown.</summary>
public enum OptionPage
{
    Filters,
    Properties,
    Sources,
    General,
    Columns,
}

/// <summary>Spec R-890 to R-892: the categories of the filters window.</summary>
public static class OptionPages
{
    /// <param name="plain">R-442: a window with only filters or settings.</param>
    public static IReadOnlyList<OptionPage> Of(bool plain, int sources, int properties)
        => plain ? [OptionPage.Filters] : [OptionPage.Filters, .. properties > 0 ? [OptionPage.Properties] : (OptionPage[])[], .. sources > 0 ? [OptionPage.Sources] : (OptionPage[])[]];

    /// <summary>R-913: the categories of the settings of a tab.</summary>
    public static IReadOnlyList<OptionPage> Settings(int columns, bool tracking = false) => [.. tracking ? [OptionPage.General] : (OptionPage[])[], .. columns > 0 ? [OptionPage.Columns] : (OptionPage[])[]];

    /// <summary>R-891: the one asked for, or the first.</summary>
    public static OptionPage Shown(IReadOnlyList<OptionPage> pages, OptionPage? asked) => asked is { } page && pages.Contains(page) ? page : pages[0];

    /// <summary>R-892: the highest of these pages.</summary>
    public static float Height(IReadOnlyList<OptionPage> pages, Func<OptionPage, float> heightOf) => pages.Max(heightOf);
}

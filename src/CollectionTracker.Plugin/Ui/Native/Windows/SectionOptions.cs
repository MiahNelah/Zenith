using System.Numerics;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace CollectionTracker.Ui.Native;

/// <summary>
/// What the filters window of a section edits (R-311): filters, sort, outfit settings (outfits only), general
/// settings, sources. Everything but the native-only expansion filter is shared with the ImGui window and saved.
/// </summary>
internal sealed record SectionOptions(
    string Title,
    IReadOnlyList<Choice> Filters,
    Choice Sort,
    Func<bool> GetDescending,
    Action<bool> SetDescending,
    IReadOnlyList<Toggle> Toggles,
    string TogglesTitle,
    IReadOnlyList<Choice> General,
    Func<IReadOnlyList<string>> Categories,
    Func<IReadOnlySet<string>> Included,
    Func<IReadOnlySet<string>> Excluded,
    Action<string, bool, bool> SetCategory,
    Func<int> FilterVersion)
{
    /// <summary>R-382: removes every filter of the section (the toolbar's reset), null for no button.</summary>
    public Action? Reset { get; init; }

    /// <summary>R-512: sources to leave room for, when their number may change while the window is open.</summary>
    public int CategoryRoom { get; init; }

    /// <summary>R-600: groups of sources, on one scrolling column; null for a plain list.</summary>
    public IReadOnlyDictionary<string, SourcePlace>? SourcePlaces { get; init; }

    /// <summary>R-890: in a category of their own.</summary>
    public IReadOnlyList<PropertyChoice> Properties { get; init; } = [];

    /// <summary>R-910: of the window, null for the filters.</summary>
    public string? Caption { get; init; }

    /// <summary>R-924.</summary>
    public IReadOnlyList<Toggle> Tracking { get; init; } = [];

    /// <summary>R-910: a box per column.</summary>
    public IReadOnlyList<Toggle> Columns { get; init; } = [];

    /// <summary>R-981: a box per statistic, after <see cref="Columns"/>.</summary>
    public IReadOnlyList<Toggle> Stats { get; init; } = [];

    /// <summary>R-912.</summary>
    public Action? DefaultColumns { get; init; }

    /// <summary>R-442: only the filters, without sort nor sources.</summary>
    public bool FiltersOnly { get; init; }

    /// <summary>R-442: a window with only <paramref name="filters"/>.</summary>
    public static SectionOptions Plain(string title, IReadOnlyList<Choice> filters) => new(
        title,
        filters,
        new Choice(string.Empty, () => [], () => 0, _ => { }),
        () => false,
        _ => { },
        [],
        string.Empty,
        [],
        () => [],
        () => new HashSet<string>(),
        () => new HashSet<string>(),
        (_, _, _) => { },
        () => 0) { FiltersOnly = true };

    /// <summary>R-311: a collectible section; <paramref name="filters"/> come from its page (state, expansion).</summary>
    public static SectionOptions Of(CollectibleTab tab, IReadOnlyList<Choice> filters, Choice sort, IReadOnlyList<Toggle> toggles, string togglesTitle)
        => new(
            tab.Title,
            filters,
            sort,
            () => tab.Descending,
            v => tab.Descending = v,
            toggles, // R-342: card levels
            togglesTitle,
            [], // R-336: "1.0 content" is in the settings page
            () => tab.ShownView.Categories, // R-512
            () => tab.IncludedCategories,
            () => tab.ExcludedCategories,
            tab.SetCategory,
            () => tab.FilterVersion) { CategoryRoom = tab.CategoryRoom, SourcePlaces = tab.SourcePlaces };

    /// <summary>R-311: the outfit section.</summary>
    public static SectionOptions Of(OutfitView outfits, IReadOnlyList<Choice> filters)
    {
        var sorts = Enum.GetValues<SetSortOrder>().Where(s => HeadingSorts.Effective(s, outfits.Follows) == s).ToArray(); // R-1014
        return new SectionOptions(
            OutfitView.Title,
            filters,
            new Choice(L.T(Text.SortBy), () => [.. sorts.Select(Labels.Of)], () => Math.Max(0, Array.IndexOf(sorts, outfits.Sort)), i => outfits.Sort = sorts[i]),
            () => outfits.Descending,
            v => outfits.Descending = v,
            [], // R-324: the outfit settings moved to the settings page
            string.Empty,
            [], // R-1110: the opposite gender is in the settings page
            () => outfits.View.Categories,
            () => outfits.IncludedCategories,
            () => outfits.ExcludedCategories,
            outfits.SetCategory,
            () => outfits.FilterVersion);
    }
}

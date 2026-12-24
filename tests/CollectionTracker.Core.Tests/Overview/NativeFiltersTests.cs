using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

internal static class FilterData
{
    /// <summary>Ids 3, 6… have no known expansion; others are in expansion id % 3.</summary>
    public static int? ExpansionOf(Collectible item) => item.Id % 3 == 0 ? null : (int)(item.Id % 3);

    public static CollectibleView View(bool known, params CollectibleEntry[] entries)
    {
        var counted = entries.Where(e => !e.Excluded).ToList();
        return new CollectibleView(entries, known, counted.Count(e => e.Owned), counted.Count, ["Quest", "Shop"], false, entries.Length - counted.Count);
    }

    public static IReadOnlyList<ItemRow> Rows(CollectibleView view, ExpansionChoice? choice)
        => DisplayRows.Items(view, CollectibleQuery.Neutral, DisplayData.Describe, Language.English, new ItemRowOptions(ExpansionOf, choice));
}

[Trait("Feature", "F28")]
public sealed class NativeFiltersTests
{
    [Fact]
    [Trait("Spec", "R-276")]
    public void Summary_counts_owned_items_of_the_whole_section()
    {
        var view = FilterData.View(true, DisplayData.Entry(1, true), DisplayData.Entry(2, false), DisplayData.Entry(3, true));
        Assert.Equal("Obtained: 2 / 3", DisplayRows.Summary(view, Language.English));
    }

    [Fact]
    [Trait("Spec", "R-277")]
    public void Expansion_choices_are_all_then_known_ascending_then_unknown()
    {
        var view = FilterData.View(true, DisplayData.Entry(3, false), DisplayData.Entry(2, false), DisplayData.Entry(1, false), DisplayData.Entry(4, false));
        Assert.Equal(
            [ExpansionChoice.Any, ExpansionChoice.Of(1), ExpansionChoice.Of(2), ExpansionChoice.Of(null)],
            DisplayRows.ExpansionChoices(view, FilterData.ExpansionOf));
    }

    [Fact]
    [Trait("Spec", "R-277")]
    public void Expansion_filter_keeps_the_query_order()
    {
        var view = FilterData.View(true, DisplayData.Entry(4, false), DisplayData.Entry(1, false), DisplayData.Entry(2, false), DisplayData.Entry(7, false));
        Assert.Equal([1u, 4u, 7u], FilterData.Rows(view, ExpansionChoice.Of(1)).Select(r => r.Id));
        Assert.Equal([1u, 2u, 4u, 7u], FilterData.Rows(view, ExpansionChoice.Any).Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "R-278")]
    public void Category_rows_reflect_the_section_selection()
    {
        var rows = DisplayRows.CategoryRows(["Quest", "Shop", "Event"], new HashSet<string> { "Shop" }, new HashSet<string> { "Event" }, c => c.ToUpperInvariant());
        Assert.Equal(
            [new CategoryRow("Quest", "QUEST", false, false), new CategoryRow("Shop", "SHOP", true, false), new CategoryRow("Event", "EVENT", false, true)],
            rows);
    }

    [Property]
    [Trait("Spec", "I-272")]
    public bool Expansion_choices_partition_the_rows(byte[] seeds, bool known)
    {
        var view = FilterData.View(known, [.. (seeds ?? []).Select((b, i) => DisplayData.Entry((uint)i + 1, b % 2 == 0, $"n{b % 5}", null, b % 7 == 0))]);
        var all = FilterData.Rows(view, null).Select(r => r.Id).ToList();
        var choices = DisplayRows.ExpansionChoices(view, FilterData.ExpansionOf);
        var parts = choices.Where(c => !c.All).Select(c => FilterData.Rows(view, c).Select(r => r.Id).ToList()).ToList();
        return FilterData.Rows(view, ExpansionChoice.Any).Select(r => r.Id).SequenceEqual(all)
               && parts.Sum(p => p.Count) == all.Count
               && parts.All(p => p.SequenceEqual(all.Where(p.Contains)))
               && parts.SelectMany(p => p).ToHashSet().SetEquals(all);
    }
}

[Trait("Feature", "F28")]
[Trait("Category", "Adversarial")]
public sealed class NativeFiltersAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-276")]
    public void Summary_ignores_excluded_items_and_filters()
    {
        var view = FilterData.View(true, DisplayData.Entry(1, true, excluded: true), DisplayData.Entry(2, true), DisplayData.Entry(4, false));
        Assert.Equal("Obtained: 1 / 2", DisplayRows.Summary(view, Language.English));
    }

    [Fact]
    [Trait("Spec", "R-276")]
    public void Summary_without_character_shows_only_the_total()
        => Assert.Equal("2 au total", DisplayRows.Summary(FilterData.View(false, DisplayData.Entry(1, true), DisplayData.Entry(2, false)), Language.French));

    [Fact]
    [Trait("Spec", "R-277")]
    public void Expansions_of_excluded_items_only_are_not_offered()
    {
        var view = FilterData.View(true, DisplayData.Entry(1, false), DisplayData.Entry(2, false, excluded: true));
        Assert.Equal([ExpansionChoice.Any, ExpansionChoice.Of(1)], DisplayRows.ExpansionChoices(view, FilterData.ExpansionOf));
    }

    [Fact]
    [Trait("Spec", "R-277")]
    public void Empty_section_offers_only_all()
        => Assert.Equal([ExpansionChoice.Any], DisplayRows.ExpansionChoices(FilterData.View(true), FilterData.ExpansionOf));

    [Fact]
    [Trait("Spec", "R-277")]
    public void A_choice_no_longer_offered_falls_back_to_all()
    {
        IReadOnlyList<ExpansionChoice> choices = [ExpansionChoice.Any, ExpansionChoice.Of(1)];
        Assert.Equal(ExpansionChoice.Any, DisplayRows.Normalize(ExpansionChoice.Of(2), choices));
        Assert.Equal(ExpansionChoice.Any, DisplayRows.Normalize(ExpansionChoice.Of(null), choices));
        Assert.Equal(ExpansionChoice.Of(1), DisplayRows.Normalize(ExpansionChoice.Of(1), choices));
    }

    [Fact]
    [Trait("Spec", "R-277")]
    public void Unknown_expansion_is_a_choice_distinct_from_all()
    {
        var view = FilterData.View(true, DisplayData.Entry(1, false), DisplayData.Entry(3, false));
        Assert.Equal([3u], FilterData.Rows(view, ExpansionChoice.Of(null)).Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "R-277")]
    public void Expansion_filter_without_expansion_function_filters_nothing()
    {
        var view = FilterData.View(true, DisplayData.Entry(1, false), DisplayData.Entry(3, false));
        Assert.Equal(2, DisplayRows.Items(view, CollectibleQuery.Neutral, DisplayData.Describe, Language.English, new ItemRowOptions(Expansion: ExpansionChoice.Of(1))).Count);
    }

    [Fact]
    [Trait("Spec", "R-278")]
    public void Selected_categories_absent_from_the_section_are_not_listed()
    {
        var rows = DisplayRows.CategoryRows(["Quest"], new HashSet<string> { "Ghost" }, new HashSet<string> { "Ghost2" }, c => c);
        Assert.Equal([new CategoryRow("Quest", "Quest", false, false)], rows);
    }

    [Fact]
    [Trait("Spec", "R-278")]
    public void No_categories_gives_no_rows()
        => Assert.Empty(DisplayRows.CategoryRows([], new HashSet<string>(), new HashSet<string>(), c => c));
}

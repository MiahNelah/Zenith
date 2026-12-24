using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F56Data
{
    public static readonly IReadOnlyDictionary<string, SourcePlace> Places = new Dictionary<string, SourcePlace>(StringComparer.OrdinalIgnoreCase)
    {
        ["T0"] = new("Tribus", "ARR", 1),
        ["M0"] = new("Épopée", "ARR", 0),
        ["M1"] = new("Épopée", "HW", 0),
    };

    public static IReadOnlyList<SourceLine> Lines(params string[] categories) => SourceGroups.Lines(categories, Places, c => $"<{c}>");

    public static CategoryRow Row(string category, FilterChoice choice) => new(category, category, choice == FilterChoice.Include, choice == FilterChoice.Exclude);

    /// <summary>The real selection code, after the changes.</summary>
    public static List<CategoryRow> Apply(IReadOnlyList<CategoryRow> rows, FilterChoice choice)
    {
        var include = rows.Where(r => r.Included).Select(r => r.Category).ToHashSet();
        var exclude = rows.Where(r => r.Excluded).Select(r => r.Category).ToHashSet();
        foreach (var (category, included, on) in SourceGroups.Changes(rows, choice))
        {
            if (included)
            {
                CategorySelection.SetIncluded(include, exclude, category, on);
            }
            else
            {
                CategorySelection.SetExcluded(include, exclude, category, on);
            }
        }

        return [.. rows.Select(r => r with { Included = include.Contains(r.Category), Excluded = exclude.Contains(r.Category) })];
    }
}

[Trait("Feature", "F56")]
public sealed class F56Tests
{
    [Fact]
    [Trait("Spec", "R-600")]
    public void The_others_then_the_groups_in_order()
    {
        var lines = F56Data.Lines("Event", "M0", "M1", "Side", "T0");
        Assert.Equal(["<Event>", "<Side>", "Épopée", "ARR", "HW", "Tribus", "ARR"], lines.Select(l => l.Label));
        Assert.Equal([false, false, true, false, false, true, false], lines.Select(l => l.IsGroup));
        Assert.Equal(["M0", "M1"], lines[2].Categories);
        Assert.Equal(["Side"], lines[1].Categories);
    }

    [Fact]
    [Trait("Spec", "R-600")]
    public void Quests_place_the_main_scenario_and_the_societies()
    {
        var c = F55Tests.Build(F52Data.Quest(1) with { Expansion = 2 }, F52Data.Side(3) with { Section = 4, Expansion = 1 }, F52Data.Side(4));
        SourcePlace? Place(uint id) => c.SourcePlaces.GetValueOrDefault(c.Sources.For(id).Single().Category);
        Assert.Equal(("Épopée", "X2"), (Place(1)!.Group, Place(1)!.Label));
        Assert.Equal(("Tribus", "X1"), (Place(3)!.Group, Place(3)!.Label));
        Assert.True(Place(1)!.Order < Place(3)!.Order);
        Assert.Null(Place(4));
    }

    [Fact]
    [Trait("Spec", "R-603")]
    public void Folded_groups_keep_only_their_title()
    {
        var lines = F56Data.Lines("Side", "M0", "M1", "T0");
        Assert.Equal(["<Side>", "Épopée", "Tribus"], SourceGroups.Visible(lines, new HashSet<string>()).Select(l => l.Label));
        Assert.Equal(["<Side>", "Épopée", "ARR", "HW", "Tribus"], SourceGroups.Visible(lines, new HashSet<string> { "Épopée" }).Select(l => l.Label));
        Assert.Equal([null, "Épopée", "Épopée", "Épopée", "Tribus", "Tribus"], lines.Select(l => l.Group));
    }

    [Fact]
    [Trait("Spec", "R-601")]
    public void A_group_shows_the_common_choice()
    {
        Assert.Equal(FilterChoice.Exclude, SourceGroups.Choice([F56Data.Row("a", FilterChoice.Exclude), F56Data.Row("b", FilterChoice.Exclude)]));
        Assert.Null(SourceGroups.Choice([F56Data.Row("a", FilterChoice.Exclude), F56Data.Row("b", FilterChoice.Any)]));
    }

    [Property]
    [Trait("Spec", "R-601")]
    public bool A_group_choice_reaches_every_source(byte[] seeds, byte pick)
    {
        var rows = (seeds ?? []).Select((n, i) => F56Data.Row($"c{i}", (FilterChoice)(n % 3))).ToList();
        var choice = (FilterChoice)(pick % 3);
        var after = F56Data.Apply(rows, choice);
        return after.All(r => FilterChoices.Of(r) == choice) && (rows.Count == 0 || SourceGroups.Choice(after) == choice)
               && SourceGroups.Changes(rows, choice).Count == rows.Count(r => FilterChoices.Of(r) != choice);
    }

    [Property]
    [Trait("Spec", "R-600")]
    public bool Every_source_has_one_line(byte[] seeds)
    {
        string[] names = ["M0", "M1", "T0", "Side", "Event", "Job"];
        var categories = (seeds ?? []).Select(n => names[n % 6]).Distinct().ToArray();
        var lines = F56Data.Lines(categories);
        return lines.Where(l => l.IsGroup).SelectMany(l => l.Categories).Order().SequenceEqual(categories.Where(F56Data.Places.ContainsKey).Order())
               && lines.Where(l => !l.IsGroup).SelectMany(l => l.Categories).Order().SequenceEqual(categories.Order());
    }
}

[Trait("Feature", "F56")]
[Trait("Category", "Adversarial")]
public sealed class F56AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-600")]
    public void No_source_no_line() => Assert.Empty(F56Data.Lines());

    [Fact]
    [Trait("Spec", "R-600")]
    public void An_empty_group_is_not_shown() => Assert.Equal(["Tribus", "ARR"], F56Data.Lines("T0").Select(l => l.Label));

    [Fact]
    [Trait("Spec", "R-600")]
    public void Without_places_there_is_no_group()
        => Assert.All(SourceGroups.Lines(["b", "a"], new Dictionary<string, SourcePlace>(), c => c), l => Assert.False(l.IsGroup));

    [Fact]
    [Trait("Spec", "R-600")]
    public void Same_name_in_two_groups_stays_two_sources()
    {
        var arr = F56Data.Lines("M0", "T0").Where(l => l.Label == "ARR").ToList();
        Assert.Equal(["M0", "T0"], arr.Select(l => l.Categories.Single()));
    }

    [Fact]
    [Trait("Spec", "R-600")]
    public void An_unknown_expansion_keeps_the_name_of_its_type()
    {
        var c = F55Tests.Build(F52Data.Quest(1) with { Expansion = null });
        Assert.Equal("Épopée", c.SourcePlaces.Values.Single().Label);
    }

    [Fact]
    [Trait("Spec", "R-603")]
    public void Lines_outside_groups_are_never_folded_and_unknown_groups_change_nothing()
    {
        Assert.Equal(2, SourceGroups.Visible(F56Data.Lines("a", "b"), new HashSet<string>()).Count);
        Assert.Single(SourceGroups.Visible(F56Data.Lines("T0"), new HashSet<string> { "Rien" }));
        Assert.Empty(SourceGroups.Visible([], new HashSet<string>()));
    }

    [Fact]
    [Trait("Spec", "R-601")]
    public void No_source_no_common_choice() => Assert.Null(SourceGroups.Choice([]));

    [Fact]
    [Trait("Spec", "R-601")]
    public void Included_and_excluded_at_once_is_cleared()
        => Assert.All(F56Data.Apply([new CategoryRow("a", "a", true, true)], FilterChoice.Any), r => Assert.False(r.Included || r.Excluded));
}

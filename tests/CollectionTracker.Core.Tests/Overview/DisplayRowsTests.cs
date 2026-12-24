using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

internal static class DisplayData
{
    public static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static string Describe(SetSource source) => $"{source.Category}:{source.Label}";

    public static CollectibleEntry Entry(uint id, bool owned, string name = "Emote", string? description = null, bool excluded = false, params SetSource[] sources)
        => new(new Collectible(CollectibleKind.Emote, id, name, 64000 + id, (int)id, 0, [id], null, description), owned, sources, null, excluded);

    public static CollectibleView View(bool known, params CollectibleEntry[] entries)
        => new(entries, known, entries.Count(e => e.Owned), entries.Length, ["Quest", "Shop"]);

    public static Recap Recap() => RecapBuilder.Build(
        OverviewData.Order,
        [new(Sections.Outfit, 1, true, 0), new(Sections.Outfit, 2, false, 2), new("Minion", 1, true, null)],
        new HashSet<string> { Sections.Outfit });
}

[Trait("Feature", "F28")]
public sealed class DisplayRowsTests
{
    [Fact]
    [Trait("Spec", "R-271")]
    public void Known_section_row_shows_ratio_percent_and_count()
    {
        var row = DisplayRows.Row("Emotes", new Progress(1, 4), true, "Emote", Language.English, DisplayData.Invariant);
        Assert.Equal(new ProgressRow("Emotes", 0.25f, "25.0 %", "1 / 4", "Emote"), row);
    }

    [Fact]
    [Trait("Spec", "R-271")]
    public void Unknown_section_row_hides_ownership()
    {
        var row = DisplayRows.Row("Emotes", new Progress(3, 4), false, "Emote", Language.English, DisplayData.Invariant);
        Assert.Equal(new ProgressRow("Emotes", 0f, "?", "? / 4", "Emote"), row);
    }

    [Fact]
    [Trait("Spec", "R-272")]
    public void Recap_rows_follow_the_recap_order()
    {
        var recap = DisplayData.Recap();
        var sections = DisplayRows.SectionRows(recap, s => $"<{s}>", Language.English, DisplayData.Invariant);
        var expansions = DisplayRows.ExpansionRows(recap, e => e is { } x ? $"Ex{x}" : "Unknown", Language.English, DisplayData.Invariant);

        Assert.Equal(
            [
                new ProgressRow($"<{Sections.Outfit}>", 0.5f, "50.0 %", "1 / 2", Sections.Outfit),
                new ProgressRow("<Minion>", 0f, "?", "? / 1", "Minion"),
                new ProgressRow("<Mount>", 0f, "?", "? / 0", "Mount"),
            ],
            sections);
        Assert.Equal(
            [
                new ProgressRow("Ex0", 1f, "100.0 %", "1 / 1", null),
                new ProgressRow("Ex2", 0f, "0.0 %", "0 / 1", null),
                new ProgressRow("Unknown", 0f, "0.0 %", "0 / 1", null),
            ],
            expansions);
        Assert.Equal("Overall: 1 / 3 (33.3 %)", DisplayRows.Header(recap, Language.English, DisplayData.Invariant));
    }

    [Fact]
    [Trait("Spec", "R-273")]
    public void Item_rows_carry_state_sources_and_tooltip()
    {
        var view = DisplayData.View(true,
            DisplayData.Entry(1, true, "Wave", "  Wave hello.  ", false, new SetSource("Quest", "A"), new SetSource("Shop", "B")),
            DisplayData.Entry(2, false, "Bow"));

        var rows = DisplayRows.Items(view, CollectibleQuery.Neutral, DisplayData.Describe, Language.English);

        Assert.Equal(
            [
                new ItemRow(1, 64001, "Wave", RowStatus.Owned, "Quest:A; Shop:B", "Wave hello.") { SourceList = [new SetSource("Quest", "A"), new SetSource("Shop", "B")] },
                new ItemRow(2, 64002, "Bow", RowStatus.Missing, string.Empty, string.Empty),
            ],
            rows);
    }

    [Fact]
    [Trait("Spec", "R-274")]
    public void Section_click_opens_the_native_tab_or_the_imgui_window()
    {
        var native = new HashSet<string> { "Emote" };
        Assert.Equal(new NavigationTarget(true, "Emote"), NativeNavigation.Resolve("Emote", native));
        Assert.Equal(new NavigationTarget(false, "Mount"), NativeNavigation.Resolve("Mount", native));
        Assert.Equal(new NavigationTarget(false, Sections.Outfit), NativeNavigation.Resolve(Sections.Outfit, native));
    }

    [Property]
    [Trait("Spec", "I-270")]
    public bool Item_rows_match_the_query_one_to_one(byte[] seeds, bool known, bool descending, byte filter)
    {
        var entries = (seeds ?? []).Select((b, i) => DisplayData.Entry((uint)i + 1, b % 2 == 0, $"n{b % 7}", null, b % 5 == 0)).ToArray();
        var view = DisplayData.View(known, entries);
        var query = new CollectibleQuery(
            filter % 3 == 0 ? "n1" : null,
            (OwnershipFilter)(filter % 3),
            Sort: (CollectibleSort)(filter / 3 % 2),
            Descending: descending);

        var rows = DisplayRows.Items(view, query, DisplayData.Describe, Language.English);
        var expected = CollectibleQueryEngine.Apply(view.Entries, query, known);
        return rows.Select(r => r.Id).SequenceEqual(expected.Select(e => e.Item.Id))
               && rows.All(r => (r.Status == RowStatus.Unknown) == !known);
    }

    [Property]
    [Trait("Spec", "I-271")]
    public bool Ratio_is_always_within_bounds(int owned, int total, bool known)
    {
        var ratio = DisplayRows.Row("x", new Progress(owned, total), known, null, Language.English, DisplayData.Invariant).Ratio;
        return ratio is >= 0f and <= 1f;
    }
}

[Trait("Feature", "F28")]
[Trait("Category", "Adversarial")]
public sealed class DisplayRowsAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-271")]
    public void Empty_section_shows_zero_not_nan()
        => Assert.Equal(new ProgressRow("x", 0f, "0.0 %", "0 / 0", null), DisplayRows.Row("x", new Progress(0, 0), true, null, Language.English, DisplayData.Invariant));

    [Fact]
    [Trait("Spec", "R-271")]
    public void Inconsistent_progress_is_clamped()
    {
        Assert.Equal(1f, DisplayRows.Row("x", new Progress(9, 3), true, null, Language.English, DisplayData.Invariant).Ratio);
        Assert.Equal(0f, DisplayRows.Row("x", new Progress(-2, 3), true, null, Language.English, DisplayData.Invariant).Ratio);
        Assert.Equal("100.0 %", DisplayRows.Row("x", new Progress(9, 3), true, null, Language.English, DisplayData.Invariant).Percent);
    }

    [Fact]
    [Trait("Spec", "R-271")]
    public void Percent_follows_the_display_culture()
        => Assert.Equal("33,3 %", DisplayRows.Row("x", new Progress(1, 3), true, null, Language.French, CultureInfo.GetCultureInfo("fr-FR")).Percent);

    [Fact]
    [Trait("Spec", "R-272")]
    public void Empty_recap_has_no_rows_and_a_zero_header()
    {
        var recap = RecapBuilder.Build([], [], new HashSet<string>());
        Assert.Empty(DisplayRows.SectionRows(recap, s => s, Language.English, DisplayData.Invariant));
        Assert.Empty(DisplayRows.ExpansionRows(recap, _ => "?", Language.English, DisplayData.Invariant));
        Assert.Equal("Overall: 0 / 0 (0.0 %)", DisplayRows.Header(recap, Language.English, DisplayData.Invariant));
    }

    [Fact]
    [Trait("Spec", "R-273")]
    public void Unknown_ownership_never_shows_owned_even_if_the_entry_says_so()
    {
        var rows = DisplayRows.Items(DisplayData.View(false, DisplayData.Entry(1, true)), CollectibleQuery.Neutral, DisplayData.Describe, Language.English);
        Assert.Equal(RowStatus.Unknown, Assert.Single(rows).Status);
    }

    [Fact]
    [Trait("Spec", "R-273")]
    public void Blank_description_gives_an_empty_tooltip()
    {
        var rows = DisplayRows.Items(
            DisplayData.View(true, DisplayData.Entry(1, false, "a", " \t\n "), DisplayData.Entry(2, false, "b", null)),
            CollectibleQuery.Neutral, DisplayData.Describe, Language.English);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(string.Empty, r.Tooltip));
    }

    [Fact]
    [Trait("Spec", "R-273")]
    public void Excluded_items_are_not_listed()
        => Assert.Equal([2u], DisplayRows.Items(
            DisplayData.View(true, DisplayData.Entry(1, false, excluded: true), DisplayData.Entry(2, false)),
            CollectibleQuery.Neutral, DisplayData.Describe, Language.English).Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-273")]
    public void Unknown_source_text_is_localized()
    {
        var rows = DisplayRows.Items(DisplayData.View(true, DisplayData.Entry(1, false)), CollectibleQuery.Neutral, DisplayData.Describe, Language.French);
        Assert.Equal(string.Empty, Assert.Single(rows).Sources);
    }

    [Fact]
    [Trait("Spec", "R-273")]
    public void Search_without_match_gives_no_rows()
        => Assert.Empty(DisplayRows.Items(DisplayData.View(true, DisplayData.Entry(1, false, "Wave")), new CollectibleQuery("zzz\u0000"), DisplayData.Describe, Language.English));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("emote")]
    [InlineData("Recap")]
    [InlineData("Emote ")]
    [Trait("Spec", "R-274")]
    public void Unknown_or_look_alike_sections_do_nothing(string? section)
        => Assert.Null(NativeNavigation.Resolve(section, new HashSet<string> { "Emote" }));
}

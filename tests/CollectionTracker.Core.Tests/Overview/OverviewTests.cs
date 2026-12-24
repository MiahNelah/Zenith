using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

internal static class OverviewData
{
    public static readonly IReadOnlyList<string> Order = [Sections.Outfit, "Minion", "Mount"];

    public static List<ProgressItem> Random(byte[]? seeds)
        => [.. (seeds ?? []).Select((b, i) => new ProgressItem(Order[b % 3], (uint)i, b % 2 == 0, (b / 3 % 8) switch { 7 => null, var e => e }))];
}

[Trait("Feature", "F20")]
public sealed class RecapTests
{
    [Fact]
    [Trait("Spec", "R-192")]
    public void Sums_sections_and_expansions()
    {
        var recap = RecapBuilder.Build(OverviewData.Order,
            [
                new(Sections.Outfit, 1, true, 0), new(Sections.Outfit, 2, false, 5),
                new("Minion", 1, true, 0), new("Minion", 2, true, null), new("Minion", 3, false, 1),
            ],
            new HashSet<string> { Sections.Outfit, "Minion" });

        Assert.Equal(new Progress(3, 5), recap.Global);
        Assert.Equal([new(Sections.Outfit, new(1, 2), true), new("Minion", new(2, 3), true), new SectionProgress("Mount", new(0, 0), false)], recap.Sections);
        Assert.Equal([new(0, new(2, 2)), new(1, new(0, 1)), new(5, new(0, 1)), new ExpansionProgress(null, new(1, 1))], recap.Expansions);
    }

    [Property]
    [Trait("Spec", "I-190")]
    public bool Sections_global_and_expansions_agree(byte[] seeds)
    {
        var recap = RecapBuilder.Build(OverviewData.Order, OverviewData.Random(seeds), new HashSet<string>(OverviewData.Order));
        return recap.Sections.Sum(s => s.Progress.Total) == recap.Global.Total
               && recap.Sections.Sum(s => s.Progress.Owned) == recap.Global.Owned
               && recap.Expansions.Sum(e => e.Progress.Total) == recap.Global.Total
               && recap.Expansions.Sum(e => e.Progress.Owned) == recap.Global.Owned
               && recap.Sections.All(s => s.Progress.Owned >= 0 && s.Progress.Owned <= s.Progress.Total);
    }
}

[Trait("Feature", "F20")]
[Trait("Category", "Adversarial")]
public sealed class RecapAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-191")]
    public void Unknown_sections_count_nothing_as_owned()
    {
        var recap = RecapBuilder.Build(OverviewData.Order, [new("Minion", 1, true, 0)], new HashSet<string>());
        Assert.Equal(new Progress(0, 1), recap.Global);
        Assert.False(recap.Sections.Single(s => s.Section == "Minion").Known);
    }

    [Fact]
    [Trait("Spec", "R-191")]
    public void Items_of_sections_not_listed_are_ignored()
        => Assert.Equal(new Progress(0, 0), RecapBuilder.Build(OverviewData.Order, [new("Beast", 1, true, 0)], new HashSet<string> { "Beast" }).Global);

    [Fact]
    [Trait("Spec", "R-192")]
    public void Empty_recap_has_zero_ratio_not_nan()
    {
        var recap = RecapBuilder.Build(OverviewData.Order, [], new HashSet<string>());
        Assert.Equal(0f, recap.Global.Ratio);
        Assert.Empty(recap.Expansions);
        Assert.Equal(3, recap.Sections.Count);
    }

    [Fact]
    [Trait("Spec", "R-191")]
    public void Duplicate_items_are_counted_once()
        => Assert.Equal(new Progress(1, 1), RecapBuilder.Build(OverviewData.Order, [new("Minion", 1, true, 0), new("Minion", 1, true, 0)], new HashSet<string> { "Minion" }).Global);

    [Fact]
    [Trait("Spec", "R-191")]
    public void Duplicate_sections_in_the_order_are_listed_once()
        => Assert.Single(RecapBuilder.Build(["Minion", "Minion"], [new("Minion", 1, true, 0)], new HashSet<string> { "Minion" }).Sections);

    [Fact]
    [Trait("Spec", "R-192")]
    public void Negative_or_huge_expansions_are_kept_in_order()
    {
        var recap = RecapBuilder.Build(OverviewData.Order, [new("Minion", 1, true, int.MaxValue), new("Minion", 2, true, -3)], new HashSet<string> { "Minion" });
        Assert.Equal([-3, int.MaxValue], recap.Expansions.Select(e => e.Expansion));
    }
}

[Trait("Feature", "F21")]
public sealed class ExpansionTests
{
    [Theory]
    [Trait("Spec", "R-200")]
    [InlineData("2.0", 0)]
    [InlineData("2.55", 0)]
    [InlineData("3.5", 1)]
    [InlineData("6.58", 4)]
    [InlineData("7.57", 5)]
    [InlineData("7", 5)]
    [InlineData("3.55a", 1)]
    [InlineData("3.55b", 1)]
    public void Major_version_gives_the_expansion(string patch, int expected) => Assert.Equal(expected, Expansions.FromPatch(patch));

    [Property]
    [Trait("Spec", "I-200")]
    public bool Grouping_is_a_partition(byte[] seeds)
    {
        var items = OverviewData.Random(seeds);
        var groups = Expansions.Group(items, i => i.Expansion);
        return groups.SelectMany(g => g.Items).Order(Comparer<ProgressItem>.Create((a, b) => a.Id.CompareTo(b.Id))).SequenceEqual(items)
               && groups.All(g => g.Items.Count > 0 && g.Items.All(i => i.Expansion == g.Expansion))
               && groups.Select(g => g.Expansion).Distinct().Count() == groups.Count;
    }

    [Fact]
    [Trait("Spec", "R-202")]
    public void Variant_patches_are_used_when_the_id_has_none()
    {
        var patches = new Dictionary<uint, string> { [68] = "2.2", [67] = "" };
        Assert.Equal("2.2", PatchTable.For(patches, 67, [67, 68, 69]));
        Assert.Null(PatchTable.For(patches, 1, [1]));
    }
}

[Trait("Feature", "F21")]
[Trait("Category", "Adversarial")]
public sealed class ExpansionAdversarialTests
{
    [Theory]
    [Trait("Spec", "R-200")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("abc")]
    [InlineData("1.0")]
    [InlineData("-7.5")]
    [InlineData("7,5x")]
    [InlineData("99999999999.1")]
    [InlineData(".5")]
    [InlineData("٧.٥")]
    public void Unreadable_patches_are_unknown(string? patch) => Assert.Null(Expansions.FromPatch(patch));

    [Fact]
    [Trait("Spec", "R-203")]
    public void Unknown_expansion_goes_last_and_order_is_stable()
    {
        var groups = Expansions.Group(["b", "x", "a", "y", "c"], s => s switch { "x" or "y" => null, "a" => 0, _ => 1 });
        Assert.Equal([0, 1, (int?)null], groups.Select(g => g.Expansion));
        Assert.Equal(["b", "c"], groups[1].Items);
        Assert.Equal(["x", "y"], groups[2].Items);
    }

    [Fact]
    [Trait("Spec", "R-201")]
    public void Patch_table_parsing_never_throws_and_skips_bad_entries()
    {
        Assert.Empty(PatchTable.Parse(null));
        Assert.Empty(PatchTable.Parse("{"));
        Assert.Empty(PatchTable.Parse("""{ "version": 2, "kinds": {} }"""));
        var table = PatchTable.Parse("""{ "version": 1, "kinds": { "minion-sources": { "1": "2.0", "0": "3.0", "-1": "3.0", "x": "3.0", "2": 7, "3": " ", "4": "7.1" }, "bad": 5 } }""");
        Assert.Equal(["minion-sources"], table.Keys);
        Assert.Equal([1u, 4u], table["minion-sources"].Keys.Order());
    }

    [Fact]
    [Trait("Spec", "R-201")]
    public void Patch_table_round_trips()
    {
        var table = new Dictionary<string, IReadOnlyDictionary<uint, string>> { ["minion-sources"] = new Dictionary<uint, string> { [1] = "2.0", [2] = "7.57" } };
        var parsed = PatchTable.Parse(PatchTable.Serialize(table));
        Assert.Equal(table["minion-sources"], parsed["minion-sources"]);
    }

    [Fact]
    [Trait("Spec", "R-202")]
    public void Blank_patches_and_repeated_variants_are_skipped()
    {
        var patches = new Dictionary<uint, string> { [1] = "  ", [2] = "", [3] = "4.1" };
        Assert.Equal("4.1", PatchTable.For(patches, 1, [1, 1, 2, 3, 3]));
        Assert.Null(PatchTable.For(patches, 1, [1, 2]));
    }

    [Fact]
    [Trait("Spec", "R-201")]
    public void Remap_keeps_the_first_patch_by_increasing_key()
    {
        var patches = new Dictionary<uint, string> { [30] = "7.0", [10] = "6.1", [20] = "6.5", [40] = "5.0" };
        var remapped = PatchTable.Remap(patches, k => k == 40 ? null : 1u);
        Assert.Equal(new Dictionary<uint, string> { [1] = "6.1" }, remapped);
    }
}

[Trait("Feature", "F22")]
public sealed class WishlistTests
{
    [Fact]
    [Trait("Spec", "R-211")]
    public void Toggle_adds_then_removes()
    {
        var list = new HashSet<string>();
        Assert.True(Wishlist.Toggle(list, "Minion", 12));
        Assert.Equal(["Minion:12"], list);
        Assert.False(Wishlist.Toggle(list, "Minion", 12));
        Assert.Empty(list);
    }

    [Property]
    [Trait("Spec", "R-210")]
    public bool Keys_round_trip(uint id, byte section)
    {
        var s = Sections.All[section % Sections.All.Count];
        return id == 0 || Wishlist.Parse(Wishlist.Key(s, id)) == (s, id);
    }
}

[Trait("Feature", "F22")]
[Trait("Category", "Adversarial")]
public sealed class WishlistAdversarialTests
{
    [Theory]
    [Trait("Spec", "R-210")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Minion")]
    [InlineData("Minion:")]
    [InlineData(":12")]
    [InlineData("minion:12")]
    [InlineData("Glasses:12")]
    [InlineData("Minion:0")]
    [InlineData("Minion:-1")]
    [InlineData("Minion:+1")]
    [InlineData("Minion: 1")]
    [InlineData("Minion:1 ")]
    [InlineData("Minion:4294967296")]
    [InlineData("Minion:1:2")]
    [InlineData("Minion:١٢")]
    [InlineData("Minion:0x10")]
    public void Malformed_keys_are_ignored(string? key) => Assert.Null(Wishlist.Parse(key));

    [Fact]
    [Trait("Spec", "R-210")]
    public void Max_id_and_outfit_section_are_accepted()
    {
        Assert.Equal(("Minion", uint.MaxValue), Wishlist.Parse("Minion:4294967295"));
        Assert.Equal((Sections.Outfit, 45405u), Wishlist.Parse("Outfit:45405"));
    }

    [Fact]
    [Trait("Spec", "R-210")]
    public void Invalid_entries_cannot_be_created()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Wishlist.Key("Minion", 0));
        Assert.Throws<ArgumentException>(() => Wishlist.Key("Nope", 1));
        Assert.Throws<ArgumentException>(() => Wishlist.Toggle(new HashSet<string>(), "Nope", 1));
    }

    [Theory]
    [Trait("Spec", "R-210")]
    [InlineData("Minion:012")]
    [InlineData("Minion:00")]
    public void Leading_zeros_are_not_canonical(string key) => Assert.Null(Wishlist.Parse(key));

    [Fact]
    [Trait("Spec", "R-210")]
    public void Huge_input_is_rejected_quickly()
        => Assert.Null(Wishlist.Parse("Minion:" + new string('9', 100_000)));

    [Fact]
    [Trait("Spec", "R-211")]
    public void Toggle_leaves_other_entries_untouched()
    {
        var list = new HashSet<string> { "Mount:1", "garbage" };
        Wishlist.Toggle(list, "Mount", 2);
        Assert.Equal(["Mount:1", "Mount:2", "garbage"], list.Order(StringComparer.Ordinal));
    }

}

[Trait("Feature", "F23")]
[Trait("Category", "Adversarial")]
public sealed class CategorySelectionAdversarialTests
{
    [Fact]
    [Trait("Spec", "I-220")]
    public void Every_spelling_is_removed_from_case_sensitive_sets()
    {
        var include = new HashSet<string>(StringComparer.Ordinal) { "Premium", "premium" };
        var exclude = new HashSet<string>(StringComparer.Ordinal);
        CategorySelection.SetExcluded(include, exclude, "PREMIUM", true);
        Assert.Empty(include);
        Assert.Equal(["PREMIUM"], exclude);
    }

    [Fact]
    [Trait("Spec", "R-220")]
    public void Unticking_something_not_ticked_changes_nothing()
    {
        var include = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "A" };
        var exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "B" };
        CategorySelection.SetIncluded(include, exclude, "B", false);
        CategorySelection.SetExcluded(include, exclude, "A", false);
        Assert.Equal(["A"], include);
        Assert.Equal(["B"], exclude);
    }

    [Fact]
    [Trait("Spec", "R-220")]
    public void Other_categories_are_untouched()
    {
        var include = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "A" };
        var exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "B" };
        CategorySelection.SetIncluded(include, exclude, "C", true);
        CategorySelection.SetExcluded(include, exclude, "D", true);
        Assert.Equal(["A", "C"], include.Order());
        Assert.Equal(["B", "D"], exclude.Order());
    }

    [Fact]
    [Trait("Spec", "R-220")]
    public void Null_arguments_are_rejected()
    {
        var set = new HashSet<string>();
        Assert.Throws<ArgumentNullException>(() => CategorySelection.SetIncluded(set, set, null!, true));
        Assert.Throws<ArgumentNullException>(() => CategorySelection.SetExcluded(null!, set, "A", true));
    }

    [Fact]
    [Trait("Spec", "I-220")]
    public void Including_removes_the_exclusion_and_vice_versa()
    {
        var include = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Premium" };
        CategorySelection.SetIncluded(include, exclude, "premium", true);
        Assert.Equal(["premium"], include);
        Assert.Empty(exclude);
        CategorySelection.SetExcluded(include, exclude, "Premium", true);
        Assert.Empty(include);
        Assert.Equal(["Premium"], exclude);
        CategorySelection.SetExcluded(include, exclude, "Premium", false);
        Assert.Empty(include);
        Assert.Empty(exclude);
    }

    [Property]
    [Trait("Spec", "I-220")]
    public bool Include_and_exclude_stay_disjoint(byte[] ops)
    {
        var include = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var op in ops ?? [])
        {
            var category = (op % 3) switch { 0 => "A", 1 => "a", _ => "B" };
            if (op / 3 % 2 == 0)
            {
                CategorySelection.SetIncluded(include, exclude, category, op / 6 % 2 == 0);
            }
            else
            {
                CategorySelection.SetExcluded(include, exclude, category, op / 6 % 2 == 0);
            }
        }

        return !include.Overlaps(exclude);
    }
}

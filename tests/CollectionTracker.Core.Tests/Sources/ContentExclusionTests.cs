using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Sources;
using CollectionTracker.Core.Tests.Outfits;
using FsCheck.Xunit;
using static CollectionTracker.Core.Tests.Outfits.OwnershipTestData;

namespace CollectionTracker.Core.Tests.Sources;

internal static class ExclusionData
{
    public static readonly ContentExclusion Both = new(true, true);

    public static SetSource S(string category) => new(category, "");

    public static Collectible C(uint id) => new(CollectibleKind.Mount, id, $"m{id}", 0, (int)id, 0, [id]);

    public static SourceMetadata Meta(params (uint Id, string Category)[] entries)
        => new(entries.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => (IReadOnlyList<SetSource>)g.Select(e => S(e.Category)).ToList()));

    /// <summary>Mounts 1..6: shop only, event only, shop+quest, none, quest, shop+event.</summary>
    public static readonly IReadOnlyList<Collectible> Catalog = [C(1), C(2), C(3), C(4), C(5), C(6)];

    public static readonly SourceMetadata Sources = Meta(
        (1, "Premium"), (2, "Event"), (3, "Premium"), (3, "Quest"), (5, "Quest"), (6, "Premium"), (6, "Event"));
}

[Trait("Feature", "F24")]
public sealed class ContentExclusionTests
{
    [Fact]
    [Trait("Spec", "R-231")]
    public void Only_items_with_every_source_excluded_are_excluded()
    {
        var shop = new ContentExclusion(true, false);
        Assert.True(shop.Excludes([ExclusionData.S("Premium")]));
        Assert.False(shop.Excludes([ExclusionData.S("Premium"), ExclusionData.S("Quest")]));
        Assert.False(shop.Excludes([ExclusionData.S("Event")]));
        Assert.True(ExclusionData.Both.Excludes([ExclusionData.S("Premium"), ExclusionData.S("Event")]));
    }

    [Fact]
    [Trait("Spec", "R-232")]
    public void Collectible_counts_and_categories_leave_excluded_items_out()
    {
        var view = CollectibleViewBuilder.Build(ExclusionData.Catalog, id => id is 1 or 5, ExclusionData.Sources, exclusion: ExclusionData.Both);
        Assert.Equal([1u, 2u, 6u], view.Entries.Where(e => e.Excluded).Select(e => e.Item.Id));
        Assert.Equal(3, view.Total);
        Assert.Equal(1, view.Owned);
        Assert.Equal(3, view.Excluded);
        Assert.Equal(["Premium", "Quest", SourceCategories.Unknown], view.Categories);
    }

    [Fact]
    [Trait("Spec", "R-232")]
    public void Outfit_summary_leaves_excluded_sets_out()
    {
        var catalog = new[] { Set(10, P(1, EquipSlot.Head)), Set(20, P(2, EquipSlot.Head)) };
        var o = new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask> { [10] = SlotMask.Of(EquipSlot.Head) });
        var view = CollectionViewBuilder.Build(catalog, new OwnershipResolver(catalog), o, ProgressOptions.Default, ViewHelpers.Meta((10, "Premium")), ExclusionData.Both);
        Assert.Equal(new CollectionSummary(1, 0, 1, 0), view.Summary);
        Assert.Equal(1, view.Excluded);
        Assert.True(view.Entries.Single(e => e.Set.SetId == 10).Excluded);
    }

    [Property]
    [Trait("Spec", "I-230")]
    public bool Totals_drop_exactly_the_excluded_items(bool premium, bool events, byte owned)
    {
        bool Unlocked(uint id) => (owned >> (int)id & 1) == 1;
        var none = CollectibleViewBuilder.Build(ExclusionData.Catalog, Unlocked, ExclusionData.Sources);
        var some = CollectibleViewBuilder.Build(ExclusionData.Catalog, Unlocked, ExclusionData.Sources, exclusion: new ContentExclusion(premium, events));
        return some.Total == none.Total - some.Excluded && some.Owned <= some.Total
               && some.Owned == some.Entries.Count(e => e.Owned && !e.Excluded);
    }
}

[Trait("Feature", "F24")]
[Trait("Category", "Adversarial")]
public sealed class ContentExclusionAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-231")]
    public void Items_without_sources_are_never_excluded()
        => Assert.False(ExclusionData.Both.Excludes([]));

    [Fact]
    [Trait("Spec", "R-231")]
    public void Category_comparison_ignores_case()
        => Assert.True(ExclusionData.Both.Excludes([ExclusionData.S("premium"), ExclusionData.S("EVENT")]));

    [Fact]
    [Trait("Spec", "R-231")]
    public void Nothing_is_excluded_when_both_settings_are_off()
    {
        Assert.False(ContentExclusion.None.Excludes([ExclusionData.S("Premium")]));
        var plain = CollectibleViewBuilder.Build(ExclusionData.Catalog, _ => true, ExclusionData.Sources);
        var none = CollectibleViewBuilder.Build(ExclusionData.Catalog, _ => true, ExclusionData.Sources, exclusion: ContentExclusion.None);
        Assert.Equal(plain.Total, none.Total);
        Assert.Equal(plain.Categories, none.Categories);
        Assert.Equal(0, none.Excluded);
    }

    [Fact]
    [Trait("Spec", "R-232")]
    public void Owned_excluded_items_do_not_count_as_owned()
    {
        var view = CollectibleViewBuilder.Build(ExclusionData.Catalog, _ => true, ExclusionData.Sources, exclusion: ExclusionData.Both);
        Assert.Equal(view.Total, view.Owned);
        Assert.Equal(3, view.Owned);
    }

    [Theory]
    [Trait("Spec", "R-232")]
    [InlineData(OwnershipFilter.All)]
    [InlineData(OwnershipFilter.Owned)]
    [InlineData(OwnershipFilter.Missing)]
    [InlineData(OwnershipFilter.Restorable)]
    public void Section_lists_never_show_excluded_items(OwnershipFilter filter)
    {
        var view = CollectibleViewBuilder.Build(ExclusionData.Catalog, id => id % 2 == 0, ExclusionData.Sources, exclusion: ExclusionData.Both);
        var query = new CollectibleQuery("", filter, new HashSet<string>(), new HashSet<string>(), CollectibleSort.Id, false);
        Assert.DoesNotContain(CollectibleQueryEngine.Apply(view.Entries, query, true), e => e.Excluded);
    }

    [Fact]
    [Trait("Spec", "R-232")]
    public void Including_an_excluded_category_does_not_bring_items_back()
    {
        var view = CollectibleViewBuilder.Build(ExclusionData.Catalog, null, ExclusionData.Sources, exclusion: ExclusionData.Both);
        var query = new CollectibleQuery("", OwnershipFilter.All, new HashSet<string> { "Event" }, new HashSet<string>(), CollectibleSort.Id, false);
        Assert.Empty(CollectibleQueryEngine.Apply(view.Entries, query, false));
    }

    [Fact]
    [Trait("Spec", "R-1111")]
    public void A_set_that_does_not_apply_is_excluded_like_the_others()
    {
        var catalog = new[] { Set(10, P(1, EquipSlot.Body, GenderRestriction.FemaleOnly)) };
        var options = new ProgressOptions(ArmoirePolicy.CountAsAcquired, OppositeGenderPolicy.Exclude, Gender.Male);
        var view = CollectionViewBuilder.Build(catalog, new OwnershipResolver(catalog), OwnershipSnapshot.Empty, options, ViewHelpers.Meta((10, "Premium")), ExclusionData.Both);
        Assert.Equal(CompletionState.NotApplicable, view.Entries[0].Progress.Completion);
        Assert.True(view.Entries[0].Excluded);
        Assert.Equal(1, view.Excluded);
    }

    [Fact]
    [Trait("Spec", "R-232")]
    public void Outfit_queries_never_show_excluded_sets()
    {
        var catalog = new[] { Set(10, P(1, EquipSlot.Head)), Set(20, P(2, EquipSlot.Head)) };
        var view = CollectionViewBuilder.Build(catalog, new OwnershipResolver(catalog), OwnershipSnapshot.Empty, ProgressOptions.Default, ViewHelpers.Meta((10, "Event")), ExclusionData.Both);
        var query = new SetQuery("", new HashSet<CompletionState>(), GenderFilter.Any, new HashSet<string>(), new HashSet<string>(), SetSortOrder.Name, false);
        Assert.Equal([20u], SetQueryEngine.Apply(view.Entries, query, null).Select(e => e.Set.SetId));
    }
}

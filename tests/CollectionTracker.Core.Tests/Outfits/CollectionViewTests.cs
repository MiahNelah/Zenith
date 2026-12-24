using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;
using static CollectionTracker.Core.Tests.Outfits.OwnershipTestData;

namespace CollectionTracker.Core.Tests.Outfits;

internal static class ViewHelpers
{
    public static CollectionView View(IReadOnlyList<OutfitSet> catalog, OwnershipSnapshot? o = null, ProgressOptions? options = null, SourceMetadata? metadata = null)
        => CollectionViewBuilder.Build(catalog, new OwnershipResolver(catalog), o ?? OwnershipSnapshot.Empty, options ?? ProgressOptions.Default, metadata ?? SourceMetadata.Empty);

    public static SourceMetadata Meta(params (uint SetId, string Category)[] entries)
        => new(entries.GroupBy(e => e.SetId).ToDictionary(
            g => g.Key,
            g => (IReadOnlyList<SetSource>)g.Select(e => new SetSource(e.Category, "")).ToList()));
}

[Trait("Feature", "F11")]
public sealed class CollectionViewTests
{
    [Fact]
    [Trait("Spec", "R-100")]
    public void One_entry_per_set_with_progress_gender_and_sources()
    {
        var catalog = new[] { Set(20, P(1, EquipSlot.Body, GenderRestriction.FemaleOnly)), Set(10, P(2, EquipSlot.Head)) };
        var view = ViewHelpers.View(catalog, metadata: ViewHelpers.Meta((20, "Event")));

        Assert.Equal([20u, 10u], view.Entries.Select(e => e.Set.SetId));
        Assert.Equal(SetGender.Female, view.Entries[0].Gender);
        Assert.Equal("Event", Assert.Single(view.Entries[0].Sources).Category);
        Assert.Empty(view.Entries[1].Sources);
    }

    [Fact]
    [Trait("Spec", "R-101")]
    public void Summary_counts_sets_and_pieces()
    {
        var catalog = new[] { Set(10, P(1, EquipSlot.Head), P(2, EquipSlot.Body)), Set(20, P(3, EquipSlot.Feet)) };
        var o = new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask> { [20] = SlotMask.Of(EquipSlot.Feet), [10] = SlotMask.Of(EquipSlot.Head) });

        Assert.Equal(new CollectionSummary(2, 1, 3, 2), ViewHelpers.View(catalog, o).Summary);
    }

    [Fact]
    [Trait("Spec", "R-102")]
    public void Categories_are_listed_sorted_with_unknown()
    {
        var catalog = new[] { Set(10, P(1, EquipSlot.Head)), Set(20, P(2, EquipSlot.Head)), Set(30, P(3, EquipSlot.Head)) };
        var view = ViewHelpers.View(catalog, metadata: ViewHelpers.Meta((10, "Premium"), (10, "Event"), (20, "Dungeon")));

        Assert.Equal(["Dungeon", "Event", "Premium", SourceCategories.Unknown], view.Categories);
    }

    [Property]
    [Trait("Spec", "I-100")]
    public bool Summary_bounds(byte[] d, byte[] a, byte[] i, byte[] s, byte[] r, ushort[] masks, bool excludeArmoire, bool excludeGender, byte gender)
    {
        var summary = ViewHelpers.View(SampleCatalog, Snapshot(d, a, i, s, r, masks), SetProgressTests.Options(excludeArmoire, excludeGender, gender)).Summary;
        return summary.CompleteSets <= summary.Sets && summary.Sets <= SampleCatalog.Count && summary.AcquiredPieces <= summary.Pieces;
    }
}

[Trait("Feature", "F11")]
[Trait("Category", "Adversarial")]
public sealed class CollectionViewAdversarialTests
{
    [Fact]
    public void Empty_catalog_gives_an_empty_view()
    {
        var view = ViewHelpers.View([], metadata: ViewHelpers.Meta((1, "Event")));

        Assert.Empty(view.Entries);
        Assert.Empty(view.Categories);
        Assert.Equal(new CollectionSummary(0, 0, 0, 0), view.Summary);
    }

    [Fact]
    [Trait("Spec", "R-101")]
    public void Not_applicable_sets_are_left_out_of_the_summary()
    {
        var catalog = new[] { Set(10, P(1, EquipSlot.Head, GenderRestriction.FemaleOnly)), Set(20, P(2, EquipSlot.Head)) };
        var options = new ProgressOptions(OppositeGender: OppositeGenderPolicy.Exclude, Character: Gender.Male);

        Assert.Equal(new CollectionSummary(1, 0, 1, 0), ViewHelpers.View(catalog, options: options).Summary);
    }

    [Fact]
    [Trait("Spec", "R-102")]
    public void Categories_differing_only_by_case_appear_once_with_first_spelling()
    {
        var catalog = new[] { Set(10, P(1, EquipSlot.Head)), Set(20, P(2, EquipSlot.Head)) };
        var view = ViewHelpers.View(catalog, metadata: ViewHelpers.Meta((10, "event"), (20, "EVENT")));

        Assert.Equal(["event"], view.Categories);
    }

    [Fact]
    [Trait("Spec", "R-103")]
    public void Metadata_of_sets_outside_the_catalog_is_ignored()
    {
        var view = ViewHelpers.View([Set(10, P(1, EquipSlot.Head))], metadata: ViewHelpers.Meta((10, "Quest"), (999, "Premium")));
        Assert.Equal(["Quest"], view.Categories);
    }

    [Fact]
    [Trait("Spec", "R-102")]
    public void Explicit_unknown_category_and_missing_metadata_yield_a_single_unknown()
    {
        var catalog = new[] { Set(10, P(1, EquipSlot.Head)), Set(20, P(2, EquipSlot.Head)) };
        var view = ViewHelpers.View(catalog, metadata: ViewHelpers.Meta((10, "unknown")));

        Assert.Single(view.Categories);
    }

    [Fact]
    [Trait("Spec", "R-101")]
    public void Armoire_complete_sets_count_as_complete_with_zero_pieces()
    {
        var catalog = new[] { Set(10, P(1, EquipSlot.Head)) };
        var view = ViewHelpers.View(catalog, new OwnershipSnapshot(armoire: [1]), new ProgressOptions(Armoire: ArmoirePolicy.Exclude));

        Assert.Equal(new CollectionSummary(1, 1, 0, 0), view.Summary);
    }

    [Fact]
    public void Null_arguments_are_rejected()
    {
        IReadOnlyList<OutfitSet> c = [];
        var r = new OwnershipResolver(c);
        Assert.Throws<ArgumentNullException>(() => CollectionViewBuilder.Build(null!, r, OwnershipSnapshot.Empty, ProgressOptions.Default, SourceMetadata.Empty));
        Assert.Throws<ArgumentNullException>(() => CollectionViewBuilder.Build(c, r, OwnershipSnapshot.Empty, ProgressOptions.Default, null!));
    }
}

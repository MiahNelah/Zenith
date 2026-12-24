using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

internal static class Polish3Data
{
    public static string Title(string section) => section == Sections.OutfitPiece ? "Outfits" : $"T-{section}";

    public static ItemRow Row(uint id, string section, string? label = null)
        => new(id, 0, $"Item{id}", RowStatus.Missing, string.Empty, string.Empty) { Section = section, SectionLabel = label ?? Title(section) };
}

[Trait("Feature", "F32")]
public sealed class NativePolish3Tests
{
    [Fact]
    [Trait("Spec", "R-322")]
    public void Titles_have_no_description()
        => Assert.Null(Assert.Single(Titles.Build([new TitleRow(1, "Sir", "Dame", true, 1)], [], Language.English).Rows).Description);

    [Fact]
    [Trait("Spec", "R-323")]
    public void Grouping_by_section_gives_a_header_per_section_in_order()
    {
        var rows = DisplayRows.GroupBySection(
            [Polish3Data.Row(1, Sections.OutfitPiece, "Set A"), Polish3Data.Row(2, "Emote"), Polish3Data.Row(3, "Emote"), Polish3Data.Row(4, "Mount")],
            Polish3Data.Title);
        Assert.Equal(["Outfits (1)", "Item1", "T-Emote (2)", "Item2", "Item3", "T-Mount (1)", "Item4"], rows.Select(r => r.Name));
        Assert.Equal([null, "Set A", null, null, null, null, null], rows.Select(r => r.SectionLabel));
    }

    [Fact]
    [Trait("Spec", "R-326")]
    public void Menu_offers_what_the_item_allows()
    {
        Assert.Equal([ItemAction.TryOn, ItemAction.Recipe, ItemAction.CopyName], ItemMenus.Entries(5, new ItemFacts(true, true), canOpen: false));
        Assert.Equal([ItemAction.CopyName, ItemAction.Open], ItemMenus.Entries(5, new ItemFacts(false, false), canOpen: true));
    }

    [Property]
    [Trait("Spec", "R-323")]
    public bool Section_grouping_keeps_every_row_once(byte[] sections)
    {
        var names = new[] { "Emote", "Mount", Sections.OutfitPiece };
        var rows = sections.Select((b, i) => Polish3Data.Row((uint)i + 1, names[b % 3])).ToList();
        var grouped = DisplayRows.GroupBySection(rows, Polish3Data.Title);
        return grouped.Where(r => !r.IsHeader).Select(r => r.Id).Order().SequenceEqual(rows.Select(r => r.Id))
               && grouped.Count(r => r.IsHeader) == rows.Select(r => r.Section).Distinct().Count();
    }
}

[Trait("Feature", "F32")]
[Trait("Category", "Adversarial")]
public sealed class NativePolish3AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-323")]
    public void Existing_headers_are_dropped_and_nothing_gives_nothing()
    {
        Assert.Empty(DisplayRows.GroupBySection([], Polish3Data.Title));
        var rows = DisplayRows.GroupBySection([Polish3Data.Row(0, "Emote") with { IsHeader = true, Name = "old" }, Polish3Data.Row(2, "Emote")], Polish3Data.Title);
        Assert.Equal(["T-Emote (1)", "Item2"], rows.Select(r => r.Name));
    }

    [Fact]
    [Trait("Spec", "R-323")]
    public void Rows_without_section_share_one_group()
    {
        var rows = DisplayRows.GroupBySection([Polish3Data.Row(1, "Emote") with { Section = null }, Polish3Data.Row(2, "Emote") with { Section = null }], _ => "?");
        Assert.Equal(["? (2)", "Item1", "Item2"], rows.Select(r => r.Name));
    }

    [Fact]
    [Trait("Spec", "R-326")]
    public void Row_without_item_only_opens()
    {
        Assert.Equal([ItemAction.Open], ItemMenus.Entries(0, new ItemFacts(true, true), canOpen: true));
        Assert.Empty(ItemMenus.Entries(0, new ItemFacts(true, true), canOpen: false));
    }

    [Fact]
    [Trait("Spec", "R-320")]
    public void Piece_in_another_set_is_acquired_even_when_the_armoire_does_not_count()
    {
        var a = new OutfitSet(10, "A", [new OutfitPiece(1, "P", EquipSlot.Head, GenderRestriction.Unisex)]);
        var b = new OutfitSet(20, "B", [new OutfitPiece(1, "P", EquipSlot.Head, GenderRestriction.Unisex)]);
        var o = new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask> { [20] = SlotMask.Of(EquipSlot.Head) });
        var p = SetProgressCalculator.Compute(a, new OwnershipResolver([a, b]), o, new ProgressOptions(ArmoirePolicy.Exclude));
        Assert.Equal((PieceState.InOtherSet, CompletionState.Complete, 0), (p.Pieces[0].State, p.Completion, p.ToStore));
    }

    [Fact]
    [Trait("Spec", "R-320")]
    public void Two_sets_differing_by_one_piece_are_both_complete()
    {
        var a = new OutfitSet(10, "A", [new OutfitPiece(1, "Hat", EquipSlot.Head, GenderRestriction.Unisex), new OutfitPiece(2, "Coat", EquipSlot.Body, GenderRestriction.Unisex)]);
        var b = new OutfitSet(20, "B", [new OutfitPiece(1, "Hat", EquipSlot.Head, GenderRestriction.Unisex), new OutfitPiece(3, "Robe", EquipSlot.Body, GenderRestriction.Unisex)]);
        var o = new OwnershipSnapshot(
            dresser: [3],
            dresserSets: new Dictionary<uint, SlotMask> { [10] = SlotMask.Of(EquipSlot.Head).With(EquipSlot.Body) });
        var resolver = new OwnershipResolver([a, b]);
        Assert.Equal(CompletionState.Complete, SetProgressCalculator.Compute(a, resolver, o, ProgressOptions.Default).Completion);
        Assert.Equal(CompletionState.Complete, SetProgressCalculator.Compute(b, resolver, o, ProgressOptions.Default).Completion);
    }

    [Fact]
    [Trait("Spec", "R-326")]
    public void Copy_name_is_always_offered_for_an_item()
        => Assert.Equal([ItemAction.CopyName], ItemMenus.Entries(7, new ItemFacts(false, false), canOpen: false));
}

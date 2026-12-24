using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

internal static class SectionData
{
    public static CollectibleEntry Card(uint id, int order, byte rarity, bool owned = false)
        => new(new Collectible(CollectibleKind.TripleTriadCard, id, $"Card{id}", 0, order, rarity, [id]), owned, []);

    public static CollectibleEntry Roll(uint id, bool owned, RestorationState state, string? description = null)
        => new(new Collectible(CollectibleKind.Orchestrion, id, $"Roll{id}", 0, (int)id, 0, [id], [[100 + id]], description), owned, [],
            new Restoration(state, []));

    public static IReadOnlyList<ItemRow> Rows(CollectibleView view, ItemRowOptions options)
        => DisplayRows.Items(view, CollectibleQuery.Neutral, DisplayData.Describe, Language.English, options);

    public static string Detail(CollectibleEntry entry) => $"recipe of {entry.Item.Id}";
}

[Trait("Feature", "F28")]
public sealed class NativeSectionsTests
{
    [Fact]
    [Trait("Spec", "R-279")]
    public void Number_and_points_columns()
    {
        var view = FilterData.View(true, SectionData.Card(1, 12, 3), SectionData.Card(2, 7, 0));
        var rows = SectionData.Rows(view, new ItemRowOptions(Number: true, Points: true));
        // R-340 (decision F34): the stars have their own column.
        Assert.Equal(["7", "12"], rows.Select(r => r.Number));
        Assert.Equal([null, "★★★"], rows.Select(r => r.Stars));
        Assert.Equal(["0", "3"], rows.Select(r => r.Points));
        Assert.All(SectionData.Rows(view, new ItemRowOptions()), r => Assert.True(r.Number is null && r.Points is null));
    }

    [Fact]
    [Trait("Spec", "R-279")]
    public void Restoration_state_and_detail_in_the_tooltip()
    {
        var view = FilterData.View(true, SectionData.Roll(1, false, RestorationState.Partial, "A roll."), SectionData.Roll(2, false, RestorationState.None, "B."));
        var rows = SectionData.Rows(view, new ItemRowOptions(Restoration: true, RestorationDetail: SectionData.Detail));
        Assert.Equal([RestorationState.Partial, RestorationState.None], rows.Select(r => r.Restoration));
        Assert.Equal(["A roll.\n\nrecipe of 1", "B."], rows.Select(r => r.Tooltip));
    }

    [Fact]
    [Trait("Spec", "R-280")]
    public void Wish_star_states()
    {
        var view = FilterData.View(true, DisplayData.Entry(1, false), DisplayData.Entry(2, true), DisplayData.Entry(4, true), DisplayData.Entry(5, false));
        var wished = new HashSet<uint> { 4, 5 };
        var rows = SectionData.Rows(view, new ItemRowOptions(IsWished: wished.Contains));
        Assert.Equal([WishState.Off, WishState.None, WishState.On, WishState.On], rows.Select(r => r.Wish));
    }

    [Fact]
    [Trait("Spec", "R-281")]
    public void Achievement_warning_and_no_exclusion()
    {
        var view = new CollectibleView([], true, 0, 0, [], false, 3);
        Assert.Equal(
            [new Notice(Loc.Get(Language.English, Text.AchievementsNotLoaded), true)],
            DisplayRows.Notices(view, listLoaded: false, Language.English));
    }

    [Fact]
    [Trait("Spec", "R-282")]
    public void Wished_rows_follow_the_catalog_and_carry_their_section()
    {
        var view = FilterData.View(true, DisplayData.Entry(3, false), DisplayData.Entry(1, false), DisplayData.Entry(2, false, excluded: true));
        var rows = DisplayRows.WishedItems(view, new HashSet<uint> { 1, 2, 3 }, "Emote", "Emotes", DisplayData.Describe, Language.English, new ItemRowOptions());
        Assert.Equal([3u, 1u, 2u], rows.Select(r => r.Id));
        Assert.All(rows, r => Assert.True(r is { Section: "Emote", SectionLabel: "Emotes" }));
    }

    [Fact]
    [Trait("Spec", "R-282")]
    public void Wishlist_messages()
    {
        Assert.Equal(Loc.Get(Language.English, Text.WishlistNoCharacter), DisplayRows.WishlistMessage(false, 0, 0, Language.English));
        Assert.Equal(Loc.Get(Language.English, Text.WishlistEmpty), DisplayRows.WishlistMessage(true, 0, 0, Language.English));
        Assert.Null(DisplayRows.WishlistMessage(true, 2, 0, Language.English));
        Assert.Null(DisplayRows.WishlistMessage(true, 0, 1, Language.English));
    }

    [Property]
    [Trait("Spec", "R-280")]
    public bool Obtained_items_never_offer_a_star_unless_wished(byte[] seeds, bool known)
    {
        var view = FilterData.View(known, [.. (seeds ?? []).Select((b, i) => DisplayData.Entry((uint)i + 1, b % 2 == 0))]);
        var wished = (seeds ?? []).Select((b, i) => (b, i)).Where(x => x.b % 3 == 0).Select(x => (uint)x.i + 1).ToHashSet();
        var rows = SectionData.Rows(view, new ItemRowOptions(IsWished: wished.Contains));
        return rows.All(r => r.Wish == (wished.Contains(r.Id) ? WishState.On : known && r.Status == RowStatus.Owned ? WishState.None : WishState.Off));
    }
}

[Trait("Feature", "F28")]
[Trait("Category", "Adversarial")]
public sealed class NativeSectionsAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-279")]
    public void Owned_rolls_have_no_restoration_even_if_recorded()
    {
        var rows = SectionData.Rows(FilterData.View(true, SectionData.Roll(1, true, RestorationState.Complete, "x")),
            new ItemRowOptions(Restoration: true, RestorationDetail: SectionData.Detail));
        var row = Assert.Single(rows);
        Assert.Equal(RestorationState.None, row.Restoration);
        Assert.Equal("x", row.Tooltip);
    }

    [Fact]
    [Trait("Spec", "R-279")]
    public void Restoration_detail_without_description_has_no_leading_blank_line()
        => Assert.Equal("recipe of 1", Assert.Single(SectionData.Rows(FilterData.View(true, SectionData.Roll(1, false, RestorationState.Partial)),
            new ItemRowOptions(Restoration: true, RestorationDetail: SectionData.Detail))).Tooltip);

    [Fact]
    [Trait("Spec", "R-279")]
    public void Restoration_column_off_leaves_the_state_none()
        => Assert.Equal(RestorationState.None, Assert.Single(SectionData.Rows(FilterData.View(true, SectionData.Roll(1, false, RestorationState.Partial)), new ItemRowOptions())).Restoration);

    [Fact]
    [Trait("Spec", "R-280")]
    public void Star_depends_on_the_list_not_on_ownership_knowledge()
    {
        var rows = SectionData.Rows(FilterData.View(false, DisplayData.Entry(1, false)), new ItemRowOptions(IsWished: _ => false));
        Assert.Equal(WishState.Off, Assert.Single(rows).Wish); // unknown ownership: not "obtained", star offered when a list exists
        Assert.Equal(WishState.None, Assert.Single(SectionData.Rows(FilterData.View(true, DisplayData.Entry(1, false)), new ItemRowOptions())).Wish);
    }

    [Fact]
    [Trait("Spec", "R-281")]
    public void No_character_notice_and_no_achievement_warning_without_ownership()
    {
        var view = new CollectibleView([], false, 0, 0, []);
        Assert.Equal([new Notice(Loc.Get(Language.French, Text.NoCharacterCollectibles), false)], DisplayRows.Notices(view, listLoaded: false, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-281")]
    public void Other_sections_and_loaded_achievements_have_no_notice()
    {
        var view = new CollectibleView([], true, 0, 0, []);
        Assert.Empty(DisplayRows.Notices(view, listLoaded: null, Language.English));
        Assert.Empty(DisplayRows.Notices(view, listLoaded: true, Language.English));
    }

    [Fact]
    [Trait("Spec", "R-282")]
    public void Wished_ids_absent_from_the_catalog_are_ignored()
    {
        var rows = DisplayRows.WishedItems(FilterData.View(true, DisplayData.Entry(1, false)), new HashSet<uint> { 1, 99 }, "Emote", "Emotes", DisplayData.Describe, Language.English, new ItemRowOptions());
        Assert.Equal([1u], rows.Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "R-282")]
    public void Wished_rows_ignore_the_expansion_filter()
    {
        var rows = DisplayRows.WishedItems(FilterData.View(true, DisplayData.Entry(1, false), DisplayData.Entry(3, false)), new HashSet<uint> { 1, 3 }, "Emote", "Emotes",
            DisplayData.Describe, Language.English, new ItemRowOptions(FilterData.ExpansionOf, ExpansionChoice.Of(1)));
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    [Trait("Spec", "R-282")]
    public void Negative_counts_do_not_hide_the_empty_message()
        => Assert.Equal(Loc.Get(Language.English, Text.WishlistEmpty), DisplayRows.WishlistMessage(true, -1, -5, Language.English));

    [Fact]
    [Trait("Spec", "R-279")]
    public void Sources_are_untouched_by_columns()
    {
        var entry = new CollectibleEntry(new Collectible(CollectibleKind.Achievement, 1, "A", 0, 1, 10, [1]), false, [new SetSource("Quest", "x")]);
        Assert.Equal("Quest:x", Assert.Single(SectionData.Rows(FilterData.View(true, entry), new ItemRowOptions(Points: true))).Sources);
    }
}

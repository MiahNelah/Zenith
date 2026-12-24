using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F59Data
{
    public static ArmourRow Piece(uint id, EquipSlot slot = EquipSlot.Head, int level = 50, string? name = "x", uint icon = 1, bool legacy = false, params string[] jobs)
        => new(id, name == "x" ? $"p{id}" : name, icon, level, level + 10, slot, jobs, legacy);

    public static OutfitSet Set(uint id, params (uint Item, EquipSlot Slot)[] pieces)
        => new(id, $"s{id}", [.. pieces.Select(p => new OutfitPiece(p.Item, $"p{p.Item}", p.Slot, GenderRestriction.Unisex))]);

    public static ArmourCatalog Build(IEnumerable<ArmourRow> pieces, params OutfitSet[] sets) => Armours.Build(pieces, sets, ["Paladin", "Moine"], Language.French);

    public static Facet Type(this ArmourCatalog catalog) => catalog.Facets.Single(f => f.Id == FacetBuilder.TypeFacet);
}

[Trait("Feature", "F59")]
public sealed class F59Tests
{
    [Fact]
    [Trait("Spec", "R-641")]
    public void The_type_is_a_column_a_filter_and_a_grouping()
    {
        var c = F59Data.Build([F59Data.Piece(1, EquipSlot.Ring), F59Data.Piece(2, EquipSlot.Feet), F59Data.Piece(3), F59Data.Piece(4)]);
        Assert.Equal("Bague", c.Types[1]);
        Assert.Equal(["Tête", "Pieds", "Bague"], c.Type().Options.Select(o => o.Label)); // the game's order
        Assert.False(c.Type().GroupOnly);
        Assert.Contains(FacetBuilder.TypeFacet, Groupings.For(c.Facets, false));
        var rows = c.Rows.Select(r => new ItemRow(r.Id, 1, r.Name!, RowStatus.Missing, string.Empty, string.Empty)).ToList();
        Assert.Equal(["Tête (2)", "p3", "p4", "Pieds (1)", "p2", "Bague (1)", "p1"], Groupings.Rows(rows, c.Type(), Language.French).Select(r => r.Name));
    }

    [Fact]
    [Trait("Spec", "R-641")]
    public void The_type_goes_in_its_column()
    {
        var c = F59Data.Build([F59Data.Piece(1, EquipSlot.Body)]);
        var view = F44Data.View(CollectibleKind.Armour, c.Rows, c.Sources, new HashSet<uint>());
        var row = Assert.Single(DisplayRows.Items(view, new CollectibleQuery(), s => s.Label, Language.French, new ItemRowOptions { TypeOf = c.Types.GetValueOrDefault }));
        Assert.Equal("Torse", row.SectionLabel);
        Assert.Null(Assert.Single(DisplayRows.Items(view, new CollectibleQuery(), s => s.Label, Language.French)).SectionLabel);
    }

    [Fact]
    [Trait("Spec", "R-642")]
    public void Sources_tell_armour_accessories_and_legacy()
    {
        var c = F59Data.Build([F59Data.Piece(1), F59Data.Piece(2, EquipSlot.Necklace), F59Data.Piece(3, legacy: true)]);
        Assert.Equal(["Armour", "Accessories", "Legacy"], new uint[] { 1, 2, 3 }.Select(id => Assert.Single(c.Sources.Sets[id]).Category));
        Assert.Equal("Niv. 50, niv. d'objet 60", c.Sources.Sets[1][0].Label);
        Assert.Equal([FacetBuilder.TypeFacet, FacetBuilder.JobFacet, Weapons.LevelFacet, Armours.OutfitFacet], c.Facets.Select(f => f.Id));
    }

    [Fact]
    [Trait("Spec", "R-642")]
    public void A_piece_registered_in_a_set_is_held()
    {
        var sets = new[] { F59Data.Set(1, (10, EquipSlot.Head), (11, EquipSlot.Body)), F59Data.Set(2, (12, EquipSlot.Head)) };
        var owned = new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask> { [1] = SlotMask.Of(EquipSlot.Body) });
        Assert.Equal([11u], Armours.Registered(sets, owned));
    }

    [Fact]
    [Trait("Spec", "R-644")]
    public void A_piece_leads_to_its_first_set()
    {
        var c = F59Data.Build([F59Data.Piece(1), F59Data.Piece(2)], F59Data.Set(7, (1, EquipSlot.Head)), F59Data.Set(8, (1, EquipSlot.Head), (99, EquipSlot.Body)));
        Assert.Equal(7u, c.Sets[1]);
        Assert.False(c.Sets.ContainsKey(2));
        Assert.Contains(ItemAction.UnlockQuest, ItemMenus.KindActions(CollectibleKind.Armour, RowStatus.Missing, hasQuest: true));
        Assert.Empty(ItemMenus.KindActions(CollectibleKind.Armour, RowStatus.Missing));
    }

    [Fact]
    [Trait("Spec", "R-647")]
    public void Pieces_are_filtered_by_outfit_but_not_grouped()
    {
        var c = F59Data.Build([F59Data.Piece(1), F59Data.Piece(2), F59Data.Piece(3)], F59Data.Set(7, (2, EquipSlot.Head), (99, EquipSlot.Body)));
        uint[] Of(string key) => [.. c.Rows.Select(r => r.Id).Where(id => Facets.Matches(c.Facets, F44Data.Choose(Armours.OutfitFacet, key), id))];
        Assert.Equal([2u], Of(Armours.InOutfit));
        Assert.Equal([1u, 3u], Of(Armours.NoOutfit));
        Assert.Equal(["Dans une tenue", "Hors tenue"], c.Facets.Single(f => f.Id == Armours.OutfitFacet).Options.Select(o => o.Label));
        Assert.DoesNotContain(Armours.OutfitFacet, Groupings.For(c.Facets, false));
    }

    [Theory]
    [Trait("Spec", "R-648")]
    [InlineData(Groupings.None, false, true, true)]
    [InlineData(Groupings.Expansion, false, true, true)]
    [InlineData(FacetBuilder.JobFacet, false, true, true)]
    [InlineData(FacetBuilder.TypeFacet, false, false, true)]
    [InlineData(Groupings.State, false, true, false)]
    [InlineData(Groupings.State, true, true, true)] // relics: each stage has its own state
    public void A_column_repeated_by_the_grouping_disappears(string grouping, bool relics, bool type, bool state)
        => Assert.Equal((type, state), Groupings.Columns(grouping, relics));

    [Property]
    [Trait("Spec", "R-646")]
    public bool The_thumb_is_never_too_small_and_the_scrolling_is_the_same(ushort barSeed, uint contentSeed)
    {
        var bar = 100 + (barSeed * 37 % 900);
        var content = bar + 1 + (int)(contentSeed * 7919UL % 2_000_000); // FsCheck's small numbers spread over long lists
        var natural = bar - ScrollThumb.Travel(bar, content);
        if (ScrollThumb.Fit(bar, content) is not { } fit)
        {
            return natural >= ScrollThumb.Minimum;
        }

        return natural < ScrollThumb.Minimum && fit.Thumb == ScrollThumb.Minimum
               && fit.Content - fit.Bar == content - bar // same scrolling range
               && ScrollThumb.Travel(fit.Bar, fit.Content) == bar - fit.Thumb; // the thumb ends exactly at the end
    }

    [Fact]
    [Trait("Spec", "R-646")]
    public void Twenty_thousand_lines_keep_a_visible_thumb()
        => Assert.Equal(32, ScrollThumb.Fit(17 * 28, 20238 * 28)!.Thumb);
}

[Trait("Feature", "F59")]
[Trait("Category", "Adversarial")]
public sealed class F59AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-640")]
    public void Nameless_iconless_repeated_and_held_in_hand_items_are_left_out()
    {
        var c = F59Data.Build([
            F59Data.Piece(1), F59Data.Piece(1), F59Data.Piece(2, name: " "), F59Data.Piece(3, icon: 0), F59Data.Piece(0),
            F59Data.Piece(4, EquipSlot.MainHand), F59Data.Piece(5, EquipSlot.OffHand)]);
        Assert.Equal([1u], c.Rows.Select(r => r.Id));
        Assert.Equal([1u], c.Types.Keys);
    }

    [Fact]
    [Trait("Spec", "R-640")]
    public void Nothing_gives_nothing()
    {
        var c = F59Data.Build([]);
        Assert.Empty(c.Rows);
        Assert.Empty(c.Type().Options);
    }

    [Fact]
    [Trait("Spec", "R-642")]
    public void Absurd_levels_do_not_break_the_order()
    {
        var c = F59Data.Build([F59Data.Piece(1, level: int.MaxValue - 10), F59Data.Piece(2, level: -5), F59Data.Piece(3, level: 100)]);
        Assert.Equal([2u, 3u, 1u], c.Rows.OrderBy(r => r.Order).Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "R-642")]
    public void Unknown_registered_sets_give_nothing()
        => Assert.Empty(Armours.Registered([F59Data.Set(1, (10, EquipSlot.Head))], new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask> { [999] = SlotMask.Of(EquipSlot.Head) })));

    [Fact]
    [Trait("Spec", "R-642")]
    public void A_piece_without_job_is_kept_out_of_the_job_filter_only()
    {
        var c = F59Data.Build([F59Data.Piece(1), F59Data.Piece(2, jobs: "Moine")]);
        Assert.Equal(2, c.Rows.Count);
        Assert.Equal(["Moine"], c.Facets.Single(f => f.Id == FacetBuilder.JobFacet).Options.Select(o => o.Label));
    }

    [Theory]
    [Trait("Spec", "R-646")]
    [InlineData(0, 1000)]
    [InlineData(-5, 1000)]
    [InlineData(400, 0)]
    [InlineData(400, 400)] // nothing to scroll
    [InlineData(400, 300)]
    [InlineData(40, 100000)] // no room for a thumb and its travel
    [InlineData(400, 500)] // large thumb
    public void No_change_when_it_makes_no_sense(int bar, int content) => Assert.Null(ScrollThumb.Fit(bar, content));
}

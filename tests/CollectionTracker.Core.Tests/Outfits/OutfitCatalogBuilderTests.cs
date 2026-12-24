using CollectionTracker.Core.Outfits;
using FsCheck.Xunit;
using static CollectionTracker.Core.Tests.Outfits.CatalogTestData;

namespace CollectionTracker.Core.Tests.Outfits;

[Trait("Feature", "F1")]
public sealed class OutfitCatalogBuilderTests
{
    [Fact]
    [Trait("Spec", "R-03")]
    public void Builds_a_set_with_its_pieces_in_slot_order()
    {
        var rows = new[] { Row(100, (EquipSlot.Feet, 3), (EquipSlot.Head, 1), (EquipSlot.Body, 2)) };
        var lookup = Lookup(Gear(100, "Tenue"), Gear(1, "Bonnet"), Gear(2, "Tunique"), Gear(3, "Bottes"));

        var set = Assert.Single(OutfitCatalogBuilder.Build(rows, lookup));

        Assert.Equal(100u, set.SetId);
        Assert.Equal("Tenue", set.Name);
        Assert.Equal(new[] { EquipSlot.Head, EquipSlot.Body, EquipSlot.Feet }, set.Pieces.Select(p => p.Slot));
        Assert.Equal(new[] { "Bonnet", "Tunique", "Bottes" }, set.Pieces.Select(p => p.Name));
    }

    [Theory]
    [Trait("Spec", "R-07")]
    [InlineData(true, true, GenderRestriction.Unisex)]
    [InlineData(true, false, GenderRestriction.MaleOnly)]
    [InlineData(false, true, GenderRestriction.FemaleOnly)]
    [InlineData(false, false, GenderRestriction.Unisex)]
    public void Derives_gender_restriction_from_flags(bool male, bool female, GenderRestriction expected)
    {
        var set = Assert.Single(OutfitCatalogBuilder.Build(
            [Row(100, (EquipSlot.Body, 1))],
            Lookup(Gear(100), Gear(1, male: male, female: female))));

        Assert.Equal(expected, Assert.Single(set.Pieces).Restriction);
    }

    [Fact]
    [Trait("Spec", "I-04")]
    public void Sorts_sets_by_id()
    {
        var catalog = OutfitCatalogBuilder.Build(
            [Row(300, (EquipSlot.Body, 1)), Row(100, (EquipSlot.Body, 1)), Row(200, (EquipSlot.Body, 1))],
            Lookup(Gear(1), Gear(100), Gear(200), Gear(300)));

        Assert.Equal(new uint[] { 100, 200, 300 }, catalog.Select(s => s.SetId));
    }

    // ---- Properties (I-01 .. I-05) over random sheets -------------------------------------

    /// <summary>Deterministic pseudo-items: some unknown, some not equippable, varied genders.</summary>
    private static ItemInfo? PseudoLookup(uint id) => id switch
    {
        0 => null,
        _ when id % 5 == 0 => null,
        _ when id % 7 == 0 => new ItemInfo(id, "Gil", Equippable: false, true, true),
        _ => new ItemInfo(id, id % 4 == 0 ? "" : $"I{id}", Equippable: true, Male: id % 3 != 1, Female: id % 3 != 2),
    };

    private static List<RawSetRow> ToRows(byte[][] raw)
        => raw.Where(r => r is { Length: > 0 })
              .Select(r => new RawSetRow(
                  (uint)(r[0] % 16),
                  Enumerable.Range(0, EquipSlots.Count).Select(i => i + 1 < r.Length ? (uint)(r[i + 1] % 24) : 0u).ToArray()))
              .ToList();

    [Property]
    [Trait("Spec", "I-01")]
    public bool Every_set_has_an_id_and_pieces(byte[][] raw)
        => OutfitCatalogBuilder.Build(ToRows(raw), PseudoLookup).All(s => s.SetId != 0 && s.Pieces.Count >= 1);

    [Property]
    [Trait("Spec", "I-02")]
    public bool Slots_are_strictly_increasing(byte[][] raw)
        => OutfitCatalogBuilder.Build(ToRows(raw), PseudoLookup)
            .All(s => s.Pieces.Zip(s.Pieces.Skip(1)).All(pair => pair.First.Slot < pair.Second.Slot));

    [Property]
    [Trait("Spec", "I-03")]
    public bool Item_ids_are_distinct_within_a_set(byte[][] raw)
        => OutfitCatalogBuilder.Build(ToRows(raw), PseudoLookup)
            .All(s => s.Pieces.Select(p => p.ItemId).Distinct().Count() == s.Pieces.Count);

    [Property]
    [Trait("Spec", "I-04")]
    public bool Set_ids_are_unique_and_sorted(byte[][] raw)
    {
        var ids = OutfitCatalogBuilder.Build(ToRows(raw), PseudoLookup).Select(s => s.SetId).ToList();
        return ids.Zip(ids.Skip(1)).All(pair => pair.First < pair.Second);
    }

    [Property]
    [Trait("Spec", "I-05")]
    public bool Build_is_deterministic(byte[][] raw)
    {
        var rows = ToRows(raw);
        return Describe(OutfitCatalogBuilder.Build(rows, PseudoLookup)) == Describe(OutfitCatalogBuilder.Build(rows, PseudoLookup));
    }
}

[Trait("Feature", "F1")]
[Trait("Category", "Adversarial")]
public sealed class OutfitCatalogBuilderAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-01")]
    public void Set_id_zero_is_ignored_even_with_valid_pieces()
        => Assert.Empty(OutfitCatalogBuilder.Build([Row(0, (EquipSlot.Body, 1))], Lookup(Gear(1))));

    [Theory]
    [Trait("Spec", "R-02")]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(12)]
    public void Wrong_slot_count_is_rejected(int length)
        => Assert.Throws<ArgumentException>(() =>
            OutfitCatalogBuilder.Build([new RawSetRow(100, new uint[length])], Lookup(Gear(100))).ToList());

    [Fact]
    [Trait("Spec", "R-03")]
    public void Game_row_zero_with_gil_produces_nothing()
    {
        // Real data: row 0 of MirageStoreSetItem lists item 1 (Gil), which is not equippable.
        var gil = new ItemInfo(1, "Gil", Equippable: false, true, true);
        Assert.Empty(OutfitCatalogBuilder.Build([Row(0, (EquipSlot.MainHand, 1)), Row(100, (EquipSlot.MainHand, 1))], Lookup(gil, Gear(100))));
    }

    [Fact]
    [Trait("Spec", "R-05")]
    public void Set_whose_items_are_all_unknown_is_dropped()
        => Assert.Empty(OutfitCatalogBuilder.Build([Row(100, (EquipSlot.Head, 999), (EquipSlot.Body, 998))], Lookup(Gear(100))));

    [Fact]
    [Trait("Spec", "R-04")]
    public void Same_item_in_two_slots_keeps_the_first_slot_only()
    {
        var set = Assert.Single(OutfitCatalogBuilder.Build(
            [Row(100, (EquipSlot.Body, 7), (EquipSlot.Legs, 7), (EquipSlot.Head, 8))],
            Lookup(Gear(100), Gear(7), Gear(8))));

        Assert.Equal(new[] { (EquipSlot.Head, 8u), (EquipSlot.Body, 7u) }, set.Pieces.Select(p => (p.Slot, p.ItemId)));
    }

    [Fact]
    [Trait("Spec", "R-08")]
    public void Duplicate_set_ids_keep_the_first_row()
    {
        var set = Assert.Single(OutfitCatalogBuilder.Build(
            [Row(100, (EquipSlot.Head, 1)), Row(100, (EquipSlot.Body, 2))],
            Lookup(Gear(100), Gear(1), Gear(2))));

        Assert.Equal(1u, Assert.Single(set.Pieces).ItemId);
    }

    [Theory]
    [Trait("Spec", "R-06")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_or_blank_set_name_falls_back_to_id(string? name)
    {
        var set = Assert.Single(OutfitCatalogBuilder.Build(
            [Row(4242, (EquipSlot.Body, 1))],
            Lookup(new ItemInfo(4242, name, Equippable: false, true, true), Gear(1))));

        Assert.Equal("#4242", set.Name);
    }

    [Fact]
    [Trait("Spec", "R-06")]
    public void Set_item_absent_from_item_sheet_falls_back_to_id()
        => Assert.Equal("#77", Assert.Single(OutfitCatalogBuilder.Build([Row(77, (EquipSlot.Body, 1))], Lookup(Gear(1)))).Name);

    [Fact]
    public void Null_arguments_are_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => OutfitCatalogBuilder.Build(null!, Lookup()));
        Assert.Throws<ArgumentNullException>(() => OutfitCatalogBuilder.Build([], null!));
        Assert.Throws<ArgumentException>(() => OutfitCatalogBuilder.Build([new RawSetRow(1, null!)], Lookup()).ToList());
    }
}

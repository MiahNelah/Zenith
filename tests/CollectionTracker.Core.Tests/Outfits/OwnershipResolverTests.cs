using CollectionTracker.Core.Outfits;
using FsCheck.Xunit;
using static CollectionTracker.Core.Tests.Outfits.OwnershipTestData;

namespace CollectionTracker.Core.Tests.Outfits;

[Trait("Feature", "F3")]
public sealed class OwnershipResolverTests
{
    private static readonly OutfitSet Outfit = Set(100, P(1, EquipSlot.Head), P(2, EquipSlot.Body));
    private static readonly OwnershipResolver Resolver = new([Outfit]);
    private static readonly OutfitPiece Head = Outfit.Pieces[0];

    public static TheoryData<PieceState, OwnershipSnapshot> SingleSourceCases => new()
    {
        { PieceState.Registered, new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Head) }) },
        { PieceState.InArmoire, new OwnershipSnapshot(armoire: [1]) },
        { PieceState.InDresser, new OwnershipSnapshot(dresser: [1]) },
        { PieceState.InInventory, new OwnershipSnapshot(inventory: [1]) },
        { PieceState.InSaddlebag, new OwnershipSnapshot(saddlebag: [1]) },
        { PieceState.InRetainer, new OwnershipSnapshot(retainers: [1]) },
        { PieceState.Missing, OwnershipSnapshot.Empty },
    };

    [Theory]
    [MemberData(nameof(SingleSourceCases))]
    [Trait("Spec", "R-20")]
    public void Each_source_maps_to_its_state(PieceState expected, OwnershipSnapshot ownership)
        => Assert.Equal(expected, Resolver.Resolve(Outfit, Head, ownership));

    [Fact]
    [Trait("Spec", "R-20")]
    public void Priority_order_is_respected_when_every_source_has_the_item()
    {
        var everywhere = new OwnershipSnapshot(
            dresser: [1], armoire: [1], inventory: [1], saddlebag: [1], retainers: [1],
            dresserSets: new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Head) });

        Assert.Equal(PieceState.Registered, Resolver.Resolve(Outfit, Head, everywhere));
    }

    [Property]
    [Trait("Spec", "I-20")]
    public bool Resolution_is_total(byte[] d, byte[] a, byte[] i, byte[] s, byte[] r, ushort[] masks)
    {
        var resolver = new OwnershipResolver(SampleCatalog);
        var o = Snapshot(d, a, i, s, r, masks);
        return SampleCatalog.SelectMany(set => set.Pieces.Select(p => resolver.Resolve(set, p, o))).All(Enum.IsDefined);
    }

    [Property]
    [Trait("Spec", "I-21")]
    public bool Adding_an_item_never_degrades_a_piece(byte[] d, byte[] a, byte[] i, byte[] s, byte[] r, ushort[] masks, byte extra, byte sourceSeed)
    {
        var resolver = new OwnershipResolver(SampleCatalog);
        var before = Snapshot(d, a, i, s, r, masks);
        byte[] Add(byte[]? xs, int source) => sourceSeed % 5 == source ? [.. xs ?? [], extra] : xs ?? [];
        var after = Snapshot(Add(d, 0), Add(a, 1), Add(i, 2), Add(s, 3), Add(r, 4), masks);

        return SampleCatalog.All(set => set.Pieces.All(p => resolver.Resolve(set, p, after) <= resolver.Resolve(set, p, before)));
    }
}

[Trait("Feature", "F3")]
[Trait("Category", "Adversarial")]
public sealed class OwnershipResolverAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-21")]
    public void Hq_and_collectable_ids_are_recognised()
    {
        var set = Set(100, P(42, EquipSlot.Body));
        var resolver = new OwnershipResolver([set]);

        Assert.Equal(PieceState.InInventory, resolver.Resolve(set, set.Pieces[0], new OwnershipSnapshot(inventory: [1_000_042])));
        Assert.Equal(PieceState.InDresser, resolver.Resolve(set, set.Pieces[0], new OwnershipSnapshot(dresser: [500_042])));
    }

    [Fact]
    public void Shared_item_registered_in_another_set_is_reported_as_such()
    {
        var a = Set(100, P(7, EquipSlot.Feet));
        var b = Set(200, P(7, EquipSlot.Feet), P(8, EquipSlot.Body));
        var resolver = new OwnershipResolver([a, b]);
        var o = new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Feet) });

        Assert.Equal(PieceState.Registered, resolver.Resolve(a, a.Pieces[0], o));
        Assert.Equal(PieceState.InOtherSet, resolver.Resolve(b, b.Pieces[0], o));
        Assert.Equal(PieceState.Missing, resolver.Resolve(b, b.Pieces[1], o));
    }

    [Fact]
    public void Registered_mask_for_another_slot_does_not_count()
    {
        var set = Set(100, P(1, EquipSlot.Head), P(2, EquipSlot.Body));
        var o = new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Legs) });

        Assert.Equal(PieceState.Missing, new OwnershipResolver([set]).Resolve(set, set.Pieces[0], o));
    }

    [Fact]
    public void Garbage_high_bits_in_mask_are_ignored()
    {
        var mask = new SlotMask(0xFFFF);

        Assert.Equal(SlotMask.ValidBits, mask.Bits);
        Assert.False(mask.Contains((EquipSlot)11));
        Assert.False(mask.Contains((EquipSlot)255));
        Assert.Equal(mask, mask.With((EquipSlot)15));
    }

    [Fact]
    public void Set_unknown_to_the_resolver_still_resolves()
    {
        var stranger = Set(999, P(5, EquipSlot.Body));
        var resolver = new OwnershipResolver([Set(100, P(5, EquipSlot.Body))]);

        Assert.Equal(PieceState.InArmoire, resolver.Resolve(stranger, stranger.Pieces[0], new OwnershipSnapshot(armoire: [5])));
        Assert.Equal(PieceState.Missing, resolver.Resolve(stranger, stranger.Pieces[0], OwnershipSnapshot.Empty));
    }

    [Fact]
    public void Item_present_only_as_zero_or_offset_zero_is_not_owned()
    {
        // 0, 1 000 000 and 500 000 all normalise to "no item" and must not match anything.
        var set = Set(100, P(1, EquipSlot.Body));
        var o = new OwnershipSnapshot(inventory: [0, 1_000_000, 500_000]);

        Assert.Empty(o.Inventory);
        Assert.Equal(PieceState.Missing, new OwnershipResolver([set]).Resolve(set, set.Pieces[0], o));
    }

    [Fact]
    public void Duplicate_mask_keys_after_normalisation_are_merged()
    {
        var set = Set(100, P(1, EquipSlot.Head), P(2, EquipSlot.Body));
        var o = new OwnershipSnapshot(dresserSets: new Dictionary<uint, SlotMask>
        {
            [100] = SlotMask.Of(EquipSlot.Head),
            [1_000_100] = SlotMask.Of(EquipSlot.Body),
        });
        var resolver = new OwnershipResolver([set]);

        Assert.All(set.Pieces, p => Assert.Equal(PieceState.Registered, resolver.Resolve(set, p, o)));
    }

    [Fact]
    public void Null_arguments_are_rejected()
    {
        var set = Set(100, P(1, EquipSlot.Body));
        var resolver = new OwnershipResolver([set]);

        Assert.Throws<ArgumentNullException>(() => new OwnershipResolver(null!));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(null!, set.Pieces[0], OwnershipSnapshot.Empty));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(set, null!, OwnershipSnapshot.Empty));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(set, set.Pieces[0], null!));
    }
}

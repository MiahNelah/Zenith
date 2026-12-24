using CollectionTracker.Core.Outfits;

namespace CollectionTracker.Core.Tests.Outfits;

internal static class OwnershipTestData
{
    public static OutfitPiece P(uint itemId, EquipSlot slot, GenderRestriction restriction = GenderRestriction.Unisex)
        => new(itemId, $"Piece {itemId}", slot, restriction);

    public static OutfitSet Set(uint setId, params OutfitPiece[] pieces) => new(setId, $"Set {setId}", pieces);

    /// <summary>Fixed catalog with shared items (item 13 belongs to sets 10 and 20) used by property tests.</summary>
    public static IReadOnlyList<OutfitSet> SampleCatalog { get; } =
    [
        Set(10, P(11, EquipSlot.Head), P(12, EquipSlot.Body), P(13, EquipSlot.Feet)),
        Set(20, P(21, EquipSlot.Body, GenderRestriction.FemaleOnly), P(13, EquipSlot.Feet)),
        Set(30, P(31, EquipSlot.MainHand), P(32, EquipSlot.OffHand, GenderRestriction.MaleOnly), P(33, EquipSlot.Ring)),
        Set(40, P(41, EquipSlot.Head, GenderRestriction.MaleOnly)),
        Set(50, P(51, EquipSlot.Earrings), P(52, EquipSlot.Necklace), P(53, EquipSlot.Bracelets), P(54, EquipSlot.Ring)),
    ];

    /// <summary>Maps random bytes onto item ids of <see cref="SampleCatalog"/> (plus noise and quality offsets).</summary>
    private static IEnumerable<uint> Ids(byte[]? raw)
        => (raw ?? []).Select(b => (b % 6) switch
        {
            0 => 0u,
            1 => 1_000_000u + (uint)(10 + b % 50),
            2 => 500_000u + (uint)(10 + b % 50),
            _ => (uint)(10 + b % 50),
        });

    public static OwnershipSnapshot Snapshot(byte[]? dresser, byte[]? armoire, byte[]? inventory, byte[]? saddlebag, byte[]? retainers, ushort[]? masks)
    {
        var sets = new Dictionary<uint, SlotMask>();
        for (var i = 0; i < (masks?.Length ?? 0) && i < SampleCatalog.Count; i++)
        {
            sets[SampleCatalog[i].SetId] = new SlotMask(masks![i]);
        }

        return new OwnershipSnapshot(Ids(dresser), sets, Ids(armoire), Ids(inventory), Ids(saddlebag), Ids(retainers));
    }
}

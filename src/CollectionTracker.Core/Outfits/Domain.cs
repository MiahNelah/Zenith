namespace CollectionTracker.Core.Outfits;

/// <summary>Equipment slots of an outfit set, in <c>MirageStoreSetItem</c> column order (index = slot id).</summary>
public enum EquipSlot : byte
{
    MainHand = 0,
    OffHand = 1,
    Head = 2,
    Body = 3,
    Hands = 4,
    Legs = 5,
    Feet = 6,
    Earrings = 7,
    Necklace = 8,
    Bracelets = 9,
    Ring = 10,
}

public static class EquipSlots
{
    public const int Count = 11;

    public static IReadOnlyList<EquipSlot> All { get; } = Enum.GetValues<EquipSlot>();
}

public enum Gender : byte
{
    Male,
    Female,
}

public enum GenderRestriction : byte
{
    Unisex,
    MaleOnly,
    FemaleOnly,
}

/// <summary>One piece of an outfit set.</summary>
public sealed record OutfitPiece(uint ItemId, string Name, EquipSlot Slot, GenderRestriction Restriction);

/// <summary>An outfit set (a <c>MirageStoreSetItem</c> row). <see cref="SetId"/> is also the set's own item id.</summary>
public sealed record OutfitSet(uint SetId, string Name, IReadOnlyList<OutfitPiece> Pieces);

/// <summary>Raw sheet row: the set id and exactly <see cref="EquipSlots.Count"/> item ids (0 = empty).</summary>
public sealed record RawSetRow(uint SetId, IReadOnlyList<uint> SlotItemIds);

/// <summary>What the catalog builder needs to know about an item.</summary>
public sealed record ItemInfo(uint Id, string? Name, bool Equippable, bool Male, bool Female);

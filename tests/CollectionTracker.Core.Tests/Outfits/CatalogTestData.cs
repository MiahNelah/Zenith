using CollectionTracker.Core.Outfits;

namespace CollectionTracker.Core.Tests.Outfits;

/// <summary>Helpers to describe sheet rows and items concisely.</summary>
internal static class CatalogTestData
{
    public static RawSetRow Row(uint setId, params (EquipSlot Slot, uint ItemId)[] pieces)
    {
        var items = new uint[EquipSlots.Count];
        foreach (var (slot, id) in pieces)
        {
            items[(int)slot] = id;
        }

        return new RawSetRow(setId, items);
    }

    public static ItemInfo Gear(uint id, string? name = null, bool male = true, bool female = true)
        => new(id, name ?? $"Item {id}", Equippable: true, male, female);

    public static Func<uint, ItemInfo?> Lookup(params ItemInfo[] items)
    {
        var map = items.ToDictionary(i => i.Id);
        return id => map.GetValueOrDefault(id);
    }

    /// <summary>A structural projection: records holding lists do not compare by value.</summary>
    public static string Describe(IEnumerable<OutfitSet> catalog)
        => string.Join(
            "\n",
            catalog.Select(s => $"{s.SetId}:{s.Name}=" + string.Join(",", s.Pieces.Select(p => $"{p.Slot}/{p.ItemId}/{p.Restriction}/{p.Name}"))));
}

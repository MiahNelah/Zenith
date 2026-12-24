namespace CollectionTracker.Core.Outfits;

/// <summary>Spec F1: builds the outfit catalog from raw sheet rows.</summary>
public static class OutfitCatalogBuilder
{
    public static IReadOnlyList<OutfitSet> Build(IEnumerable<RawSetRow> rows, Func<uint, ItemInfo?> lookup)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(lookup);

        var sets = new SortedDictionary<uint, OutfitSet>();
        foreach (var row in rows)
        {
            if (row.SlotItemIds is null || row.SlotItemIds.Count != EquipSlots.Count)
            {
                throw new ArgumentException(
                    $"Set {row.SetId}: expected {EquipSlots.Count} slot item ids, got {row.SlotItemIds?.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "null"}.",
                    nameof(rows));
            }

            if (row.SetId == 0 || sets.ContainsKey(row.SetId)) // R-01, R-08
            {
                continue;
            }

            var pieces = BuildPieces(row.SlotItemIds, lookup);
            if (pieces.Count == 0) // R-05
            {
                continue;
            }

            sets.Add(row.SetId, new OutfitSet(row.SetId, SetName(row.SetId, lookup), pieces));
        }

        return [.. sets.Values];
    }

    private static List<OutfitPiece> BuildPieces(IReadOnlyList<uint> slotItemIds, Func<uint, ItemInfo?> lookup)
    {
        var pieces = new List<OutfitPiece>(EquipSlots.Count);
        var seen = new HashSet<uint>();
        for (var slot = 0; slot < EquipSlots.Count; slot++)
        {
            var itemId = slotItemIds[slot];
            if (itemId == 0 || lookup(itemId) is not { Equippable: true } item || !seen.Add(itemId)) // R-03, R-04
            {
                continue;
            }

            pieces.Add(new OutfitPiece(itemId, Collectibles.Names.Capitalize(item.Name) ?? string.Empty, (EquipSlot)slot, Restriction(item)));
        }

        return pieces;
    }

    private static string SetName(uint setId, Func<uint, ItemInfo?> lookup) // R-06
        => lookup(setId)?.Name is { } name && !string.IsNullOrWhiteSpace(name) ? Collectibles.Names.Capitalize(name)! : $"#{setId}"; // R-300

    private static GenderRestriction Restriction(ItemInfo item) => (item.Male, item.Female) switch // R-07
    {
        (true, false) => GenderRestriction.MaleOnly,
        (false, true) => GenderRestriction.FemaleOnly,
        _ => GenderRestriction.Unisex,
    };
}

namespace CollectionTracker.Core.Outfits;

/// <summary>Spec F3: resolves the state of one piece of one set.</summary>
public sealed class OwnershipResolver
{
    /// <summary>item id → every (set, slot) of the catalog where that item appears.</summary>
    private readonly Dictionary<uint, List<(uint SetId, EquipSlot Slot)>> occurrences = [];

    public OwnershipResolver(IReadOnlyList<OutfitSet> catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        foreach (var set in catalog)
        {
            foreach (var piece in set.Pieces)
            {
                if (!occurrences.TryGetValue(piece.ItemId, out var list))
                {
                    occurrences[piece.ItemId] = list = [];
                }

                list.Add((set.SetId, piece.Slot));
            }
        }
    }

    public PieceState Resolve(OutfitSet set, OutfitPiece piece, OwnershipSnapshot ownership)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(piece);
        ArgumentNullException.ThrowIfNull(ownership);

        var id = piece.ItemId;
        if (ownership.RegisteredSlots(set.SetId).Contains(piece.Slot))
        {
            return PieceState.Registered;
        }

        if (ownership.Armoire.Contains(id))
        {
            return PieceState.InArmoire;
        }

        if (ownership.Dresser.Contains(id))
        {
            return PieceState.InDresser;
        }

        if (IsRegisteredElsewhere(set.SetId, id, ownership))
        {
            return PieceState.InOtherSet;
        }

        if (ownership.Inventory.Contains(id))
        {
            return PieceState.InInventory;
        }

        if (ownership.Saddlebag.Contains(id))
        {
            return PieceState.InSaddlebag;
        }

        return ownership.Retainers.Contains(id) ? PieceState.InRetainer : PieceState.Missing;
    }

    private bool IsRegisteredElsewhere(uint setId, uint itemId, OwnershipSnapshot ownership)
        => occurrences.TryGetValue(itemId, out var list)
           && list.Exists(o => o.SetId != setId && ownership.RegisteredSlots(o.SetId).Contains(o.Slot));
}

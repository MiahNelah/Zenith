namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec R-302: an Item row with its unlock action (ItemAction.Action), ItemAction.Data[0] and AdditionalData.</summary>
public sealed record ItemUnlockRow(uint ItemId, uint Action, uint Data0, uint AdditionalData);

/// <summary>Spec R-302: the item that unlocks each collectible.</summary>
public static class ItemUnlocks
{
    public const uint Companion = 853;
    public const uint Barding = 1013;
    public const uint Mount = 1322;
    public const uint UnlockLink = 2633;
    public const uint TripleTriadCard = 3357;
    public const uint Ornament = 20086;
    public const uint OrchestrionRoll = 25183;

    /// <summary>(kind, id) → smallest item id that unlocks it.</summary>
    public static IReadOnlyDictionary<(CollectibleKind Kind, uint Id), uint> Build(
        IEnumerable<ItemUnlockRow> rows, IReadOnlyDictionary<uint, IReadOnlyList<uint>> emotesOfLink, IReadOnlyDictionary<uint, uint> facewearStyleOfItem)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(emotesOfLink);
        ArgumentNullException.ThrowIfNull(facewearStyleOfItem);
        var map = new Dictionary<(CollectibleKind Kind, uint Id), uint>();
        void Add(CollectibleKind kind, uint id, uint item)
        {
            if (id != 0 && item != 0 && (!map.TryGetValue((kind, id), out var current) || item < current))
            {
                map[(kind, id)] = item;
            }
        }

        foreach (var row in rows)
        {
            switch (row.Action)
            {
                case Companion: Add(CollectibleKind.Minion, row.Data0, row.ItemId); break;
                case Barding: Add(CollectibleKind.Barding, row.Data0, row.ItemId); break; // R-472
                case Mount: Add(CollectibleKind.Mount, row.Data0, row.ItemId); break;
                case TripleTriadCard: Add(CollectibleKind.TripleTriadCard, row.AdditionalData, row.ItemId); break;
                case OrchestrionRoll: Add(CollectibleKind.Orchestrion, row.AdditionalData, row.ItemId); break;
                case Ornament: Add(CollectibleKind.FashionAccessory, row.Data0, row.ItemId); break;
                case UnlockLink:
                    Add(CollectibleKind.Hairstyle, row.Data0, row.ItemId);
                    foreach (var emote in emotesOfLink.GetValueOrDefault(row.Data0) ?? [])
                    {
                        Add(CollectibleKind.Emote, emote, row.ItemId);
                    }

                    break;
            }
        }

        foreach (var (item, style) in facewearStyleOfItem)
        {
            Add(CollectibleKind.Facewear, style, item);
        }

        return map;
    }
}

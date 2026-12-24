using System.Collections.Frozen;

namespace CollectionTracker.Core.Outfits;

/// <summary>Set of equipment slots, as an 11-bit field (bit i = slot i). Bits above 10 are discarded.</summary>
public readonly record struct SlotMask
{
    public const ushort ValidBits = (1 << EquipSlots.Count) - 1;

    public SlotMask(ushort bits) => Bits = (ushort)(bits & ValidBits);

    public ushort Bits { get; }

    public static SlotMask None => default;

    public static SlotMask Of(params ReadOnlySpan<EquipSlot> slots)
    {
        ushort bits = 0;
        foreach (var slot in slots)
        {
            bits |= (ushort)(1 << (int)slot);
        }

        return new SlotMask(bits);
    }

    public bool Contains(EquipSlot slot) => (uint)slot < EquipSlots.Count && (Bits & (1 << (int)slot)) != 0;

    public SlotMask With(EquipSlot slot) => (uint)slot < EquipSlots.Count ? new SlotMask((ushort)(Bits | (1 << (int)slot))) : this;
}

/// <summary>Where a piece stands, in priority order (spec F3): lower value = closer to done.</summary>
public enum PieceState : byte
{
    Registered,
    InArmoire,
    InDresser,
    InOtherSet,
    InInventory,
    InSaddlebag,
    InRetainer,
    Missing,
}

public enum OwnershipSource : byte
{
    Dresser,
    Armoire,
    Inventory,
    Saddlebag,
    Retainers,
}

/// <summary>R-414: one retainer's inventory and worn gear, with its name when known.</summary>
public sealed record RetainerHolding(string? Name, IReadOnlyCollection<uint> Stock, IReadOnlyCollection<uint> Gear);

/// <summary>Immutable view of everything the player owns. All item ids are normalised on construction (R-21).</summary>
public sealed class OwnershipSnapshot
{
    public static OwnershipSnapshot Empty { get; } = new();

    public OwnershipSnapshot(
        IEnumerable<uint>? dresser = null,
        IReadOnlyDictionary<uint, SlotMask>? dresserSets = null,
        IEnumerable<uint>? armoire = null,
        IEnumerable<uint>? inventory = null,
        IEnumerable<uint>? saddlebag = null,
        IEnumerable<uint>? retainers = null,
        IEnumerable<OwnershipSource>? unknownSources = null,
        IEnumerable<uint>? armory = null,
        IEnumerable<uint>? equipped = null,
        IEnumerable<uint>? gearsets = null,
        IEnumerable<uint>? retainerGear = null,
        IEnumerable<RetainerHolding>? retainerHoldings = null)
    {
        RetainerHoldings = [.. (retainerHoldings ?? []).Select(h => new RetainerHolding(h.Name, Normalized(h.Stock), Normalized(h.Gear)))];
        RetainerGear = Normalized(retainerGear);
        Gearsets = Normalized(gearsets);
        Dresser = Normalized(dresser);
        Armoire = Normalized(armoire);
        Bags = Normalized(inventory);
        Armory = Normalized(armory);
        Equipped = Normalized(equipped);
        Inventory = Bags.Concat(Armory).Concat(Equipped).ToFrozenSet(); // R-407: the union, for the outfits
        Saddlebag = Normalized(saddlebag);
        RetainerStock = Normalized(retainers);
        Retainers = RetainerStock.Concat(RetainerGear).ToFrozenSet(); // R-409: the union, for the outfits
        DresserSets = (dresserSets ?? FrozenDictionary<uint, SlotMask>.Empty)
            .GroupBy(kv => ItemIds.Normalize(kv.Key))
            .ToFrozenDictionary(g => g.Key, g => new SlotMask((ushort)g.Aggregate(0, (acc, kv) => acc | kv.Value.Bits)));
        UnknownSources = (unknownSources ?? []).ToFrozenSet();
    }

    public IReadOnlySet<uint> Dresser { get; }

    public IReadOnlyDictionary<uint, SlotMask> DresserSets { get; }

    public IReadOnlySet<uint> Armoire { get; }

    /// <summary>Bags, armory and equipped items together (spec F3).</summary>
    public IReadOnlySet<uint> Inventory { get; }

    /// <summary>R-407: the inventory bags alone.</summary>
    public IReadOnlySet<uint> Bags { get; }

    public IReadOnlySet<uint> Armory { get; }

    public IReadOnlySet<uint> Equipped { get; }

    /// <summary>R-408: items of the saved gearsets; not part of <see cref="Inventory"/>.</summary>
    public IReadOnlySet<uint> Gearsets { get; }

    public IReadOnlySet<uint> Saddlebag { get; }

    /// <summary>Retainer inventories and worn gear together (spec F3).</summary>
    public IReadOnlySet<uint> Retainers { get; }

    /// <summary>R-409: the retainer inventories alone.</summary>
    public IReadOnlySet<uint> RetainerStock { get; }

    /// <summary>R-414: each retainer apart (only from the cache), ids normalised.</summary>
    public IReadOnlyList<RetainerHolding> RetainerHoldings { get; }

    /// <summary>R-409: the gear the retainers wear.</summary>
    public IReadOnlySet<uint> RetainerGear { get; }

    /// <summary>Sources with neither a live reading nor a cached one (R-85).</summary>
    public IReadOnlySet<OwnershipSource> UnknownSources { get; }

    public SlotMask RegisteredSlots(uint setId) => DresserSets.GetValueOrDefault(setId);

    private static FrozenSet<uint> Normalized(IEnumerable<uint>? ids)
        => (ids ?? []).Select(ItemIds.Normalize).Where(id => id != 0).ToFrozenSet();
}

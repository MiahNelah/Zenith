namespace Zenith.Core.Overview;

/// <summary>Spec R-326: an entry of the item menu.</summary>
public enum ItemAction : byte
{
    TryOn,
    Recipe,
    CopyName,
    Open,
    Equip,
    Preview,
    Summon,
    Ride,
    Achievements,

    /// <summary>R-552.</summary>
    OpenDuty,
    UnlockQuest,

    /// <summary>R-565.</summary>
    Chain,

    /// <summary>R-630.</summary>
    Compare,

    /// <summary>R-1070: the entries of the game's own menu.</summary>
    Related,
    Materials,
    Gather,
    Owned,
    Link,

    /// <summary>R-1710: all the pieces of an outfit.</summary>
    TryOnAll,
}

/// <summary>Spec R-326: what the game data says about an item.</summary>
public sealed record ItemFacts(bool Equippable, bool Craftable)
{
    /// <summary>R-630: worn gear, compared with what the character wears.</summary>
    public bool Comparable { get; init; }

    /// <summary>R-1070: an item of the game, a material of a recipe, found in a gathering or fishing log.</summary>
    public bool Known { get; init; }

    public bool Material { get; init; }

    public bool Gathered { get; init; }

    /// <summary>R-1070: which log has it, the gathering one for neither.</summary>
    public bool Fished { get; init; }

    public bool Speared { get; init; }

    /// <summary>R-1710: the pieces of an outfit, none for another item.</summary>
    public IReadOnlyList<uint> Pieces { get; init; } = [];

    /// <summary>R-1070: its first recipe, 0 for none.</summary>
    public uint Recipe { get; init; }
}

/// <summary>Spec R-326.</summary>
public static class ItemMenus
{
    /// <summary>R-360: the actions of a collectible kind.</summary>
    public static IReadOnlyList<ItemAction> KindActions(Collectibles.CollectibleKind kind, RowStatus status, bool inDutyFinder = true, bool hasQuest = false) => kind switch
    {
        Collectibles.CollectibleKind.Title => [ItemAction.Achievements],
        Collectibles.CollectibleKind.Minion when status == RowStatus.Owned => [ItemAction.Summon],
        Collectibles.CollectibleKind.Mount when status == RowStatus.Owned => [ItemAction.Ride],
        Collectibles.CollectibleKind.Quest => [ItemAction.Chain, ItemAction.CopyName], // R-565
        Collectibles.CollectibleKind.Armour when hasQuest => [ItemAction.UnlockQuest], // R-644: its outfit
        Collectibles.CollectibleKind.Fate or Collectibles.CollectibleKind.Fish or Collectibles.CollectibleKind.Vista or Collectibles.CollectibleKind.Leve
            or Collectibles.CollectibleKind.BlueMagic or Collectibles.CollectibleKind.Beast or Collectibles.CollectibleKind.TripleTriadCard or Collectibles.CollectibleKind.Monster or Collectibles.CollectibleKind.Npc
            when hasQuest => [ItemAction.UnlockQuest], // R-699: the map
        _ when hasQuest && Collectibles.Areas.Kinds.Contains(kind) => [ItemAction.UnlockQuest],
        _ when Collectibles.Duties.IsDuty(kind) =>
        [
            .. (inDutyFinder && status is RowStatus.Owned or RowStatus.Available) ? new[] { ItemAction.OpenDuty } : [], // R-552
            .. hasQuest ? new[] { ItemAction.UnlockQuest } : [], // R-612
        ],
        _ => [],
    };

    /// <summary>R-353: an accessory is equipped only when its line is obtained and the game says it is owned.</summary>
    public static bool CanEquip(RowStatus status, bool ownedInGame) => status == RowStatus.Owned && ownedInGame;

    /// <summary>Equip (owned fashion accessory), try on (equippable), recipe (craftable), copy the name: only for a real item; then "open" when offered.</summary>
    public static IReadOnlyList<ItemAction> Entries(uint itemId, ItemFacts facts, bool canOpen, bool canEquip = false, bool canPreview = false, IReadOnlyList<ItemAction>? kindActions = null)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var entries = new List<ItemAction>();
        if (canPreview)
        {
            entries.Add(ItemAction.Preview); // R-356: a portrait frame
        }

        if (canEquip)
        {
            entries.Add(ItemAction.Equip); // R-337: an owned fashion accessory
        }

        entries.AddRange(kindActions ?? []); // R-360

        if (itemId != 0)
        {
            if (facts.Pieces.Count > 0)
            {
                entries.Add(ItemAction.TryOnAll);
            }

            if (facts.Equippable)
            {
                entries.Add(ItemAction.TryOn);
            }

            if (facts.Comparable)
            {
                entries.Add(ItemAction.Compare);
            }

            if (facts.Craftable)
            {
                entries.Add(ItemAction.Recipe);
            }

            entries.AddRange(facts.Material ? [ItemAction.Related] : (ItemAction[])[]); // R-1070
            entries.AddRange(facts.Recipe != 0 ? [ItemAction.Materials] : (ItemAction[])[]);
            entries.AddRange(facts.Gathered ? [ItemAction.Gather] : (ItemAction[])[]);
            entries.AddRange(facts.Known ? [ItemAction.Owned, ItemAction.Link] : (ItemAction[])[]);
            entries.Add(ItemAction.CopyName);
        }

        if (canOpen)
        {
            entries.Add(ItemAction.Open);
        }

        return entries;
    }
}

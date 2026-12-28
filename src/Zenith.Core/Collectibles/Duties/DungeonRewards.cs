using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

/// <summary>What a variant or a deep dungeon gives, by Item rows. <see cref="Name"/>: as the English texts write it.</summary>
/// <param name="Currencies">R-1850: what it gives to pay with.</param>
/// <param name="Sacks">R-1852: the treasures of a deep dungeon, to have appraised.</param>
public sealed record DungeonGifts(string Name, IReadOnlyList<uint> Currencies, IReadOnlyList<uint> Sacks);

/// <summary>Spec F195. No sheet of the game says it: the currencies and the sacks are named after their dungeon, or stand beside those that are.</summary>
public static class DungeonRewards
{
    /// <summary>By the first ContentFinderCondition row of a dungeon.</summary>
    private static readonly Dictionary<uint, DungeonGifts> Known = new()
    {
        [174] = new("Palace of the Dead", [15422, 23165], [16170, 16171, 16172, 16173]),
        [540] = new("Heaven-on-High", [23164, 23177, 23166], [23223, 23224, 23225]),
        [897] = new("Eureka Orthos", [38941, 38942, 38943], [38945, 38946, 38947]),
        [1032] = new("Pilgrim's Traverse", [46186, 46187, 46263, 47098], [47104, 47105, 47106, 47742]),
        [868] = new("Sil'dihn Subterrane", [38533, 38534, 38535], []), // the criterion versions included
        [945] = new("Mount Rokkon", [39884, 39885, 39886], []),
        [961] = new("Aloalo Island", [41078, 41079, 41080], []),
        [1066] = new("Merchant's Tale", [50434, 50847, 49125], []),
    };

    public static IEnumerable<DungeonGifts> All => Known.Values;

    /// <summary>Null for a duty that is not such a dungeon, or that is newer than the plugin.</summary>
    public static DungeonGifts? Of(DutyRow duty)
    {
        ArgumentNullException.ThrowIfNull(duty);
        return duty.Contents.Append(duty.Id).Select(d => Known.GetValueOrDefault(d)).FirstOrDefault(g => g is not null);
    }

    /// <summary>R-1852: whether an English source says that a dungeon gives something itself; an achievement or a price does not.</summary>
    public static bool Gives(DungeonGifts dungeon, SetSource source)
    {
        ArgumentNullException.ThrowIfNull(dungeon);
        ArgumentNullException.ThrowIfNull(source);
        return source.Category is "Deep Dungeon" or "V&C Dungeon" && source.Label.Contains(dungeon.Name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The loot already known, what else is found inside, then what is bought; each item once.</summary>
    /// <param name="contents">What a sack holds: not repeated beside it.</param>
    public static IReadOnlyList<LootGroup> Merge(IReadOnlyList<LootGroup> won, IEnumerable<uint> inside, IEnumerable<uint> bought, Func<uint, IReadOnlyList<uint>> contents)
    {
        ArgumentNullException.ThrowIfNull(won);
        ArgumentNullException.ThrowIfNull(inside);
        ArgumentNullException.ThrowIfNull(contents);
        var seen = won.SelectMany(g => g.Items).ToHashSet();
        var found = inside.Where(i => i != 0 && seen.Add(i)).ToList();
        var held = seen.SelectMany(contents).ToHashSet();
        found.RemoveAll(held.Contains);
        List<uint> goods = [.. bought.Where(i => i != 0 && seen.Add(i))];
        var others = won.Where(g => g.Fight == Loot.Elsewhere).SelectMany(g => g.Items).Concat(found).ToList();
        return
        [
            .. won.Where(g => g.Fight != Loot.Elsewhere),
            .. others.Count == 0 ? (IEnumerable<LootGroup>)[] : [new LootGroup(Loot.Elsewhere, [], others)],
            .. goods.Count == 0 ? (IEnumerable<LootGroup>)[] : [new LootGroup(Loot.Bought, [], goods)],
        ];
    }

    /// <summary>R-1850: the outfits that can be had whole.</summary>
    /// <param name="sets">Each with its pieces.</param>
    public static IReadOnlyList<uint> Whole(IEnumerable<(uint Set, IReadOnlyList<uint> Pieces)> sets, IReadOnlySet<uint> goods)
    {
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(goods);
        return [.. sets.Where(s => s.Pieces.Count > 0 && s.Pieces.All(goods.Contains)).Select(s => s.Set)];
    }
}

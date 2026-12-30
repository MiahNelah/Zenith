using System.Globalization;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

/// <summary>R-720: an item; <see cref="Type"/> and <see cref="TypeName"/>: its category in the game, <see cref="TypeOrder"/> the game's order of these.</summary>
public sealed record MiscRow(uint Id, string? Name, uint Icon, uint Type, string? TypeName, int TypeOrder, int ItemLevel, bool Retired = false)
{
    /// <summary>R-1221: when its category does not say its tab.</summary>
    public CollectibleKind? Tab { get; init; }

    /// <summary>R-821, R-822: no longer in the game, in no tab.</summary>
    public bool Gone { get; init; }
}

/// <summary><see cref="Types"/>: what the type column shows.</summary>
public sealed record MiscCatalog(IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyList<Facet> Facets, IReadOnlyDictionary<uint, string> Types);

/// <summary>Spec F68.</summary>
public static class MiscItems
{
    public const string Item = "Item";

    /// <summary>R-723: the source of what no longer exists.</summary>
    public const string Obsolete = "Obsolete";

    /// <summary>R-723.</summary>
    public static IReadOnlySet<string> DefaultExclusion { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Obsolete };

    private static readonly HashSet<string> MonsterExclusion = new(StringComparer.OrdinalIgnoreCase) { Monsters.NameOnly };
    private static readonly HashSet<string> NpcExclusion = new(StringComparer.OrdinalIgnoreCase) { Npcs.NameOnly };

    /// <summary>R-723: the game's category of the same name.</summary>
    public const uint ObsoleteType = 39;

    /// <summary>R-755: ItemUICategory row.</summary>
    public const uint Seafood = 47;

    /// <summary>R-723, R-761: what a tab leaves out until the player says otherwise.</summary>
    public static IReadOnlySet<string> ExclusionOf(CollectibleKind kind)
        => Kinds.Contains(kind) ? DefaultExclusion : kind == CollectibleKind.Monster ? MonsterExclusion : kind == CollectibleKind.Npc ? NpcExclusion : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>R-753: whether the uses of an item of this type are worth a page.</summary>
    public static bool HasUses(uint type) => type is not (MateriaType or SoulCrystalType) && KindOf(type) is not (CollectibleKind.Dye or CollectibleKind.Vessel or CollectibleKind.Gardening) and { } kind && !Furnishings.Contains(kind);

    /// <summary>R-1290: whether the map says more than the sources, which have the place of each merchant.</summary>
    public static bool HasSpots(uint type) => KindOf(type) is not (CollectibleKind.Currency or CollectibleKind.Gardening or CollectibleKind.Dye or CollectibleKind.Materia or CollectibleKind.Tackle) and { } kind && !Furnishings.Contains(kind);

    /// <summary>R-1292: in no tab of their own since F127.</summary>
    public const uint SoulCrystalType = 62;

    /// <summary>R-1260: the first one has what is in none of the others.</summary>
    public static IReadOnlyList<CollectibleKind> Furnishings { get; } = [CollectibleKind.Furnishing, CollectibleKind.HouseExterior, CollectibleKind.HouseInterior, CollectibleKind.OutdoorFurnishing, CollectibleKind.Tabletop, CollectibleKind.WallMounted, CollectibleKind.Painting];

    private const uint Demimateria = 83;

    /// <summary>R-1280: whether desynthesis has a page for this type of item. What is only obtained by it is told by the sources.</summary>
    public static bool IsDesynthesized(uint type) => type == Demimateria || (type != SoulCrystalType && KindOf(type) is not (CollectibleKind.Tackle or CollectibleKind.Currency or CollectibleKind.Vessel
        or CollectibleKind.Gardening or CollectibleKind.Dye or CollectibleKind.Materia or CollectibleKind.Painting));

    /// <summary>R-1280.</summary>
    public static bool IsReduced(uint type) => type != Demimateria && IsDesynthesized(type) && KindOf(type) != CollectibleKind.Consumable && !Furnishings.Contains(KindOf(type));

    private const uint MateriaType = 58; // 83: demimateria, which recipes ask for

    /// <summary>R-821: every rank of the lines that lost one.</summary>
    public static IReadOnlySet<uint> GoneMateria(IEnumerable<IReadOnlyList<(uint Id, bool Lost)>> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return lines.Select(l => l.Where(r => r.Id != 0).ToList()).Where(l => l.Exists(r => r.Lost)).SelectMany(l => l).Select(r => r.Id).ToHashSet();
    }

    /// <summary>R-822.</summary>
    /// <param name="group">The FilterGroup of the item.</param>
    public static bool IsGoneDye(uint id, uint type, uint group) => KindOf(type) == CollectibleKind.Dye && (group == FormerDyes || id is >= 5814 and <= 5820); // the pigments of one colour

    private const uint FormerDyes = 60;

    /// <summary>R-720: the tabs, in their order.</summary>
    public static IReadOnlyList<CollectibleKind> Kinds { get; } =
    [
        CollectibleKind.Material,
        CollectibleKind.Consumable,
        .. Furnishings,
        CollectibleKind.Gardening,
        CollectibleKind.Vessel,
        CollectibleKind.Materia,
        CollectibleKind.Dye,
        CollectibleKind.Coffer,
        CollectibleKind.TreasureMap,
        CollectibleKind.Misc,
        CollectibleKind.OtherMisc,
        CollectibleKind.Currency,
        CollectibleKind.Tackle, // R-1221: under the fish
        CollectibleKind.FadedRoll, // under the orchestrion
        CollectibleKind.PortraitKit, // R-1632: under the portraits
    ];

    /// <summary>R-720: the tab of a type (ItemUICategory row).</summary>
    public static CollectibleKind KindOf(uint type) => type switch
    {
        45 or (>= 48 and <= 54) or 56 or 59 or 60 => CollectibleKind.Material, // ingredient, stone to reagent, part, crystal, catalyst
        44 or 46 => CollectibleKind.Consumable, // medicine, meal
        >= 64 and <= 72 => CollectibleKind.HouseExterior, // permit to fence
        >= 73 and <= 75 => CollectibleKind.HouseInterior, // wallpaper, floor, light
        76 => CollectibleKind.OutdoorFurnishing,
        78 => CollectibleKind.Tabletop,
        79 => CollectibleKind.WallMounted,
        95 => CollectibleKind.Painting,
        57 or 77 or 80 => CollectibleKind.Furnishing, // furnishing, table, rug
        58 or 83 => CollectibleKind.Materia,
        55 => CollectibleKind.Dye,
        Seafood => CollectibleKind.Fish, // R-755
        82 => CollectibleKind.Gardening,
        33 => CollectibleKind.Tackle, // R-1221
        63 => CollectibleKind.OtherMisc,
        94 => CollectibleKind.FadedRoll,
        100 => CollectibleKind.Currency,
        (>= 90 and <= 93) or (>= 101 and <= 104) => CollectibleKind.Vessel,
        _ => CollectibleKind.Misc,
    };

    /// <summary>R-720: every tab.</summary>
    public static IReadOnlyDictionary<CollectibleKind, MiscCatalog> BuildAll(IEnumerable<MiscRow> items, IReadOnlySet<uint> taken, Func<uint, IEnumerable<OriginKind>> kindsOf, Language language)
    {
        var byKind = items.ToLookup(i => i.Tab ?? KindOf(i.Type));
        return Kinds.ToDictionary(k => k, k =>
        {
            var tab = Build(byKind[k], taken, kindsOf, language);
            return k is not (CollectibleKind.Materia or CollectibleKind.Dye) ? tab
                : tab with { Facets = [.. tab.Facets.Select(f => f.Id == Origins.OriginFacet ? f with { FilterOnly = false, NotGroup = Origins.Unknown } : f)] }; // R-777
        });
    }

    /// <param name="taken">The items of the other tabs.</param>
    public static MiscCatalog Build(IEnumerable<MiscRow> items, IReadOnlySet<uint> taken, Func<uint, IEnumerable<OriginKind>> kindsOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(taken);
        ArgumentNullException.ThrowIfNull(kindsOf);
        var all = items.Where(i => !i.Gone && i.Id != 0 && i.Icon != 0 && !string.IsNullOrWhiteSpace(i.Name) && !taken.Contains(i.Id)).DistinctBy(i => i.Id)
            .OrderBy(i => i.TypeOrder).ThenBy(i => i.Type).ThenBy(i => i.ItemLevel).ThenBy(i => i.Id).ToList();
        var typed = all.Where(i => !string.IsNullOrWhiteSpace(i.TypeName)).ToList();
        List<FacetOption> types = [.. typed.Where(r => r.Type != ObsoleteType).DistinctBy(r => r.Type).Select(r => new FacetOption(Key(r.Type), r.TypeName!.Trim()))];
        return new MiscCatalog(
            [.. all.Select((r, i) => new RawCollectible(r.Id, r.Name, r.Icon, i + 1))],
            new SourceMetadata(all.ToDictionary(r => r.Id, r => (IReadOnlyList<SetSource>)[new SetSource(r.Retired || r.Type == ObsoleteType ? Obsolete : Item, Origins.Ways(kindsOf(r.Id), language))])),
            [
                .. types.Count > 1 ? (Facet[])[new Facet(FacetBuilder.TypeFacet, Text.FacetType, types, typed.ToDictionary(r => r.Id, r => (IReadOnlyList<string>)[Key(r.Type)]))] : [], // R-721
                Origins.Facet(all.Select(r => r.Id), kindsOf, language), // R-691
            ],
            typed.ToDictionary(r => r.Id, r => r.TypeName!.Trim()));

    }

    private static string Key(uint type) => type.ToString(CultureInfo.InvariantCulture);
}

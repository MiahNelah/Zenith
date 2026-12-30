using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using Zenith.Core.Search;
using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

public enum CollectibleKind : byte
{
    Minion,
    Mount,
    TripleTriadCard,
    Emote,
    Hairstyle,
    Orchestrion,
    PortraitFrame,
    FashionAccessory,
    Facewear,
    BlueMagic,
    Beast,
    Achievement,
    Title,
    Fish, // F43, R-460
    Vista,
    Barding, // F44, R-471
    Leve,
    Dungeon, // F45
    Raid,
    Weapon, // F47
    Tool,

    /// <summary>R-540.</summary>
    Trial,

    /// <summary>R-560.</summary>
    Quest,

    /// <summary>R-640.</summary>
    Armour,

    /// <summary>R-650.</summary>
    Craft,

    /// <summary>R-696.</summary>
    Fate,

    /// <summary>R-720: the items of no other tab.</summary>
    Misc,
    Material,
    Consumable,
    Furnishing,
    Materia,
    Dye,

    /// <summary>R-756: no longer a tab; the saved settings name it.</summary>
    Tackle,
    Gardening,
    Vessel,

    /// <summary>R-760.</summary>
    Monster,

    /// <summary>R-1100.</summary>
    Npc,

    /// <summary>R-1180: no longer a tab, each content has its own; the saved settings name them.</summary>
    FieldOperation,
    SideContent, // a tab again since R-1250

    /// <summary>R-1220: a tab for each content.</summary>
    Diadem, // former name, in SideContent since R-1250
    Eureka,
    Bozja,
    OccultCrescent,
    Firmament, // former name, in SideContent since R-1250
    IslandSanctuary, // former name, in SideContent since R-1250
    CosmicExploration,

    /// <summary>R-1221.</summary>
    SoulCrystal, // former name, in Misc since R-1292
    Currency,
    Coffer,
    TreasureMap,
    OtherMisc,
    FadedRoll,

    /// <summary>R-1260: the furnishings, by kind.</summary>
    HouseExterior,
    HouseInterior,
    OutdoorFurnishing,
    Tabletop,
    WallMounted,
    Painting,

    /// <summary>F130.</summary>
    Voyage,

    /// <summary>F131.</summary>
    Event,

    /// <summary>F147.</summary>
    AetherCurrent,

    /// <summary>F148.</summary>
    Memento,

    /// <summary>F149.</summary>
    HuntingLog,

    /// <summary>F164.</summary>
    Delivery,

    /// <summary>F165.</summary>
    Tribe,

    /// <summary>F166.</summary>
    Job,

    /// <summary>F167: every duty, those of the tabs under it.</summary>
    Instance,

    /// <summary>F173.</summary>
    PortraitKit,

    /// <summary>F184: apart from the other raids.</summary>
    AllianceRaid,

    /// <summary>F188: apart from the other dungeons.</summary>
    VariantDungeon,
    DeepDungeon,

    /// <summary>F232: the dungeons where a treasure map leads.</summary>
    TreasureDungeon,
}

/// <summary>A raw sheet row (Companion, Mount, TripleTriadCard + Resident).</summary>
public sealed record RawCollectible(
    uint Id, string? Name, uint Icon, int Order, byte Rarity = 0, IReadOnlyList<IReadOnlyList<uint>>? Recipes = null, string? Description = null);

/// <summary>
/// A collectible; <see cref="Variants"/> are the sheet rows that unlock it (spec F12).
/// <see cref="Recipes"/>: item sets that can be crafted into it, e.g. faded orchestrion copies (spec F16); null means none.
/// </summary>
public sealed record Collectible(
    CollectibleKind Kind, uint Id, string Name, uint Icon, int Order, byte Rarity, IReadOnlyList<uint> Variants,
    IReadOnlyList<IReadOnlyList<uint>>? Recipes = null, string? Description = null)
{
    public IReadOnlyList<IReadOnlyList<uint>> RecipeList => Recipes ?? [];
}

/// <summary>Spec F12.</summary>
public static class CollectibleCatalogBuilder
{
    public static IReadOnlyList<Collectible> Build(CollectibleKind kind, IEnumerable<RawCollectible> rows, IReadOnlyDictionary<uint, uint>? variantOf = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        variantOf ??= new Dictionary<uint, uint>();

        var valid = new SortedDictionary<uint, RawCollectible>();
        foreach (var row in rows)
        {
            if (row.Id != 0 && !string.IsNullOrWhiteSpace(row.Name) && (row.Icon != 0 || kind is CollectibleKind.Title or CollectibleKind.Monster or CollectibleKind.Npc)) // R-110, R-111, R-112, R-294
            {
                valid.TryAdd(row.Id, row); // R-113
            }
        }

        // R-114: x points to a kept row other than itself.
        bool PointsToValid(uint x) => variantOf.TryGetValue(x, out var t) && t != x && valid.ContainsKey(t);
        bool IsMerged(uint x) => PointsToValid(x) && !PointsToValid(variantOf[x]);

        var variants = valid.Keys.Where(id => !IsMerged(id)).ToDictionary(id => id, id => new List<uint> { id });
        foreach (var id in valid.Keys.Where(IsMerged))
        {
            variants[variantOf[id]].Add(id);
        }

        return [.. variants
            .Select(kv =>
            {
                var row = valid[kv.Key];
                var ids = kv.Value.Order().ToList();
                var recipes = CraftRecipes.Normalize(ids.SelectMany(id => valid[id].Recipes ?? []));   // R-151
                return new Collectible(kind, ids[0], Names.Capitalize(row.Name!.Trim())!, row.Icon, row.Order, row.Rarity, ids, recipes.Count == 0 ? null : recipes, row.Description);
            })
            .OrderBy(c => c.Id)];
    }
}

public enum RestorationState : byte
{
    None,
    Partial,
    Complete,
}

/// <summary>A recipe ingredient (e.g. faded copy) held by the character, and where (spec R-152).</summary>
public sealed record HeldItem(uint ItemId, OwnershipSource Location);

public sealed record Restoration(RestorationState State, IReadOnlyList<HeldItem> Held)
{
    public static Restoration None { get; } = new(RestorationState.None, []);
}

public sealed record CollectibleEntry(Collectible Item, bool Owned, IReadOnlyList<SetSource> Sources, Restoration? Restoration = null, bool Excluded = false, bool Available = false)
{
    /// <summary>R-652: false when the game does not remember this item's state.</summary>
    public bool Tracked { get; init; } = true;

    /// <summary>R-1114: the global filters that leave it out.</summary>
    public GlobalFilter Filters { get; init; }

    /// <summary>R-1121: the global rules by which it is not followed; <see cref="Owned"/> still tells the truth.</summary>
    public TrackingRule Rules { get; init; }

    /// <summary>R-1121: counts in the progress.</summary>
    public bool Followed => Tracked && Rules == TrackingRule.None;

    public Restoration RestorationOrNone => Restoration ?? Restoration.None;
}

public sealed record CollectibleView(
    IReadOnlyList<CollectibleEntry> Entries, bool Known, int Owned, int Total, IReadOnlyList<string> Categories, bool HoldingsKnown = false, int Excluded = 0)
{
    /// <summary>R-1114, R-1125.</summary>
    public GlobalEffects Effects { get; init; } = GlobalEffects.None;
}

/// <summary>Spec F13 (view).</summary>
public static class CollectibleViewBuilder
{
    /// <param name="isUnlocked">Unlock test for a sheet row id, or null when no character is loaded (R-121).</param>
    /// <param name="holdings">Items held by the character (spec F9), or null when unknown (R-153).</param>
    /// <param name="natureOf">R-1111: null when nothing more is known of an item.</param>
    /// <param name="rulesOf">R-1121: the global rules by which an item is not followed.</param>
    public static CollectibleView Build(IReadOnlyList<Collectible> catalog, Func<uint, bool>? isUnlocked, SourceMetadata metadata, OwnershipSnapshot? holdings = null, ContentExclusion? exclusion = null, Func<uint, bool>? isAvailable = null, Func<uint, bool>? isTracked = null,
        Func<uint, ItemNature?>? natureOf = null, Func<uint, TrackingRule>? rulesOf = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(metadata);

        var entries = new List<CollectibleEntry>(catalog.Count);
        foreach (var item in catalog)
        {
            var tracked = isTracked?.Invoke(item.Id) != false;                             // R-652
            var owned = tracked && isUnlocked is not null && item.Variants.Any(isUnlocked); // R-120, R-121
            var sources = item.Variants.SelectMany(metadata.For).Distinct().ToList();     // R-122
            var filters = exclusion?.Why(sources, natureOf?.Invoke(item.Id)) ?? GlobalFilter.None; // R-231, R-1111
            entries.Add(new CollectibleEntry(item, owned, sources, Restore(item, owned, holdings), filters != GlobalFilter.None,
                isUnlocked is not null && (owned || (isAvailable is not null && item.Variants.Any(isAvailable)))) { Tracked = tracked, Filters = filters, Rules = tracked && rulesOf is not null ? rulesOf(item.Id) : TrackingRule.None }); // R-483, R-1121
        }

        var counted = entries.Where(e => !e.Excluded).ToList();                            // R-232
        return new CollectibleView(
            entries,
            isUnlocked is not null,
            counted.Count(e => e.Owned && e.Followed),                                     // R-123
            counted.Count(e => e.Followed),
            CategoryFilter.Collect(counted.Select(e => e.Sources)),                        // R-124
            holdings is not null,
            entries.Count - counted.Count) { Effects = Effects(entries) };
    }

    /// <summary>R-512: the part of a view with only some items, counted again.</summary>
    public static CollectibleView Restrict(CollectibleView view, Func<uint, bool> keep)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(keep);
        var entries = view.Entries.Where(e => keep(e.Item.Id)).ToList();
        var counted = entries.Where(e => !e.Excluded).ToList(); // R-232
        return view with
        {
            Entries = entries,
            Owned = counted.Count(e => e.Owned && e.Followed),
            Total = counted.Count(e => e.Followed),
            Categories = CategoryFilter.Collect(counted.Select(e => e.Sources)),
            Excluded = entries.Count - counted.Count,
            Effects = Effects(entries),
        };
    }

    private static GlobalEffects Effects(IEnumerable<CollectibleEntry> entries) => GlobalEffects.Of(entries.Select(e => (e.Filters, e.Rules)));

    /// <summary>Spec R-152, R-153.</summary>
    private static Restoration Restore(Collectible item, bool owned, OwnershipSnapshot? holdings)
    {
        if (owned || holdings is null || item.RecipeList.Count == 0)
        {
            return Restoration.None;
        }

        var held = new List<HeldItem>();
        var complete = false;
        foreach (var recipe in item.RecipeList)
        {
            var all = true;
            foreach (var id in recipe)
            {
                var found = false;
                foreach (var (location, items) in Locations(holdings))
                {
                    if (items.Contains(id))
                    {
                        found = true;
                        var entry = new HeldItem(id, location);
                        if (!held.Contains(entry))
                        {
                            held.Add(entry);
                        }
                    }
                }

                all &= found;
            }

            complete |= all;
        }

        return held.Count == 0 ? Restoration.None
            : new Restoration(complete ? RestorationState.Complete : RestorationState.Partial, held);
    }

    private static IEnumerable<(OwnershipSource, IReadOnlySet<uint>)> Locations(OwnershipSnapshot holdings)
    {
        yield return (OwnershipSource.Inventory, holdings.Inventory);
        yield return (OwnershipSource.Saddlebag, holdings.Saddlebag);
        yield return (OwnershipSource.Retainers, holdings.Retainers);
    }
}

/// <summary>Spec R-541 to R-543: the state filters each list offers.</summary>
public static class StateFilters
{
    public static IReadOnlyList<OwnershipFilter> For(CollectibleKind kind, bool restorable, bool relics)
        => Duties.IsDuty(kind) || kind == CollectibleKind.Quest || Standings.IsRanked(kind) /* R-1541 */ ? [OwnershipFilter.All, OwnershipFilter.Locked, OwnershipFilter.Available, OwnershipFilter.Owned]
            : !Fates.HasState(kind) ? [OwnershipFilter.All] // R-697
            : relics ? [OwnershipFilter.All, OwnershipFilter.Missing, OwnershipFilter.Available, OwnershipFilter.Owned]
            : kind is CollectibleKind.Craft or CollectibleKind.Fish ? [OwnershipFilter.All, OwnershipFilter.Owned, OwnershipFilter.Missing, OwnershipFilter.Untracked] // R-652
            : restorable ? [OwnershipFilter.All, OwnershipFilter.Owned, OwnershipFilter.Missing, OwnershipFilter.Restorable]
            : [OwnershipFilter.All, OwnershipFilter.Owned, OwnershipFilter.Missing];

    public static OwnershipFilter Normalize(OwnershipFilter filter, IReadOnlyList<OwnershipFilter> offered)
    {
        ArgumentNullException.ThrowIfNull(offered);
        return offered.Contains(filter) ? filter : OwnershipFilter.All;
    }

    public static Localization.Text Label(OwnershipFilter filter, CollectibleKind kind, bool relics)
    {
        if (kind == CollectibleKind.Quest && filter != OwnershipFilter.All) // R-562
        {
            return filter == OwnershipFilter.Owned ? Localization.Text.QuestDone : filter == OwnershipFilter.Available ? Localization.Text.QuestAvailable : Localization.Text.QuestLocked;
        }

        if (kind == CollectibleKind.Craft && filter is OwnershipFilter.Owned or OwnershipFilter.Missing) // R-652
        {
            return filter == OwnershipFilter.Owned ? Localization.Text.CraftDone : Localization.Text.CraftToDo;
        }

        if (Standings.IsRanked(kind) && filter is OwnershipFilter.Available or OwnershipFilter.Owned) // R-1541
        {
            return filter == OwnershipFilter.Owned ? Localization.Text.StatusMax : Localization.Text.CompletionInProgress;
        }

        var duty = Duties.IsDuty(kind);
        return filter switch
        {
            OwnershipFilter.Untracked => Localization.Text.CraftUntracked,
            OwnershipFilter.Locked => Localization.Text.StatusLocked,
            OwnershipFilter.Available => relics ? Localization.Text.CompletionInProgress : Localization.Text.StatusUnlocked,
            OwnershipFilter.Owned => relics ? Localization.Text.CompletionComplete
                : duty ? Localization.Text.StatusDone
                : kind == CollectibleKind.Leve ? Localization.Text.FilterDone : Localization.Text.FilterOwned,
            OwnershipFilter.Missing => relics ? Localization.Text.Missing
                : kind == CollectibleKind.Leve ? Localization.Text.FilterToDo : Localization.Text.FilterMissing,
            OwnershipFilter.Restorable => Localization.Text.FilterRestorable,
            _ => Localization.Text.FilterAll,
        };
    }
}

public enum OwnershipFilter : byte
{
    All,
    Owned,
    Missing,

    /// <summary>Spec R-154: not owned, with recipe ingredients (faded copies) held.</summary>
    Restorable,

    /// <summary>R-484: unlocked, not done.</summary>
    Available,

    /// <summary>R-484: neither unlocked nor done.</summary>
    Locked,

    /// <summary>R-652: the game does not remember it.</summary>
    Untracked,
}

public enum CollectibleSort : byte
{
    Order,
    Name,
    Id,
}

public sealed record CollectibleQuery(
    string? Text = null,
    OwnershipFilter Ownership = OwnershipFilter.All,
    IReadOnlySet<string>? IncludeCategories = null,
    IReadOnlySet<string>? ExcludeCategories = null,
    CollectibleSort Sort = CollectibleSort.Order,
    bool Descending = false)
{
    public static CollectibleQuery Neutral { get; } = new();

    /// <summary>F153.</summary>
    public OtherNames Others { get; init; } = OtherNames.None;
}

/// <summary>Spec F13 (filters).</summary>
public static class CollectibleQueryEngine
{
    public static IReadOnlyList<CollectibleEntry> Apply(IEnumerable<CollectibleEntry> entries, CollectibleQuery query, bool known)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(query);

        var text = TextSearch.Clean(query.Text);
        var ownership = known || query.Ownership is OwnershipFilter.Restorable or OwnershipFilter.Untracked ? query.Ownership : OwnershipFilter.All; // R-126
        var categories = new CategoryFilter(query.IncludeCategories, query.ExcludeCategories);

        var list = entries.Where(e => !e.Excluded && // R-232
            ownership switch
            {
                OwnershipFilter.Owned => e.Owned && e.Followed,
                OwnershipFilter.Missing => !e.Owned && e.Followed,
                OwnershipFilter.Untracked => !e.Followed, // R-652
                OwnershipFilter.Available => !e.Owned && e.Available && e.Followed, // R-484
                OwnershipFilter.Locked => !e.Owned && !e.Available && e.Followed,
                OwnershipFilter.Restorable => (!known || !e.Owned) && e.RestorationOrNone.State != RestorationState.None, // R-154
                _ => true,
            }
            && categories.Matches(e.Sources)            // R-127
            && (TextSearch.Contains(e.Item.Name, text) || query.Others.Has(e.Item.Kind, e.Item.Id, text)))   // R-125, R-1440
            .ToList();

        var direction = query.Descending ? -1 : 1;
        list.Sort((a, b) =>
        {
            var primary = query.Sort switch
            {
                CollectibleSort.Name => TextSearch.NameComparer.Compare(a.Item.Name, b.Item.Name),
                CollectibleSort.Id => a.Item.Id.CompareTo(b.Item.Id),
                _ => a.Item.Order.CompareTo(b.Item.Order),
            };
            return primary != 0 ? primary * direction : a.Item.Id.CompareTo(b.Item.Id); // R-128
        });
        return list;
    }
}

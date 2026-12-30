using Zenith.Core.Collectibles;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using Zenith.Core.Sources;
using Zenith.Game;
using Zenith.Services;

namespace Zenith.Ui;

/// <summary>Specs F109 and F110: what the global settings read of the game data and of the character.</summary>
internal sealed class GlobalRules(GameDataCatalog catalog, SourceMetadata outfits, CollectibleTracker tracker, EpicProgress epic, UiContext ui)
{
    private readonly Dictionary<(CollectibleKind Kind, uint Id), ItemNature?> natures = []; // the game data never changes
    private readonly Lazy<ILookup<uint, uint>> setsOf = new(() => catalog.Sets.SelectMany(s => s.Pieces.Select(p => (p.ItemId, s.SetId))).Distinct().ToLookup(p => p.ItemId, p => p.SetId));

    private (EpicView? View, (int? Reached, int? Finished) At)? story;

    /// <summary>What the rules depend on; null when none applies. The set of jobs is a new one when it changes.</summary>
    public (TrackingRule Rules, bool Spares, int? Reached, int? Finished, IReadOnlySet<uint>? Jobs)? Key
    {
        get
        {
            if (ui.Config.UntrackedRules == TrackingRule.None || tracker.UnlockTest(CollectibleKind.Quest) is null)
            {
                return null; // R-1124
            }

            var view = epic.Current;
            if (story is not { } known || !ReferenceEquals(known.View, view))
            {
                story = known = (view, TrackingRules.Story(view));
            }

            return (ui.Config.UntrackedRules, ui.Config.ColoursSpareOutfits, known.At.Reached, known.At.Finished, tracker.UnlockedJobs);
        }
    }

    /// <summary>R-1121: null when no rule applies.</summary>
    public Func<uint, TrackingRule>? Of(CollectibleKind kind, Func<uint, uint> itemOf, Func<uint, int?> expansionOf)
    {
        if (Key is not { } key || !Fates.HasState(kind))
        {
            return null;
        }

        var state = new TrackingState(key.Jobs, key.Reached, key.Finished);
        return id =>
        {
            var item = itemOf(id);
            var rules = TrackingRules.Sparing(key.Rules, key.Spares && setsOf.Value.Contains(item)); // R-2320
            return TrackingRules.Why(rules, new TrackedSubject(TrackingRules.ColourOf(Properties(item)), JobsOf(kind, id), expansionOf(id)), state);
        };
    }

    /// <summary>R-1123.</summary>
    public Func<OutfitSet, TrackingRule>? OfOutfits(Func<uint, int?> expansionOf)
    {
        if (Key is not { } key)
        {
            return null;
        }

        var state = new TrackingState(key.Jobs, key.Reached, key.Finished);
        var rules = TrackingRules.Sparing(key.Rules, key.Spares); // R-2320
        return set => TrackingRules.OfOutfit(rules, expansionOf(set.SetId), set.Pieces.Select(p => new TrackedSubject(TrackingRules.ColourOf(Properties(p.ItemId)), WornBy(p.ItemId), null)), state);
    }

    private ItemProperties Properties(uint item) => catalog.Properties.GetValueOrDefault(item);

    private IReadOnlyList<uint> WornBy(uint item) => catalog.JobsOfCategory.GetValueOrDefault(Properties(item).Jobs) ?? [];

    /// <summary>R-1122: empty for any class.</summary>
    private IReadOnlyList<uint> JobsOf(CollectibleKind kind, uint id)
    {
        const uint Fisher = 18; // ClassJob
        const uint BlueMage = 36;
        const uint Beastmaster = 43;
        return kind switch
        {
            CollectibleKind.Weapon or CollectibleKind.Tool or CollectibleKind.Armour => WornBy(id),
            CollectibleKind.Craft => catalog.Crafters.TryGetValue(id, out var crafter) ? [crafter] : [],
            CollectibleKind.Fish => [Fisher],
            CollectibleKind.BlueMagic => [BlueMage],
            CollectibleKind.Beast => [Beastmaster],
            CollectibleKind.Quest => catalog.Quests.Raw.Rows.TryGetValue(id, out var quest) ? quest.Jobs : [],
            CollectibleKind.Leve => catalog.LeveJobs.GetValueOrDefault(id) ?? [],
            _ => [],
        };
    }

    /// <summary>R-1111 to R-1113: null when nothing more is known than the sources of the line.</summary>
    public ItemNature? NatureOf(CollectibleKind kind, uint id, uint item)
    {
        if (item == 0)
        {
            return null;
        }

        if (!natures.TryGetValue((kind, id), out var nature))
        {
            var restriction = Properties(item).Restriction;
            var reserved = catalog.Reserved.Contains(item);
            var ways = WaysOf(kind, item);
            natures[(kind, id)] = nature = ways.Count == 0 && !reserved && restriction == GenderRestriction.Unisex ? null : new ItemNature(ways, reserved, restriction);
        }

        return nature;
    }

    /// <summary>R-1111: these tabs have no source of their own, only categories.</summary>
    private IReadOnlyList<SetSource> WaysOf(CollectibleKind kind, uint item)
    {
        if (kind is not (CollectibleKind.Weapon or CollectibleKind.Tool or CollectibleKind.Armour) && !MiscItems.Kinds.Contains(kind))
        {
            return [];
        }

        var known = setsOf.Value[item].Select(outfits.For).ToList();
        return known.Count > 0 && known.TrueForAll(s => s.Count > 0) ? [.. known.SelectMany(s => s)]
            : known.Count == 0 && catalog.Origins.KindsOf(item).Distinct().ToList() is [OriginKind.Store] ? [new SetSource(SourceCategories.Premium, string.Empty)]
            : [];
    }
}

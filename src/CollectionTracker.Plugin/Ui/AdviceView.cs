using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using CollectionTracker.Game;

namespace CollectionTracker.Ui;

/// <summary>Spec F39: the recommendations about held items, recomputed when what they depend on changes.</summary>
internal sealed class AdviceView(OutfitView outfits, IReadOnlyList<CollectibleTab> tabs, GameDataCatalog catalog, Func<uint, DisposalFacts> facts, Configuration config)
{
    private readonly HashSet<uint> armoire = [.. catalog.Cabinet.Select(c => ItemIds.Normalize(c.ItemId))];
    private int key;

    /// <summary>R-1240: read apart from the game's thread.</summary>
    public Task<IReadOnlyList<QuestOffer>> Offers { get; init; } = Task.FromResult<IReadOnlyList<QuestOffer>>([]);

    /// <summary>Null when the quests are not known.</summary>
    public Func<Func<uint, bool>?> AvailableQuests { get; init; } = () => null;

    /// <summary>R-934: what is not told.</summary>
    public Func<uint, bool> HidesQuest { get; init; } = _ => false;

    public Func<SetEntry, bool> HidesSet { get; init; } = _ => false;

    /// <summary>Changes with the quests done and with what is hidden.</summary>
    public Func<int> QuestVersion { get; init; } = () => 0;

    private IReadOnlyList<Advice> current = [];

    /// <summary>R-406: no character, or sources never read.</summary>
    public bool Known => outfits.Known;

    public IReadOnlySet<OwnershipSource> Unread => outfits.Holdings.UnknownSources;

    /// <summary>R-407.</summary>
    public IReadOnlySet<AdviceSource> Included => Enum.GetValues<AdviceSource>().Where(config.Examines).ToHashSet();

    public IReadOnlyList<Advice> Current
    {
        get
        {
            var view = outfits.View;
            var now = tabs.Aggregate(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(view),
                (hash, tab) => HashCode.Combine(hash, System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(tab.View), tab.ListLoaded));
            now = Enum.GetValues<AdviceSource>().Aggregate(HashCode.Combine(HashCode.Combine(now, QuestVersion(), Offers.IsCompletedSuccessfully), outfits.TrackingVersion, config.AdviceSkipGearsets, config.AdviceSkipRetainerGear), (hash, source) => HashCode.Combine(hash, config.Examines(source)));
            if (now != key)
            {
                key = now;
                current = outfits.Known ? Build(view) : [];
            }

            return current;
        }
    }

    private List<Advice> Build(CollectionView view)
    {
        var unlocks = new Dictionary<uint, List<UnlockTarget>>();
        foreach (var tab in tabs)
        {
            var tabView = tab.View;
            var known = tabView.Known && tab.ListLoaded != false; // R-401: unknown state, no advice
            foreach (var entry in tabView.Entries)
            {
                foreach (var item in entry.Item.Variants.Select(v => catalog.UnlockItems.GetValueOrDefault((tab.Kind, v))).Where(i => i != 0).Distinct())
                {
                    if (!unlocks.TryGetValue(item, out var list))
                    {
                        unlocks[item] = list = [];
                    }

                    list.Add(new UnlockTarget(tab.Kind, entry.Item.Id, tab.NameOf(entry.Item), known ? entry.Owned : null));
                }
            }
        }

        var quests = outfits.Follows && Offers.IsCompletedSuccessfully && AvailableQuests() is { } available
            ? Advisor.Quests(Offers.Result, [.. view.Entries.Where(e => !e.Excluded && !HidesSet(e)).Select(e => e.Progress)], q => available(q) && !HidesQuest(q))
            : [];
        return [.. quests, .. Advisor.Build(new AdviceInput(
            outfits.Holdings,
            item => unlocks.TryGetValue(item, out var list) ? list : [],
            outfits.Follows ? [.. view.Entries.Select(e => e.Progress)] : [], // R-922
            armoire,
            facts) { Included = Included, SkipGearsetItems = config.AdviceSkipGearsets, SkipRetainerGear = config.AdviceSkipRetainerGear })];
    }
}

using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec F142: the whole outfits among the rewards of a quest.</summary>
public static class QuestOutfits
{
    public const string RewardFacet = "reward";

    /// <summary>R-1395: which quests give an outfit, by the line of their tab.</summary>
    /// <param name="containers">What each coffer holds.</param>
    public static Facet Rewards(IEnumerable<(uint Line, IReadOnlyList<QuestGain> Gains)> quests, IReadOnlyList<OutfitSet> sets, IReadOnlyDictionary<uint, IReadOnlyList<uint>> containers, Language language)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(containers);
        List<OutfitSet> whole = [.. sets.Where(s => s.Pieces.Count > 1)];
        var pieces = whole.SelectMany(s => s.Pieces).Select(p => p.ItemId).ToHashSet();
        var boxes = containers.Where(c => whole.Exists(s => s.Pieces.All(p => c.Value.Contains(p.ItemId)))).Select(c => c.Key).ToHashSet();
        var ranks = new Dictionary<uint, SortedSet<int>>();
        foreach (var (line, gains) in quests)
        {
            var given = gains.Any(g => pieces.Contains(g.Id)) && Group(gains, whole, _ => 0).Any(g => g.Kind == QuestGainKind.Outfit);
            var boxed = gains.Any(g => g is { Kind: QuestGainKind.Item, Rule: QuestGainRule.Given } && boxes.Contains(g.Id));
            if (given || boxed)
            {
                ranks.TryAdd(line, []);
                ranks[line].UnionWith(given && boxed ? [0, 1] : given ? [0] : [1]);
            }
        }

        return FacetBuilder.Several(RewardFacet, Text.InfoRewards, [Loc.Get(language, Text.RewardOutfit), Loc.Get(language, Text.RewardOutfitCoffer)], ranks.Select(r => (r.Key, (IReadOnlyList<int>)[.. r.Value])));
    }

    /// <summary>R-1371: the pieces of a whole outfit as one gain, in the place of the first one.</summary>
    /// <param name="iconOf">Of the item of a set.</param>
    public static IReadOnlyList<QuestGain> Group(IReadOnlyList<QuestGain> gains, IReadOnlyList<OutfitSet> sets, Func<uint, uint> iconOf)
    {
        ArgumentNullException.ThrowIfNull(gains);
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(iconOf);
        static bool IsSure(QuestGain gain) => gain is { Kind: QuestGainKind.Item, Rule: QuestGainRule.Given, Count: 1 }; // R-1372, R-1373
        var told = gains.Select(g => (QuestGain?)g).ToList();
        foreach (var job in gains.Where(IsSure).Select(g => g.Job).Distinct().ToList())
        {
            var left = new Dictionary<uint, int>(); // piece → its place, once
            foreach (var (place, gain) in gains.Index().Where(g => IsSure(g.Item) && g.Item.Job == job))
            {
                left.TryAdd(gain.Id, place);
            }

            foreach (var set in sets.Where(s => s.Pieces.Count > 1 && s.Pieces.All(p => left.ContainsKey(p.ItemId))).OrderByDescending(s => s.Pieces.Count).ToList())
            {
                var pieces = set.Pieces.Select(p => p.ItemId).Distinct().ToList();
                if (pieces.Count < 2 || !pieces.TrueForAll(left.ContainsKey))
                {
                    continue; // a larger one took some
                }

                var places = pieces.Select(p => left[p]).ToList();
                foreach (var (piece, place) in pieces.Zip(places))
                {
                    left.Remove(piece);
                    told[place] = null;
                }

                told[places.Min()] = new QuestGain(QuestGainKind.Outfit, set.SetId, set.Name, iconOf(set.SetId)) { Job = job };
            }
        }

        return [.. told.OfType<QuestGain>()];
    }
}

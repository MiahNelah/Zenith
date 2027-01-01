using Zenith.Core.Collectibles;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using Zenith.Game;
using Zenith.Services;

namespace Zenith.Ui;

/// <summary>Spec F39: the recommendations about held items, recomputed when what they depend on changes.</summary>
internal sealed class AdviceView(OutfitView outfits, IReadOnlyList<CollectibleTab> tabs, GameDataCatalog catalog, Func<uint, DisposalFacts> facts, Configuration config, UiContext ui, CraftState character)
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

    private IReadOnlyList<Advice> held = [];
    private IReadOnlyList<Advice> current = [];
    private (int Held, int Wishes, int Stock, bool Sellers)? bought; // what the purchases were made from
    private readonly Dictionary<uint, IReadOnlyList<ShopOffer>> offersOf = [];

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
                (hash, tab) => HashCode.Combine(hash, System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(tab.Held), tab.ListLoaded));
            now = Enum.GetValues<AdviceSource>().Aggregate(HashCode.Combine(HashCode.Combine(now, QuestVersion(), Offers.IsCompletedSuccessfully), outfits.TrackingVersion, config.AdviceSkipGearsets, config.AdviceSkipRetainerGear), (hash, source) => HashCode.Combine(hash, config.Examines(source)));
            if (now != key)
            {
                key = now;
                held = outfits.Known ? Build(view) : [];
                bought = null;
            }

            var wished = ui.CurrentWishlist is { Count: > 0 } && outfits.Known;
            var asked = (now, ui.WishlistVersion, wished ? character.Version : 0, catalog.Origins.KnowsSellers); // R-1772
            if (bought != asked)
            {
                bought = asked;
                var purchases = wished && catalog.Origins.KnowsSellers ? Buy(view) : [];
                current = purchases.Count == 0 ? held : [.. held.Concat(purchases).OrderBy(a => a.Kind)];
            }

            return current;
        }
    }

    /// <summary>R-1770: the wishes the character can pay for.</summary>
    private IReadOnlyList<Advice> Buy(CollectionView view)
    {
        var wishes = ui.CurrentWishlist!.Select(Wishlist.Parse).OfType<(string Section, uint Id)>().ToList();
        var items = new List<WishedItem>();
        if (outfits.Watches)
        {
            var pieces = wishes.Where(w => w.Section == Sections.OutfitPiece).Select(w => w.Id).ToHashSet();
            var sets = pieces.Count == 0 ? [] : view.Entries.SelectMany(e => e.Progress.Pieces.Where(p => pieces.Contains(p.Piece.ItemId) && p.State == PieceState.Missing).Select(p => (Id: p.Piece.ItemId, e.Progress))).DistinctBy(p => p.Id).ToList();
            items.AddRange(sets.Select(p => new WishedItem(p.Id, null, new AdviceSet(p.Progress.Set.SetId, p.Progress.Set.Name, p.Progress.Pieces.Count(x => x.Counting == PieceCounting.Counted && x.State != PieceState.Missing), p.Progress.Total))));
        }

        foreach (var tab in tabs.Where(t => t.Watches))
        {
            var ids = wishes.Where(w => w.Section != Sections.OutfitPiece && w.Section == tab.WishSection(w.Id)).Select(w => w.Id).ToHashSet();
            items.AddRange(ids.Count == 0 ? [] : tab.Held.Entries.Where(e => ids.Contains(e.Item.Id) && !e.Owned).Select(e => new WishedItem(tab.ItemOf(e.Item.Id), new UnlockTarget(tab.Kind, e.Item.Id, tab.NameOf(e.Item), false), null)));
        }

        return Purchases.Of(
            items,
            OffersOf,
            character.Held,
            offer => Opens(offer) == true,
            Kept);
    }

    /// <summary>R-1771: what the character has somewhere, to be used.</summary>
    private HashSet<uint> Kept => outfits.Holdings is var kept ? [.. kept.Bags, .. kept.Armory, .. kept.Equipped, .. kept.Saddlebag, .. kept.Retainers] : [];

    /// <summary>R-1771, R-2503: whether the character may use a counter; null when the game does not tell it.</summary>
    private bool? Opens(ShopOffer offer)
    {
        var achievements = offer.Achievement == 0 ? null : tabs.FirstOrDefault(t => t.Kind == CollectibleKind.Achievement);
        return !offer.Quests.All(q => character.HasDone(q) == true) || (offer.Company.Company != 0 && character.CompanyRank(offer.Company.Company) < offer.Company.Rank) ? false
            : offer.Achievement != 0 && achievements?.HasNow(offer.Achievement) != true ? achievements?.ListLoaded == true ? false : null
            : offer.Ranked ? null : true;
    }

    public bool KnowsSellers => catalog.Origins.KnowsSellers;

    /// <summary>F261: what these wishes cost; null while the merchants are being read.</summary>
    public Budget? BudgetOf(IEnumerable<BudgetWish> wishes)
        => catalog.Origins.KnowsSellers ? Budget.Of(wishes, OffersOf, character.Held, Opens, catalog.Origins.KindOfCurrency, Kept, character.Company) : null;

    private IReadOnlyList<ShopOffer> OffersOf(uint item) => offersOf.TryGetValue(item, out var known) ? known : offersOf[item] = catalog.Origins.OffersOf(item);

    private List<Advice> Build(CollectionView view)
    {
        var unlocks = new Dictionary<uint, List<UnlockTarget>>();
        foreach (var tab in tabs)
        {
            var tabView = tab.Held;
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

        var quests = outfits.Watches && Offers.IsCompletedSuccessfully && AvailableQuests() is { } available
            ? Advisor.Quests(Offers.Result, [.. view.Entries.Where(e => !e.Excluded && !HidesSet(e)).Select(e => e.Progress)], q => available(q) && !HidesQuest(q))
            : [];
        return [.. quests, .. Advisor.Build(new AdviceInput(
            outfits.Holdings,
            item => unlocks.TryGetValue(item, out var list) ? list : [],
            outfits.Watches ? [.. view.Entries.Select(e => e.Progress)] : [], // R-922
            armoire,
            facts) { Included = Included, SkipGearsetItems = config.AdviceSkipGearsets, SkipRetainerGear = config.AdviceSkipRetainerGear })];
    }
}

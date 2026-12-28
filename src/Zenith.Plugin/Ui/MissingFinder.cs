using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Zenith.Core.Collectibles;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using Zenith.Game;

namespace Zenith.Ui;

/// <summary>Spec F189: what the lines of a page give and the character lacks. Only looked for at a click, on the framework thread.</summary>
internal sealed class MissingFinder(IDataManager data, GameDataCatalog catalog, SpoilerGuard spoilers, DetailCards details, Func<uint, bool> leavesOut, OutfitView outfits, Func<IReadOnlyList<CollectibleTab>> tabs)
{
    private static bool IsGear(CollectibleKind kind) => kind is CollectibleKind.Weapon or CollectibleKind.Tool or CollectibleKind.Armour;

    /// <summary>R-1792: whether the list of a tab can have the action.</summary>
    public bool Handles(CollectibleKind kind) => BulkWishes.Gives(kind) || IsGear(kind) || collections.Contains(kind);

    private readonly HashSet<CollectibleKind> collections = [.. catalog.UnlockItems.Keys.Select(k => k.Kind).Where(Fates.HasState)];

    /// <summary>What these lines of a tab give, or the lines themselves in a collection.</summary>
    public IReadOnlyList<MissingWish> Of(CollectibleKind kind, IReadOnlyCollection<uint> lines)
    {
        if (BulkWishes.Gives(kind))
        {
            return OfItems(lines.SelectMany(l => ItemsOf(kind, l)));
        }

        var asked = lines.ToHashSet();
        return tabs().FirstOrDefault(t => t.Kind == kind) is { Follows: true } tab && tab.View.Known
            ? [.. tab.View.Entries.Where(e => asked.Contains(e.Item.Id) && Lacks(tab, e)).Select(e => Wish(tab, e.Item.Id))] : [];
    }

    public IReadOnlyList<MissingWish> OfDuties(IEnumerable<DutyRow> duties) => OfItems(duties.SelectMany(ItemsOf));

    /// <summary>R-1820: the cards of the events only tell one run of each.</summary>
    public IReadOnlyList<MissingWish> OfRuns(IEnumerable<EventRow> runs) => OfItems(details.ItemsOfRuns(runs));

    /// <summary>R-1830: the missing pieces of these outfits.</summary>
    public IReadOnlyList<MissingWish> OfOutfits(IReadOnlyCollection<uint> sets) => OfItems(catalog.Sets.Where(s => sets.Contains(s.SetId)).SelectMany(s => s.Pieces).Select(p => p.ItemId));

    private static bool Lacks(CollectibleTab tab, CollectibleEntry entry) => !entry.Owned && !entry.Excluded && entry.Followed;

    private static MissingWish Wish(CollectibleTab tab, uint id) => tab.WishSection(id) is var section && section == Sections.OutfitPiece ? new(Sections.Outfit, section, id) : new(section, section, id);

    private IEnumerable<uint> ItemsOf(DutyRow duty) => catalog.LootOf(duty).SelectMany(g => g.Items);

    private IEnumerable<uint> ItemsOf(CollectibleKind kind, uint line) => kind switch
    {
        _ when Duties.IsDuty(kind) => catalog.AllDuties.Details.TryGetValue(line, out var duty) ? ItemsOf(duty) : [],
        CollectibleKind.Fate => catalog.Fates.Details.TryGetValue(line, out var fate) ? fate.Items.Select(i => i.Id) : [],
        CollectibleKind.Event => details.ItemsOfEvent(line),
        CollectibleKind.Quest => (catalog.Quests.Variants.GetValueOrDefault(line) ?? [line]).Select(q => data.GetExcelSheet<Quest>().GetRowOrDefault(q)).OfType<Quest>().SelectMany(q => QuestFactsReader.ItemsOf(data, q)),
        _ => catalog.Standings.GetValueOrDefault(kind)?.Details.GetValueOrDefault(line) is { } row ? row.Goods.Select(g => g.Item).Concat(row.Ranks.SelectMany(r => r.Rewards.Select(w => w.Item))) : [],
    };

    /// <summary>R-1793: with what the coffers hold, without what the settings leave out nor what is hidden.</summary>
    private IReadOnlyList<MissingWish> OfItems(IEnumerable<uint> given)
    {
        var own = given.Where(i => i != 0).ToHashSet();
        own.UnionWith(own.SelectMany(i => catalog.Origins.Supplement.Containers.GetValueOrDefault(i) ?? []).ToList());
        var items = own.Where(i => !leavesOut(i) && !spoilers.HidesItem(i)).ToHashSet();
        var found = new List<MissingWish>();
        if (items.Count == 0)
        {
            return found;
        }

        if (outfits.Follows && outfits.Known)
        {
            found.AddRange(outfits.View.Entries.Where(e => !e.Excluded).SelectMany(PieceWishes.Missing).Where(items.Contains).Distinct().Select(p => new MissingWish(Sections.Outfit, Sections.OutfitPiece, p)));
        }

        foreach (var tab in tabs().Where(t => (IsGear(t.Kind) || collections.Contains(t.Kind)) && t.Follows && t.View.Known))
        {
            bool Gives(Collectible line) => IsGear(tab.Kind) ? items.Contains(line.Id) && tab.WishSection(line.Id) != Sections.OutfitPiece /* told above */
                : line.Variants.Append(line.Id).Any(v => items.Contains(catalog.UnlockItems.GetValueOrDefault((tab.Kind, v))));
            found.AddRange(tab.View.Entries.Where(e => Lacks(tab, e) && Gives(e.Item)).Select(e => Wish(tab, e.Item.Id)));
        }

        return found;
    }
}

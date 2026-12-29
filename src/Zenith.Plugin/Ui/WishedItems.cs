using Zenith.Core.Collectibles;
using Zenith.Core.Overview;
using Zenith.Game;

namespace Zenith.Ui;

/// <summary>Spec F211: the items that lead to a wish, whatever the tab it was made in. Framework thread only.</summary>
/// <param name="version">Changes with the wishlist and with what the character has.</param>
internal sealed class WishedItems(GameDataCatalog catalog, IReadOnlyList<CollectibleTab> tabs, OutfitView outfits, UiContext ui, Func<int> version)
{
    private (int Version, HashSet<uint> Items)? known;

    /// <summary>R-2010: the item itself, what makes it, or what contains it (pack of cards, coffer).</summary>
    public bool Has(uint item)
    {
        var items = All;
        return items.Count > 0 && (items.Contains(item) || (catalog.Origins.Supplement.Containers.TryGetValue(item, out var contents) && contents.Any(items.Contains)));
    }

    /// <summary>R-2091: without what contains them.</summary>
    public IReadOnlySet<uint> All => Known();

    private HashSet<uint> Known()
    {
        var now = version();
        if (known?.Version != now)
        {
            known = (now, [.. (ui.CurrentWishlist ?? []).Select(Wishlist.Parse).SelectMany(w => w is { } wish ? ItemsOf(wish.Section, wish.Id) : []).Where(i => i != 0)]);
        }

        return known!.Value.Items;
    }

    private IEnumerable<uint> ItemsOf(string section, uint id)
    {
        if (section == Sections.OutfitPiece)
        {
            return outfits.Known && PieceWishes.IsObtained(outfits.View, id) ? [] : [id];
        }

        if (tabs.FirstOrDefault(t => t.Section == section) is not { } tab || tab.IsObtained(id))
        {
            return [];
        }

        var line = catalog.Collectibles[tab.Kind].FirstOrDefault(c => c.Id == id);
        IEnumerable<uint> all = line is null ? [id] : line.Variants.Prepend(id);
        return
        [
            .. all.SelectMany(v => (uint[])[tab.ItemOf(v), catalog.UnlockItems.GetValueOrDefault((tab.Kind, v))]),
            .. tab.Kind == CollectibleKind.Facewear ? catalog.FacewearStyleOfItem.Where(s => s.Value == id).Select(s => s.Key) : [],
            .. tab.Kind == CollectibleKind.Orchestrion && line is not null ? line.RecipeList.SelectMany(r => r) : [], // R-1050
        ];
    }
}

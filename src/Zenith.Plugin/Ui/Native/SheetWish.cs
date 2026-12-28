using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Spec R-1760: the wish for what a page of the details shows, with the rules of the lists.</summary>
internal static class SheetWish
{
    /// <summary><see cref="WishState.None"/> without wishlist, for what is not followed, and for what is obtained.</summary>
    public static WishState StateOf(NativeSources sources, InfoTarget page)
    {
        if (sources.Ui.CurrentWishlist is null)
        {
            return WishState.None;
        }

        if (page.Kind == InfoKind.Outfit)
        {
            return SetOf(sources, page) is { } set ? PieceWishes.SetState(set, id => sources.Ui.IsWished(Sections.OutfitPiece, id)) : WishState.None;
        }

        return LineOf(sources, page) is not var (tab, id) ? WishState.None
            : sources.Ui.IsWished(tab.WishSection(id), id) ? WishState.On
            : tab.IsObtained(id) ? WishState.None // R-243
            : WishState.Off;
    }

    public static void Toggle(NativeSources sources, InfoTarget page)
    {
        if (page.Kind == InfoKind.Outfit)
        {
            if (SetOf(sources, page) is { } set)
            {
                sources.Ui.ToggleSetWish(set);
            }
        }
        else if (LineOf(sources, page) is var (tab, id))
        {
            sources.Ui.ToggleWish(tab.WishSection(id), id, tab.IsObtained(id));
        }
    }

    private static Core.Outfits.SetEntry? SetOf(NativeSources sources, InfoTarget page)
        => sources.Outfits.Follows ? OutfitRows.Selected(sources.Outfits.View, page.Id) : null;

    private static (CollectibleTab Tab, uint Id)? LineOf(NativeSources sources, InfoTarget page)
        => sources.TabOf(page) is { Item: not 0 } link && sources.Tabs.FirstOrDefault(t => t.Section == link.Section) is { Follows: true } tab && Fates.HasState(tab.Kind) ? (tab, link.Item) : null;
}

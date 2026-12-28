using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Spec F189: the button that wishes for all that a page lacks, one type at a time.</summary>
internal static class WishMenu
{
    /// <param name="missing">Asked at the click: what the page shows then.</param>
    public static CircleButtonNode Button(ResNode root, Vector2 at, float side, NativeSources sources, Func<IReadOnlyList<MissingWish>> missing)
    {
        var button = new CircleButtonNode { Position = at, Size = new Vector2(side, side), Icon = CircleButtonIcon.Add, TextTooltip = L.T(Text.WishTypes) };
        button.OnClick = () => ItemMenu.Choose(button, Entries(sources, missing));
        button.AttachNode(root);
        return button;
    }

    private static IReadOnlyList<(string Label, Action Run)> Entries(NativeSources sources, Func<IReadOnlyList<MissingWish>> missing)
    {
        if (sources.Ui.CurrentWishlist is null)
        {
            return [(L.T(Text.WishlistNoCharacter), () => { })];
        }

        var groups = BulkWishes.Groups(missing(), sources.Ui.IsWished);
        return groups.Count == 0 ? [(L.T(Text.WishNothing), () => { })]
            : [.. groups.Select(g => (L.F(g.Removes ? Text.WishRemoveGroup : Text.WishAddGroup, g.Group is { } section ? sources.SectionTitle(section) : L.T(Text.WishAllMissing), g.Count), (Action)(() => sources.Ui.ApplyWishes(g))))];
    }
}

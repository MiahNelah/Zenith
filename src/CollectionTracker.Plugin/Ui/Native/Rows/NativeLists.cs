using System.Numerics;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;

namespace CollectionTracker.Ui.Native;

/// <summary>Spec R-316: keeps a virtual list's window on its rows.</summary>
internal static class NativeLists
{
    /// <summary>R-1332: an icon at its proportions, in the middle of its square; the node may have shown another one.</summary>
    public static void Shape(NodeBase node, uint icon)
    {
        node.Origin = node.Size / 2f;
        node.Scale = new Vector2(GameEvents.Shape(icon), 1f);
    }

    /// <summary>Sets the rows; back to the top when <paramref name="filtersChanged"/>.</summary>
    public static void Show<T, TU>(ListNode<T, TU> list, List<T> rows, bool filtersChanged)
        where TU : ListItemNode<T>, IListItemNode, new()
    {
        if (filtersChanged)
        {
            list.ResetScroll(); // R-594: before, the list finds what can be clicked when it gets its rows
        }

        list.Options = rows;

        Guard(list);
    }

    /// <summary>Rows exist but none is shown (window past the end): back to the top.</summary>
    public static void Guard<T, TU>(ListNode<T, TU> list)
        where TU : ListItemNode<T>, IListItemNode, new()
    {
        if (list.Options.Count > 0 && list.OptionNodes.Count > 0 && list.OptionNodes.All(n => !n.IsVisible))
        {
            list.ResetScroll();
            list.Options = list.Options; // R-594
        }

        EnlargeThumb(list);
    }

    private static void EnlargeThumb<T, TU>(ListNode<T, TU> list)
        where TU : ListItemNode<T>, IListItemNode, new()
    {
        var line = TU.ItemHeight + list.ItemSpacing;
        EnlargeThumb(list.ScrollBarNode, (int)(list.OptionNodes.Count * line), (int)((list.Options.Count * line) + list.ItemSpacing));
    }

    /// <summary>R-646: a list sizes its thumb again with its rows and its height, hence a check at every update.</summary>
    public static void EnlargeThumb(ScrollBarNode bar, int visible, int content)
    {
        if (bar.ForegroundButtonNode.Height < ScrollThumb.Minimum && ScrollThumb.Fit(visible, content) is { } fit)
        {
            bar.UpdateScrollParams(fit.Bar, fit.Content);
            bar.ForegroundButtonNode.Height = fit.Thumb;
            bar.ForegroundButtonNode.Y = bar.ScrollPosition / (fit.Content - fit.Bar) * ScrollThumb.Travel(fit.Bar, fit.Content);
        }
    }
}

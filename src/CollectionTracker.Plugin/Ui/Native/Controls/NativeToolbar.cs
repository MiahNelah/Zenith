using System.Globalization;
using System.Numerics;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Notifications;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace CollectionTracker.Ui.Native;

/// <summary>Spec R-310: the buttons of a section toolbar.</summary>
internal static class NativeToolbar
{
    private const float Bar = 28f;

    public static CircleButtonNode FiltersButton(ResNode root, float x, Action open)
    {
        var button = new CircleButtonNode
        {
            Position = new Vector2(x, 0f),
            Size = new Vector2(Bar, Bar),
            Icon = CircleButtonIcon.Filter,
            TextTooltip = L.T(Text.NativeFilters),
            OnClick = open,
        };
        button.AttachNode(root);
        return button;
    }

    /// <summary>R-551: the settings of a page.</summary>
    public static void SettingsButton(ResNode root, float x, Action open)
    {
        var button = new CircleButtonNode
        {
            Position = new Vector2(x, 0f),
            Size = new Vector2(Bar, Bar),
            Icon = CircleButtonIcon.GearCog,
            TextTooltip = L.T(Text.NativeSettings),
            OnClick = open,
        };
        button.AttachNode(root);
    }

    /// <summary>Only when it changes.</summary>
    public static void Enable(CircleButtonNode? button, bool on)
    {
        if (button is not null && button.IsEnabled != on)
        {
            button.IsEnabled = on;
        }
    }

    /// <summary>R-973: disabled until there is something to reset.</summary>
    public static CircleButtonNode ResetButton(ResNode root, float x, Action reset)
    {
        var button = new CircleButtonNode
        {
            Position = new Vector2(x, 0f),
            Size = new Vector2(Bar, Bar),
            Icon = CircleButtonIcon.Refresh,
            TextTooltip = L.T(Text.ResetFilters),
            OnClick = reset,
        };
        button.AttachNode(root);
        button.IsEnabled = false;
        return button;
    }

    public static int IndexOf<T>(IReadOnlyList<T> items, T item)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(items[i], item))
            {
                return i;
            }
        }

        return 0;
    }
}

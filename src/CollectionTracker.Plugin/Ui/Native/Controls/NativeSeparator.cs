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

/// <summary>Spec R-370, R-377, R-378: separators drawn with the game's window line (the one under a window title).</summary>
internal static class NativeSeparator
{
    private const float Thickness = 4f;

    /// <summary>R-386, R-395: the height taken by a category heading.</summary>
    public const float CategoryHeight = 30f;

    /// <summary>R-386, R-395: a heading in the game's category style with the game line under it; returns its height.</summary>
    public static float Category(NodeBase parent, string text, Vector2 position, float width)
    {
        var heading = new CategoryTextNode { Position = position, String = text };
        heading.AttachNode(parent);
        Below(parent, position.Y + CategoryHeight - 8f, width, position.X);
        return CategoryHeight;
    }

    /// <summary>R-377: a horizontal line whose top is at <paramref name="y"/>.</summary>
    public static NodeBase Below(NodeBase parent, float y, float width, float x = 0f)
    {
        var line = new HorizontalLineNode { Position = new Vector2(x, y), Size = new Vector2(width, Thickness) };
        line.AttachNode(parent);
        return line;
    }

    /// <summary>
    /// R-370: a vertical line centred on <paramref name="x"/>, from <paramref name="top"/> over <paramref name="length"/>.
    /// The game line is horizontal and turned a quarter: it is turned around its centre, so that the result does not
    /// depend on the direction of the turn. Its raw size stays horizontal (length, thickness).
    /// </summary>
    public static void Vertical(NodeBase parent, float x, float top, float length)
    {
        var line = new VerticalLineNode
        {
            Size = new Vector2(length, Thickness),
            Origin = new Vector2(length / 2f, Thickness / 2f),
            Position = new Vector2(x - (length / 2f), top + (length / 2f) - (Thickness / 2f)),
        };
        line.AttachNode(parent);
    }
}

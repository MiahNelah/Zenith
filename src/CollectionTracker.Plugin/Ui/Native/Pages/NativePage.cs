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

/// <summary>
/// A page of the native window. Its nodes are created at its first display (R-270) and released when the window
/// closes; its state (search, expansion) survives that.
/// </summary>
internal abstract class NativePage
{
    protected const float Gap = 6f;
    protected const float Line = 22f;
    protected const float Bar = 28f;

    private ResNode? root;

    public bool Built => root is not null;

    public void Build(NativeAddon addon, Vector2 origin, Vector2 size)
    {
        root = new ResNode { Position = origin, Size = size, IsVisible = false };
        root.AttachNode(addon);
        Build(root, size);
    }

    public void Release()
    {
        root = null;
        ReleaseNodes();
    }

    /// <summary>R-432: removes the page's nodes from the window, so that it is built again when shown.</summary>
    public void Discard()
    {
        root?.Dispose();
        Release();
    }

    public void SetVisible(bool visible)
    {
        if (root is not null)
        {
            root.IsVisible = visible;
        }

        if (!visible)
        {
            OnHidden();
        }
    }

    /// <summary>The page is no longer shown.</summary>
    protected virtual void OnHidden()
    {
    }

    /// <summary>Called every frame while the page exists; rebuilds rows only when their inputs changed.</summary>
    public abstract void Refresh();

    protected abstract void Build(ResNode root, Vector2 size);

    protected abstract void ReleaseNodes();

    protected static TextNode AddText(ResNode parent, Vector2 position, Vector2 size, string text = "", Vector4? color = null)
    {
        var node = new TextNode { Position = position, Size = size, String = text, TextFlags = TextFlags.Ellipsis, AlignmentType = AlignmentType.Left };
        if (color is { } c)
        {
            node.TextColor = c;
        }

        node.AttachNode(parent);
        return node;
    }
}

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

/// <summary>Spec R-970, R-972: the line under a list: the filter at the left, in its colour, the exclusions at the right.</summary>
internal sealed class FooterLine
{
    public const float Height = 28f;

    private readonly TextNode filter;
    private readonly TextNode excluded;
    private readonly float left;
    private readonly float room;

    public FooterLine(ResNode parent, Vector2 position, float width)
    {
        NativeSeparator.Below(parent, position.Y + 2f, width, position.X);
        TextNode Side(float x, float length, AlignmentType alignment)
        {
            var text = new TextNode
            {
                Position = position + new Vector2(x, 8f),
                Size = new Vector2(length, Height - 8f),
                AlignmentType = alignment,
                TextFlags = TextFlags.Ellipsis,
                TextColor = Labels.Grey,
            };
            text.AttachNode(parent);
            return text;
        }

        (left, room) = (position.X, width);
        filter = Side(0f, width, AlignmentType.Left);
        excluded = Side(0f, width, AlignmentType.Right);
        Sync();
    }

    /// <summary>R-963: follows the chosen colour.</summary>
    public void Sync() => filter.TextColor = NativeBars.Current.Filter;

    public void Show(ListFooter footer)
    {
        filter.String = footer.Filter;
        filter.TextTooltip = footer.Filter; // when cut
        var taken = footer.Filter.Length == 0 ? 0f : MathF.Min(room / 2f, filter.GetTextDrawSize(footer.Filter, false).X + 12f);
        filter.IsVisible = taken > 0f;
        filter.Size = new Vector2(taken, Height - 8f);
        excluded.Position = new Vector2(left + taken, excluded.Position.Y);
        excluded.Size = new Vector2(room - taken, Height - 8f);
        excluded.String = footer.Excluded;
        excluded.TextTooltip = footer.Tooltip; // R-1114
    }
}

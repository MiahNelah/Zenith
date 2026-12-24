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
/// Spec R-390 to R-393: a reading warning shown in place of a tab's content, large and centred, with a button opening
/// the game window that loads the data (none when no window can be opened from here).
/// </summary>
internal sealed class WarningPanel
{
    private const float ButtonWidth = 260f;

    private readonly ResNode panel;
    private readonly TextNode text;

    public WarningPanel(ResNode parent, Vector2 position, Vector2 size, (string Label, Action Open)? window = null)
    {
        panel = new ResNode { Position = position, Size = size, IsVisible = false };
        panel.AttachNode(parent);
        var top = MathF.Max(0f, (size.Y / 2f) - 90f);
        text = new TextNode
        {
            Position = new Vector2(size.X * 0.1f, top),
            Size = new Vector2(size.X * 0.8f, 120f),
            AlignmentType = AlignmentType.Center,
            TextFlags = TextFlags.WordWrap | TextFlags.MultiLine,
            FontSize = 16,
            LineSpacing = 22,
            TextColor = Labels.Yellow,
        };
        text.AttachNode(panel);
        if (window is { } open)
        {
            var button = new TextButtonNode
            {
                Position = new Vector2((size.X - ButtonWidth) / 2f, top + 132f),
                Size = new Vector2(ButtonWidth, 28f),
                String = open.Label,
                OnClick = open.Open,
            };
            button.AttachNode(panel);
        }
    }

    /// <summary>Shows the warnings instead of <paramref name="content"/> while there are some (R-391: no way around).</summary>
    public static void Apply(WarningPanel? panel, NodeBase? content, IReadOnlyList<string> warnings)
    {
        var blocked = warnings.Count > 0;
        if (panel is not null)
        {
            panel.panel.IsVisible = blocked;
            panel.text.String = string.Join("\n\n", warnings);
        }

        if (content is not null)
        {
            content.IsVisible = !blocked;
        }
    }
}

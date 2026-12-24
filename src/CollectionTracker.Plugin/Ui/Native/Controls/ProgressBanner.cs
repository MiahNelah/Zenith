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
/// Spec R-365, R-372, R-379: a section banner: the progress bar on the whole width with "x / y" at its right; the
/// notices, warnings first, in yellow when there is one, on the toolbar line after its buttons (full text in the tooltip).
/// </summary>
internal sealed class ProgressBanner
{
    private const float CountWidth = 110f;
    private const float ToolbarHeight = 28f;

    public const float Height = 22f;

    private readonly StyledBar bar;
    private readonly TextNode count;
    private readonly TextNode notices;

    /// <param name="noticesX">R-379: where the notices start on the toolbar line, after its buttons.</param>
    /// <param name="showBar">R-432: false for a one-line header without bar.</param>
    public ProgressBanner(ResNode parent, Vector2 position, float width, float noticesX, bool showBar = true)
    {
        // R-431: the bar takes the whole second line; the total sits at the right of the toolbar line.
        bar = new StyledBar { Position = position + new Vector2(0f, 3f), Size = new Vector2(Math.Max(60f, width), 16f), IsVisible = showBar }; // R-388
        bar.AttachNode(parent);
        Bottom = showBar ? position.Y + Height : position.Y;
        count = new TextNode
        {
            Position = new Vector2(width - CountWidth, 0f),
            Size = new Vector2(CountWidth, ToolbarHeight),
            AlignmentType = AlignmentType.Right,
        };
        NativeBars.CountStyle(count); // R-384
        count.AttachNode(parent);
        notices = new TextNode
        {
            Position = new Vector2(noticesX, 0f),
            Size = new Vector2(Math.Max(40f, width - noticesX - CountWidth - 8f), ToolbarHeight), // R-431: stop before the total
            AlignmentType = AlignmentType.Left,
            TextFlags = TextFlags.Ellipsis,
            TextColor = Labels.Grey,
        };
        notices.AttachNode(parent);
    }

    /// <summary>R-432: where the header ends (the separator's place).</summary>
    public float Bottom { get; }

    /// <summary>R-371: the width of a text in the list font.</summary>
    public float Measure(string text) => count.GetTextDrawSize(text, false).X;

    /// <summary>R-388: follows the chosen bar style.</summary>
    public void Sync() => bar.Sync();

    public void Show(BannerProgress progress, IReadOnlyList<Notice> notes, string tooltip = "")
    {
        bar.Progress = progress.Ratio;
        bar.Filter = progress.Filter;
        count.String = progress.Count;
        if (progress.Filter is { } filter)
        {
            var told = L.F(Text.FilterProgress, filter.Progress);
            tooltip = tooltip.Length == 0 ? told : $"{tooltip}\n{told}";
        }

        bar.TextTooltip = tooltip;
        count.TextTooltip = tooltip;
        ShowNotices(notes);
    }

    private void ShowNotices(IReadOnlyList<Notice> notes)
    {
        var ordered = DisplayRows.BannerNotices(notes);
        notices.String = string.Join("; ", ordered.Select(n => n.Text));
        notices.TextColor = ordered.Any(n => n.Warning) ? Labels.Yellow : Labels.Grey;
        notices.TextTooltip = notices.String;
    }
}

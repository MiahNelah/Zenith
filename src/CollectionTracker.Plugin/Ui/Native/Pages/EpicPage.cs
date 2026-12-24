using System.Globalization;
using System.Numerics;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Layout;

namespace CollectionTracker.Ui.Native;

/// <summary>Spec R-942 to R-944: the main scenario, one bar per expansion on a line, then every milestone.</summary>
internal sealed class EpicPage(NativeSources sources) : NativePage
{
    private const float BarHeight = 18f;
    private const float BarGap = 12f;

    private ResNode? body; // absent without character
    private TextNode? message;
    private TextNode? rank;
    private TextNode? summary;
    private ResNode? line; // of the bars
    private readonly List<(StyledBar Bar, TextNode Name)> chapters = [];
    private ListNode<ProgressRow, ProgressRowNode>? steps;
    private EpicView? shown;
    private (int Spoilers, BarLook Look, int Sort)? shownWith;
    private readonly LocalSort sort = new(); // R-1023
    private ColumnHeadings? headings;

    protected override void Build(ResNode root, Vector2 size)
    {
        message = AddText(root, Vector2.Zero, new Vector2(size.X, Line), L.T(Text.EpicNoCharacter), Labels.Grey);
        body = new ResNode { Size = size, IsVisible = false };
        body.AttachNode(root);
        rank = AddText(body, Vector2.Zero, new Vector2(size.X / 2f, Bar));
        rank.FontSize = 18;
        summary = AddText(body, new Vector2(size.X / 2f, 0f), new Vector2(size.X / 2f, Bar));
        summary.AlignmentType = AlignmentType.Right;
        NativeBars.CountStyle(summary);
        var y = Bar + Gap;
        line = new ResNode { Position = new Vector2(0f, y), Size = new Vector2(size.X, BarHeight + 2f + Line) };
        line.AttachNode(body);
        y += line.Height + (2 * Gap);

        y += NativeSeparator.Category(body, L.T(Text.EpicSteps), new Vector2(0f, y), size.X);
        headings = sort.Headings(body, new Vector2(0f, y), size.X);
        y += ColumnHeadings.Height;
        steps = new ListNode<ProgressRow, ProgressRowNode>
        {
            Position = new Vector2(0f, y),
            Size = new Vector2(size.X, size.Y - y),
            EnableSelection = false,
            AutoResetScroll = false,
        };
        steps.AttachNode(body);
    }

    protected override void ReleaseNodes()
    {
        body = null;
        message = null;
        rank = null;
        summary = null;
        line = null;
        chapters.Clear();
        steps = null;
        headings = null;
        shown = null;
        shownWith = null;
    }

    public override void Refresh()
    {
        if (body is null || message is null || rank is null || summary is null || line is null || steps is null || headings is null)
        {
            return;
        }

        foreach (var (bar, _) in chapters)
        {
            bar.Sync(); // R-388
        }

        NativeLists.Guard(steps);
        var view = sources.Epic.Current;
        var with = (sources.Spoilers.Version, NativeBars.Current, sort.Version);
        if (ReferenceEquals(view, shown) && shownWith == with)
        {
            return;
        }

        shown = view;
        shownWith = with;
        var ready = view is { Steps.Count: > 0 };
        body.IsVisible = ready;
        message.IsVisible = !ready;
        message.String = ready ? string.Empty : L.T(Text.EpicNoCharacter);
        if (!ready)
        {
            return;
        }

        var culture = CultureInfo.CurrentCulture;
        rank.String = L.F(Text.EpicRank, L.T(Epic.RankLabel(view!.Rank)));
        summary.String = $"{L.F(Text.EpicSummary, view.Done, view.Total)}  ({(100f * view.Done / Math.Max(1, view.Total)).ToString("0.0", culture)} %)";
        ShowChapters(line, view.Chapters);
        var columns = ProgressRowNode.Columns(headings.LineWidth, Text.EpicStep, Text.TabQuests);
        headings.Show(columns, sort.Now);
        var rows = Epic.Rows(view, e => sources.ExpansionName(e), sources.Spoilers.HidesExpansion, L.Language, culture);
        steps.Options = [.. RowOrder.Progress(rows, [.. columns.Select(c => c.Column)], sort.Now, true)];
    }

    /// <summary>R-942: bars of the same width, whatever the number of quests, so that every name fits.</summary>
    private void ShowChapters(ResNode parent, IReadOnlyList<EpicChapter> all)
    {
        while (chapters.Count < all.Count)
        {
            var bar = new StyledBar();
            bar.AttachNode(parent);
            var name = AddText(parent, Vector2.Zero, Vector2.One);
            name.AlignmentType = AlignmentType.Center;
            chapters.Add((bar, name));
        }

        var width = (parent.Width - ((all.Count - 1) * BarGap)) / all.Count;
        for (var i = 0; i < chapters.Count; i++)
        {
            var (bar, name) = chapters[i];
            bar.IsVisible = name.IsVisible = i < all.Count;
            if (i >= all.Count)
            {
                continue;
            }

            var chapter = all[i];
            var x = MathF.Round(i * (width + BarGap));
            var secret = sources.Spoilers.HidesExpansion(chapter.Expansion); // R-944
            bar.Position = new Vector2(x, 0f);
            bar.Size = new Vector2(MathF.Floor(width), BarHeight);
            bar.Progress = chapter.Ratio;
            name.Position = new Vector2(x, BarHeight + 2f);
            name.Size = new Vector2(MathF.Floor(width), Line);
            name.String = secret ? Spoilers.Mask : sources.ExpansionName(chapter.Expansion);
            name.TextColor = chapter.State switch { ChapterState.Done => Labels.Green, ChapterState.Current => Labels.White, _ => Labels.Grey };
            bar.TextTooltip = secret ? Spoilers.Mask : $"{name.String}\n{L.F(Text.EpicSummary, chapter.Done, chapter.Total)}";
        }
    }
}

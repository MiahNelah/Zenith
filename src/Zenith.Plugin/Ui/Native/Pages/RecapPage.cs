using System.Globalization;
using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Outfits;
using Zenith.Core.Notifications;
using Zenith.Core.Overview;
using Zenith.Core.Search;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace Zenith.Ui.Native;

/// <summary>Spec R-271, R-272, R-274, R-2040: global progress, then by category or by expansion, each behind its tab.</summary>
internal sealed class RecapPage(NativeSources sources, Action<string?> navigate) : NativePage
{
    private TextNode? header;
    private StyledBar? global;
    private BarLook? barLook;
    private ListNode<ProgressRow, ProgressRowNode>? sections;
    private ListNode<ProgressRow, ProgressRowNode>? expansions;
    private (Recap Recap, int Sections, int Expansions)? shown;
    private readonly LocalSort sectionSort = new(); // R-1020
    private readonly LocalSort expansionSort = new();
    private ColumnHeadings? sectionHeadings;
    private ColumnHeadings? expansionHeadings;

    /// <summary>R-903, R-1020: the headings, then the rows as they sort them.</summary>
    private static List<ProgressRow> Sorted(ColumnHeadings headings, LocalSort sort, Text label, IReadOnlyList<ProgressRow> rows, bool dated)
    {
        var columns = ProgressRowNode.Columns(headings.LineWidth, label);
        headings.Show(columns, sort.Now);
        return [.. RowOrder.Progress(rows, [.. columns.Select(c => c.Column)], sort.Now, dated)];
    }

    protected override void Build(ResNode root, Vector2 size)
    {
        header = AddText(root, Vector2.Zero, new Vector2(size.X, Line));
        header.FontSize = 14;
        global = new StyledBar { Position = new Vector2(0f, Line + 1f), Size = new Vector2(size.X, 16f) }; // R-388
        global.AttachNode(root);

        NativeSeparator.Below(root, Line + 2f + 14f + 4f, size.X); // R-380
        var y = Line + 2f + 14f + (2 * Gap);
        var config = sources.Ui.Config;
        var tabs = new TabBarNode { Position = new Vector2(0f, y), Size = new Vector2(size.X, Bar) }; // R-2040
        tabs.AttachNode(root);
        y += Bar + Gap;
        ResNode Pane()
        {
            var pane = new ResNode { Position = new Vector2(0f, y), Size = new Vector2(size.X, size.Y - y) };
            pane.AttachNode(root);
            return pane;
        }

        var (bySection, byExpansion) = (Pane(), Pane());
        void Select(bool expansion)
        {
            (bySection.IsVisible, byExpansion.IsVisible) = (!expansion, expansion);
            if (config.RecapByExpansion != expansion)
            {
                config.RecapByExpansion = expansion;
                sources.Ui.Save();
            }
        }

        var kept = config.RecapByExpansion; // the bar tells its first tab as a click
        tabs.AddTab(L.T(Text.BySection), () => Select(false));
        tabs.AddTab(L.T(Text.ByExpansion), () => Select(true));
        tabs.SelectTab(L.T(kept ? Text.ByExpansion : Text.BySection));
        Select(kept);

        var room = new Vector2(size.X, size.Y - y - ColumnHeadings.Height);
        sectionHeadings = sectionSort.Headings(bySection, Vector2.Zero, size.X);
        sections = new ListNode<ProgressRow, ProgressRowNode>
        {
            Position = new Vector2(0f, ColumnHeadings.Height),
            Size = room,
            AllowReselection = true,
            OnOptionSelected = row => navigate(row.Section),
        };
        sections.AttachNode(bySection);

        expansionHeadings = expansionSort.Headings(byExpansion, Vector2.Zero, size.X);
        expansions = new ListNode<ProgressRow, ProgressRowNode>
        {
            Position = new Vector2(0f, ColumnHeadings.Height),
            Size = room,
            EnableSelection = false,
        };
        expansions.AttachNode(byExpansion);
    }

    protected override void ReleaseNodes()
    {
        header = null;
        global = null;
        sections = null;
        expansions = null;
        sectionHeadings = null;
        expansionHeadings = null;
        shown = null;
    }

    public override void Refresh()
    {
        var recap = sources.Recap();
        global?.Sync(); // R-388
        if ((shown is { } last && ReferenceEquals(recap, last.Recap) && (last.Sections, last.Expansions) == (sectionSort.Version, expansionSort.Version) && barLook == NativeBars.Current)
            || header is null || global is null || sections is null || expansions is null || sectionHeadings is null || expansionHeadings is null)
        {
            return;
        }

        barLook = NativeBars.Current; // the rows rebuild their bars when they are shown again

        var culture = CultureInfo.CurrentCulture;
        header.String = DisplayRows.Header(recap, L.Language, culture);
        global.Progress = DisplayRows.Row(string.Empty, recap.Global, true, null, L.Language, culture).Ratio;
        sections.Options = Sorted(sectionHeadings, sectionSort, Text.ColumnCollection, DisplayRows.SectionRows(recap, sources.SectionTitle, L.Language, culture), false);
        expansions.Options = Sorted(expansionHeadings, expansionSort, Text.NativeExpansion, DisplayRows.ExpansionRows(recap, sources.ExpansionName, L.Language, culture), true);
        shown = (recap, sectionSort.Version, expansionSort.Version);
    }
}

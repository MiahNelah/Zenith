using System.Numerics;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace CollectionTracker.Ui.Native;

/// <summary>
/// Spec R-311 to R-313: the filters window of a native section, opened by the filters button of its toolbar.
/// Drop-downs are attached from the bottom up, so that each popup is drawn above the lines below it.
/// </summary>
internal sealed unsafe class OptionsAddon(SectionOptions options, UiContext ui) : NativeAddon
{
    private const float Line = 26f;
    private const float Gap = 8f;
    private const float LabelWidth = 220f;
    private const float ResetWidth = 200f;
    private const float CategoryChoiceWidth = 120f;
    private const int SingleColumnMax = 8;
    private const int MinRows = 7; // R-603
    private const float WindowWidth = 540f;
    private const float ColumnsWidth = 360f; // R-981
    private const float Bar = 28f; // R-890
    private const float ResetHeight = 24f;
    private const int PropertyRows = 14; // the rest scrolls
    private const int ColumnRows = 14;
    private const float Chrome = 62f; // border 16, title 38, bottom padding 8

    private readonly List<ChoiceLine> choices = [];
    private readonly List<(CheckboxNode Box, Func<bool> Read)> boxes = [];
    private readonly List<(float Y, NodeBase Node, OptionPage Page)> popups = [];
    private readonly Dictionary<OptionPage, ResNode> panes = []; // R-890, empty without categories
    private OptionPage? page; // R-891, kept while the plugin runs
    private OptionPage building = OptionPage.Filters; // where the lines being made go
    private readonly List<NodeBase> categoryNodes = [];
    private readonly List<CategoryLine> categoryLines = [];
    private bool built;
    private readonly HashSet<string> openGroups = new(StringComparer.Ordinal); // R-603, kept while the plugin runs
    private bool foldChanged;
    private ListNode<SourceRow, SourceRowNode>? sources; // R-602
    private ListNode<SourceRow, PropertyRowNode>? properties; // R-885
    private IReadOnlyList<FilterChoice>? shownProperties;
    private ListNode<ColumnRow, ColumnRowNode>? columns; // R-981
    private IReadOnlyList<bool>? shownColumns;
    private float categoriesTop;
    private int shownFilters = -1;
    private IReadOnlyList<string>? shownCategories;

    public static float WidthFor(SectionOptions options) => options.Columns.Count + options.Tracking.Count > 0 ? ColumnsWidth : WindowWidth;

    private float MainWidth => ContentSize.X;

    /// <summary>R-892: what a category has between the bar and the reset button.</summary>
    private float PageHeight => ContentSize.Y - Bar - Gap - Gap - ResetHeight;

    /// <summary>R-604: as high as its content; R-892: with categories, as high as the main window at least.</summary>
    public static float HeightFor(SectionOptions options)
        => options.FiltersOnly
            ? Chrome + FiltersHeight(options)
            : Math.Max(CollectionAddon.WindowSize.Y, Chrome + Bar + Gap + OptionPages.Height(PagesOf(options), page => page switch
            {
                OptionPage.Sources => SourcesHeight(options),
                OptionPage.Properties => Math.Min(PropertyRows, options.Properties.Count) * SourceRowNode.ItemHeight,
                OptionPage.Columns => Math.Min(ColumnRows, LinesOf(options).Count) * ColumnRowNode.ItemHeight,
                OptionPage.General => options.Tracking.Count * Line,
                _ => FiltersHeight(options),
            }) + Gap + ResetHeight);

    /// <summary>R-890.</summary>
    private static IReadOnlyList<OptionPage> PagesOf(SectionOptions options)
        => options.Columns.Count + options.Tracking.Count > 0 ? OptionPages.Settings(options.Columns.Count, options.Tracking.Count > 0) // R-913, R-924
            : OptionPages.Of(options.FiltersOnly, Math.Max(options.Categories().Count, options.CategoryRoom), options.Properties.Count);

    /// <summary>R-910, R-981.</summary>
    private static IReadOnlyList<ColumnLine<Toggle>> LinesOf(SectionOptions options) => ColumnLines.Of(options.Columns, options.Stats, L.T(Text.StatsTitle));

    /// <summary>R-604: every line and gap of <see cref="OnSetup"/>.</summary>
    private static float FiltersHeight(SectionOptions options)
    {
        var height = 0f;
        void Block(int lines) => height += (lines * Line) + Gap;
        if (!options.FiltersOnly)
        {
            Block(options.Filters.Count); // its category says "filters"
            Block(2); // sort and order
        }
        else if (options.Filters.Count > 0)
        {
            Block(1 + options.Filters.Count);
        }

        if (options.Toggles.Count > 0)
        {
            Block(1 + options.Toggles.Count);
        }

        if (options.General.Count > 0)
        {
            Block(1 + options.General.Count);
        }

        return height; // R-442, R-551
    }

    private static float SourcesHeight(SectionOptions options) => options.SourcePlaces is { } places
        ? ColumnHeight(LinesOf(options.Categories(), places)) // R-603
        : Math.Max(CategoryRows(options.Categories().Count), CategoryRows(options.CategoryRoom)) * Line;

    private static IReadOnlyList<SourceLine> LinesOf(IReadOnlyList<string> categories, IReadOnlyDictionary<string, SourcePlace> places)
        => SourceGroups.Lines(categories, places, Labels.Category);

    /// <summary>R-603: the lines shown with every group folded; the rest scrolls.</summary>
    private static float ColumnHeight(IReadOnlyList<SourceLine> lines)
        => Math.Max(MinRows, SourceGroups.Visible(lines, new HashSet<string>()).Count) * SourceRowNode.ItemHeight;

    private static int CategoryRows(int count) => count <= SingleColumnMax ? Math.Max(1, count) : (count + 1) / 2;

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        var width = MainWidth;
        var y = 0f;
        building = OptionPage.Filters;
        if (options.FiltersOnly) // R-442
        {
            if (options.Filters.Count > 0) // R-551: settings only
            {
                Heading(L.T(Text.NativeFilters), new Vector2(0f, y), width);
                y += Line;
            }

            AddReset(-2f); // R-382
            BuildFilters(width, ref y);
        }
        else
        {
            var pages = PagesOf(options);
            AddReset(ContentSize.Y - ResetHeight); // R-892
            BuildPages(pages);
            y = Bar + Gap;
            if (pages.Contains(OptionPage.Filters))
            {
                BuildFilters(width, ref y);
            }

            if (pages.Contains(OptionPage.Sources))
            {
                building = OptionPage.Sources;
                categoriesTop = Bar + Gap;
                shownCategories = options.Categories(); // they may change before their category is first shown
                BuildCategories(shownCategories);
            }

            building = OptionPage.Properties;
            BuildProperties();
            building = OptionPage.Columns;
            BuildColumns();
            building = OptionPage.General;
            var trackingY = Bar + Gap;
            foreach (var toggle in options.Tracking)
            {
                Setting(toggle, ref trackingY);
            }
        }

        foreach (var (_, node, where) in popups.OrderByDescending(p => p.Y))
        {
            Put(node, where);
        }

        built = true;
        Refresh();
    }

    /// <summary>R-890: the bar, and a pane per category as large as the window, so that every position counts from it.</summary>
    private void BuildPages(IReadOnlyList<OptionPage> pages)
    {
        foreach (var one in pages)
        {
            var pane = new ResNode { Size = Size, IsVisible = false };
            pane.AttachNode(this);
            panes[one] = pane;
        }

        var wanted = OptionPages.Shown(pages, page); // before the bar chooses its first tab
        var bar = new TabBarNode { Position = ContentStartPosition, Size = new Vector2(MainWidth, Bar) };
        bar.AttachNode(this);
        foreach (var one in pages)
        {
            bar.AddTab(TitleOf(one), () => Select(one));
        }

        bar.SelectTab(TitleOf(wanted));
        Select(wanted);
    }

    private static string TitleOf(OptionPage page) => L.T(page switch
    {
        OptionPage.Sources => Text.SourcesLabel,
        OptionPage.Properties => Text.ItemPropertiesTitle,
        OptionPage.Columns => Text.ColumnsTitle,
        OptionPage.General => Text.NativeGeneral, // R-924
        _ => Text.NativeFilters,
    });

    private void Select(OptionPage shown)
    {
        page = shown;
        foreach (var (one, pane) in panes)
        {
            pane.IsVisible = one == shown;
        }

        Refresh();
    }

    /// <summary>In the pane of its category, or straight in a window without any.</summary>
    private void Put(NodeBase node, OptionPage where)
    {
        if (panes.TryGetValue(where, out var pane))
        {
            node.AttachNode(pane);
        }
        else
        {
            node.AttachNode(this);
        }
    }

    private void AddReset(float y)
    {
        if (options.Reset is not { } reset)
        {
            return;
        }

        var button = new TextButtonNode
        {
            Position = ContentStartPosition + new Vector2(MainWidth - ResetWidth, y),
            Size = new Vector2(ResetWidth, ResetHeight),
            String = L.T(Text.ResetFilters),
            OnClick = reset,
        };
        button.AttachNode(this);
    }

    /// <summary>Filters, sort, settings.</summary>
    private void BuildFilters(float width, ref float y)
    {
        foreach (var choice in options.Filters)
        {
            AddChoice(choice, ref y);
        }

        y += options.Filters.Count > 0 ? Gap : 0f;
        if (!options.FiltersOnly)
        {
            AddChoice(options.Sort, ref y);
            AddChoice(new Choice(L.T(Text.NativeOrder), () => [L.T(Text.NativeAscending), L.T(Text.NativeDescending)],
                () => options.GetDescending() ? 1 : 0, i => options.SetDescending(i == 1)), ref y); // R-344
            y += Gap;
        }

        AddToggles(width, ref y);
        if (options.General.Count > 0)
        {
            Heading(L.T(Text.GeneralSettings), new Vector2(0f, y), width); // R-311
            y += Line;
            foreach (var choice in options.General)
            {
                AddChoice(choice, ref y);
            }
        }
    }

    private void AddToggles(float width, ref float y)
    {
        if (options.Toggles.Count == 0)
        {
            return;
        }

        Heading(options.TogglesTitle, new Vector2(0f, y), width);
        y += Line;
        foreach (var toggle in options.Toggles)
        {
            Setting(toggle, ref y);
        }

        y += Gap;
    }

    /// <summary>R-335: where to open, next to the main window; applied at the first update.</summary>
    public Vector2? Dock { get; set; }

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        if (Dock is { } dock)
        {
            Dock = null;
            SetWindowPosition(dock);
        }

        Refresh();
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        base.OnFinalize(addon);
        choices.Clear();
        boxes.Clear();
        popups.Clear();
        panes.Clear();
        categoryNodes.Clear();
        categoryLines.Clear();
        sources = null;
        properties = null;
        shownProperties = null;
        columns = null;
        shownColumns = null;
        built = false;
        shownFilters = -1;
        shownCategories = null;
    }

    /// <summary>R-387: a section heading in the game's category style, with the game line under it.</summary>
    private void Heading(string text, Vector2 position, float width)
        => NativeSeparator.Category(panes.GetValueOrDefault(building) ?? (NodeBase)RootNode, text, ContentStartPosition + position, width); // R-396: the default category style

    private TextNode Label(string text, Vector2 position, float width, Vector4? color = null)
    {
        var node = new TextNode
        {
            Position = ContentStartPosition + position,
            Size = new Vector2(width, Line),
            String = text,
            TextFlags = TextFlags.Ellipsis,
            AlignmentType = AlignmentType.Left,
            TextTooltip = text,
        };
        if (color is { } c)
        {
            node.TextColor = c;
        }

        Put(node, building);
        return node;
    }

    /// <summary>A label and its drop-down; the drop-down is attached at the end of the setup.</summary>
    private void AddChoice(Choice choice, ref float y)
    {
        Label(choice.Label, new Vector2(0f, y), LabelWidth - Gap);
        var line = new ChoiceLine(choice);
        line.Node = new DropDownNode<int>
        {
            Position = ContentStartPosition + new Vector2(LabelWidth, y),
            Size = new Vector2(MainWidth - LabelWidth, 24f),
            MaxListOptions = 12, // R-950: a long list scrolls
            GetLabelFunction = i => i >= 0 && i < line.Labels.Count ? line.Labels[i] : string.Empty,
            OnOptionSelected = i =>
            {
                line.Shown = i;
                choice.Set(i);
            },
        };
        choices.Add(line);
        popups.Add((y, line.Node, building));
        y += Line;
    }

    private CheckboxNode Box(string label, float y, Action<bool> write, Func<bool> read, float x = 0f, float? width = null)
    {
        var box = new CheckboxNode
        {
            Position = ContentStartPosition + new Vector2(x, y),
            Size = new Vector2(width ?? MainWidth, 20f),
            String = label,
            OnChecked = write,
            TextTooltip = label,
        };
        Put(box, building);
        box.SetValueSilent(read());
        return box;
    }

    /// <summary>A saved setting; kept in step with changes made in the ImGui window.</summary>
    private void Setting(Toggle toggle, ref float y, float x = 0f, float? width = null)
    {
        var box = Box(toggle.Label, y, v =>
        {
            toggle.Write(v);
            ui.Save();
        }, toggle.Read, x, width);
        boxes.Add((box, toggle.Read));
        y += Line;
    }

    /// <summary>R-313: one line per source, on two columns past eight.</summary>
    private void BuildCategories(IReadOnlyList<string> categories)
    {
        if (options.SourcePlaces is { } places)
        {
            BuildGroups(LinesOf(categories, places));
            return;
        }

        var columns = categories.Count <= SingleColumnMax ? 1 : 2;
        var rows = CategoryRows(categories.Count);
        var columnWidth = (MainWidth - ((columns - 1) * Gap)) / columns;
        foreach (var (index, category) in categories.Index())
        {
            var x = (index / rows) * (columnWidth + Gap);
            var y = categoriesTop + ((index % rows) * Line);
            var label = Label(Labels.Category(category), new Vector2(x, y), columnWidth - CategoryChoiceWidth - 4f);
            var choice = new FilterChoiceNode
            {
                Position = ContentStartPosition + new Vector2(x + columnWidth - CategoryChoiceWidth, y),
                Size = new Vector2(CategoryChoiceWidth, 24f),
                OnOptionSelected = c => SetCategories([category], c),
            };
            categoryNodes.Add(label);
            categoryNodes.Add(choice);
            categoryLines.Add(new CategoryLine(category, label, choice));
            popups.Add((y, choice, building));
        }
    }

    /// <summary>R-600, R-602: the sources and their groups, on one scrolling column.</summary>
    private void BuildGroups(IReadOnlyList<SourceLine> lines)
    {
        sources = new ListNode<SourceRow, SourceRowNode>
        {
            Position = ContentStartPosition + new Vector2(0f, categoriesTop),
            Size = new Vector2(MainWidth, PageHeight),
            EnableSelection = false,
            AutoResetScroll = false,
            NodeReferenceData = new SourceActions(
                line =>
                {
                    if (!openGroups.Remove(line.Label))
                    {
                        openGroups.Add(line.Label);
                    }

                    foldChanged = true; // applied at the next update, not inside the event
                },
                (line, choice) => SetCategories(line.Categories, choice)),
        };
        Put(sources, building);
        categoryNodes.Add(sources);
    }

    /// <summary>R-890.</summary>
    private void BuildProperties()
    {
        if (options.Properties.Count == 0)
        {
            return;
        }

        properties = new ListNode<SourceRow, PropertyRowNode>
        {
            Position = ContentStartPosition + new Vector2(0f, Bar + Gap),
            Size = new Vector2(MainWidth, PageHeight),
            EnableSelection = false,
            AutoResetScroll = false,
            NodeReferenceData = new SourceActions(_ => { }, (line, choice) => options.Properties.First(p => p.Label == line.Label).Set(choice)),
        };
        Put(properties, building);
    }

    /// <summary>R-910, R-912.</summary>
    private void BuildColumns()
    {
        if (options.Columns.Count + options.Stats.Count == 0)
        {
            return;
        }

        columns = new ListNode<ColumnRow, ColumnRowNode>
        {
            Position = ContentStartPosition + new Vector2(0f, Bar + Gap),
            Size = new Vector2(MainWidth, PageHeight),
            EnableSelection = false,
            AutoResetScroll = false,
            NodeReferenceData = (Action<Toggle, bool>)((toggle, on) =>
            {
                toggle.Write(on);
                ui.Save();
            }),
        };
        Put(columns, building);

        if (options.DefaultColumns is { } restore)
        {
            var button = new TextButtonNode
            {
                Position = ContentStartPosition + new Vector2(0f, ContentSize.Y - ResetHeight),
                Size = new Vector2(ResetWidth, ResetHeight),
                String = L.T(Text.ColumnsDefault),
                OnClick = () =>
                {
                    restore();
                    ui.Save();
                },
            };
            Put(button, building);
        }
    }

    private IReadOnlyList<CategoryRow> RowsOf(IReadOnlyList<string> categories)
        => DisplayRows.CategoryRows(categories, options.Included(), options.Excluded(), Labels.Category);

    /// <summary>R-313, R-601: F23 include and exclude are exclusive.</summary>
    private void SetCategories(IReadOnlyList<string> categories, FilterChoice choice)
    {
        foreach (var (category, include, on) in SourceGroups.Changes(RowsOf(categories), choice))
        {
            options.SetCategory(category, include, on);
        }
    }

    /// <summary>Sources changed while the window exists: their lines are rebuilt, from the bottom up.</summary>
    private void RebuildCategories(IReadOnlyList<string> categories)
    {
        foreach (var node in categoryNodes)
        {
            popups.RemoveAll(p => ReferenceEquals(p.Node, node));
            node.Dispose();
        }

        categoryNodes.Clear();
        categoryLines.Clear();
        sources = null;
        var before = popups.Count;
        building = OptionPage.Sources;
        BuildCategories(categories);
        foreach (var (_, node, where) in popups.Skip(before).OrderByDescending(p => p.Y).ToList())
        {
            Put(node, where);
        }
    }

    /// <summary>Follows changes made in the ImGui window, in the page, or by another line.</summary>
    private void Refresh()
    {
        if (!built)
        {
            return;
        }

        foreach (var line in choices)
        {
            var labels = line.Choice.Options();
            if (line.Node is { } node && !labels.SequenceEqual(line.Labels))
            {
                line.Labels = labels;
                node.Options = [.. Enumerable.Range(0, labels.Count)];
                line.Shown = -1;
            }

            var current = line.Choice.Get();
            if (line.Node is { } shown && current != line.Shown)
            {
                shown.SetValueSilent(current);
                line.Shown = current;
            }
        }

        // A list is only filled while its category is shown: hidden, the game ignores what its lines hide.
        if (page == OptionPage.Properties && properties is not null && options.Properties.Select(p => p.Get()).ToList() is var answers && !(shownProperties?.SequenceEqual(answers) ?? false))
        {
            NativeLists.Show(properties, [.. options.Properties.Zip(answers, (p, a) => new SourceRow(new SourceLine(p.Label, [], false), false, a))], false); // R-885
            shownProperties = answers;
        }

        if (page == OptionPage.Columns && columns is not null && options.Columns.Concat(options.Stats).Select(t => t.Read()).ToList() is var ticks && !(shownColumns?.SequenceEqual(ticks) ?? false))
        {
            NativeLists.Show(columns, [.. LinesOf(options).Select(l => new ColumnRow(l, l.Item?.Read() == true))], false); // R-981
            shownColumns = ticks;
        }

        var categories = options.Categories();
        if (page == OptionPage.Sources && (foldChanged || options.FilterVersion() != shownFilters || !ReferenceEquals(categories, shownCategories)))
        {
            if (shownCategories is not null && !categories.SequenceEqual(shownCategories))
            {
                RebuildCategories(categories);
            }

            if (sources is not null && options.SourcePlaces is { } places)
            {
                NativeLists.Show(
                    sources,
                    [.. SourceGroups.Visible(LinesOf(categories, places), openGroups).Select(l => new SourceRow(l, openGroups.Contains(l.Label), SourceGroups.Choice(RowsOf(l.Categories))))],
                    false); // R-601, R-603
            }

            foldChanged = false;
            foreach (var (line, row) in categoryLines.Zip(RowsOf(categories)))
            {
                var choice = FilterChoices.Of(row);
                line.Choice.SetValueSilent(choice);
                line.Label.TextColor = FilterChoiceNode.ColorOf(choice);
            }

            shownFilters = options.FilterVersion();
            shownCategories = categories;
        }

        foreach (var (box, read) in boxes)
        {
            if (box.IsChecked != read())
            {
                box.SetValueSilent(read());
            }
        }
    }

    private sealed class ChoiceLine(Choice choice)
    {
        public Choice Choice { get; } = choice;

        public DropDownNode<int>? Node { get; set; }

        public IReadOnlyList<string> Labels { get; set; } = [];

        public int Shown { get; set; } = -1;
    }

    private sealed record CategoryLine(string Category, TextNode Label, FilterChoiceNode Choice);
}

/// <summary>A box of the filters window: label, current value, and what checking it does.</summary>
internal sealed record Toggle(string Label, Func<bool> Read, Action<bool> Write);

/// <summary>A drop-down line of the filters window: label, option labels (they may change), current index, what choosing does.</summary>
internal sealed record Choice(string Label, Func<IReadOnlyList<string>> Options, Func<int> Get, Action<int> Set);

/// <summary>R-884: a property to have (include), not to have (exclude), or whatever.</summary>
internal sealed record PropertyChoice(string Label, Func<FilterChoice> Get, Action<FilterChoice> Set);

/// <summary>Spec R-313: "any", "include", "exclude"; "…" for the sources of a group that differ (R-601).</summary>
internal sealed class FilterChoiceNode : DropDownNode<FilterChoice>
{
    private const FilterChoice Mixed = (FilterChoice)byte.MaxValue; // shown, never offered

    public FilterChoiceNode()
        : this(false)
    {
    }

    /// <param name="answers">R-885: "yes" and "no" instead of "include" and "exclude".</param>
    public FilterChoiceNode(bool answers)
    {
        Options = [FilterChoice.Any, FilterChoice.Include, FilterChoice.Exclude];
        GetLabelFunction = c => c switch
        {
            Mixed => "…",
            FilterChoice.Include => L.T(answers ? Text.AnswerYes : Text.Include),
            FilterChoice.Exclude => L.T(answers ? Text.AnswerNo : Text.Exclude),
            _ => L.T(Text.NativeAny),
        };
    }

    public void Show(FilterChoice? choice) => SetValueSilent(choice ?? Mixed);

    public static Vector4 ColorOf(FilterChoice? choice) => choice switch
    {
        FilterChoice.Include => Labels.Green,
        FilterChoice.Exclude => Labels.Red,
        _ => Labels.White,
    };
}

/// <summary>R-981: a line of the choice of columns, and what is ticked.</summary>
internal sealed record ColumnRow(ColumnLine<Toggle> Line, bool On);

/// <summary>R-600: a line of the sources; <see cref="Open"/> for a group, <see cref="Choice"/> null when its sources differ.</summary>
internal sealed record SourceRow(SourceLine Line, bool Open, FilterChoice? Choice);

internal sealed record SourceActions(Action<SourceLine> Fold, Action<SourceLine, FilterChoice> Choose);

/// <summary>R-885: a property of the items, answered by yes or no.</summary>
internal sealed class PropertyRowNode() : SourceRowNode(true), IListItemNode;

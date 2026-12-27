using System.Globalization;
using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Diagnostics;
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

/// <summary>
/// Spec R-324, R-336: settings that are not filters (notifications, outfit counting, 1.0 content), shared with the ImGui window.
/// </summary>
internal sealed class SettingsPage(
    NativeSources sources, Func<IReadOnlyList<(string Id, string Title)>> startPageChoices, Func<IReadOnlyList<(string Id, string Title)>> tabEntries) : NativePage
{
    private const float LabelWidth = 200f;
    private const float ModeWidth = 300f;
    private const float SoundWidth = 140f;
    private const float RowHeight = 28f;
    private const float ScrollRoom = 24f;

    private readonly List<(CheckboxNode Box, Func<bool> Read)> boxes = [];
    private readonly List<TallArea> areas = []; // R-1522
    private StyledBar? preview; // R-493
    private TextNode? languageUse; // R-1520
    private TextNode? measured; // R-1532
    private Task<ObjectMemory>? measure;
    private readonly List<TextNode> tabLabels = []; // R-522
    private DropDownNode<int>? startPage;
    private IReadOnlyList<(string Id, string Title)> startPages = [];
    private int shownOrder = -1;
    private string shownUse = string.Empty;
    private string shownMeasure = string.Empty;

    protected override void Build(ResNode root, Vector2 size)
    {
        startPages = startPageChoices();
        var config = sources.Ui.Config;

        // R-394: one pane per sub-menu, behind a tab bar.
        var tabs = new TabBarNode { Size = new Vector2(size.X, 28f) };
        tabs.AttachNode(root);
        var paneTop = 28f + (2 * Gap);
        ResNode Pane()
        {
            var pane = new ResNode { Position = new Vector2(0f, paneTop), Size = new Vector2(size.X, size.Y - paneTop), IsVisible = false };
            pane.AttachNode(root);
            return pane;
        }

        var general = Pane();
        var tracking = Pane();
        var notifications = Pane();
        var appearance = Pane();
        var order = Pane();
        var debug = Pane();
        var panes = new[] { general, order, tracking, notifications, appearance, debug };
        void Select(ResNode shown)
        {
            foreach (var pane in panes)
            {
                pane.IsVisible = pane == shown;
            }
        }

        tabs.AddTab(L.T(Text.NativeGeneral), () => Select(general));
        tabs.AddTab(L.T(Text.NativeTabs), () => Select(order)); // R-522
        tabs.AddTab(L.T(Text.NativeTracking), () => Select(tracking)); // R-924
        tabs.AddTab(L.T(Text.NativeNotifications), () => Select(notifications)); // R-421
        tabs.AddTab(L.T(Text.NativeAppearance), () => Select(appearance));
        tabs.AddTab(L.T(Text.NativeDebug), () => Select(debug));
        Select(general);

        var scroll = new TallArea(); // R-1522: more lines than the window has room for
        scroll.AttachNode(general);
        root = scroll.ContentNode;
        var y = 0f;
        var startY = y; // R-420: the drop-down is attached last, so that its list is drawn above the boxes
        y += RowHeight + Gap;
        Heading(root, L.T(Text.OutfitSettings), size.X, ref y); // R-445
        Setting(root, L.T(Text.NativeArmoireCounts), () => config.Armoire == ArmoirePolicy.CountAsAcquired,
            on => config.Armoire = on ? ArmoirePolicy.CountAsAcquired : ArmoirePolicy.Exclude, size.X, ref y);
        y += Gap;
        Heading(root, L.T(Text.NativeGlobalFilters), size.X, ref y);
        Setting(root, L.T(Text.ExcludeLegacy), () => config.ExcludeLegacy, on => config.ExcludeLegacy = on, size.X, ref y); // R-1110
        Setting(root, L.T(Text.ExcludePremium), () => config.ExcludePremium, on => config.ExcludePremium = on, size.X, ref y);
        Setting(root, L.T(Text.ExcludeEvents), () => config.ExcludeEvents, on => config.ExcludeEvents = on, size.X, ref y);
        Setting(root, L.T(Text.ExcludePastEvents), () => config.ExcludePastEvents, on => config.ExcludePastEvents = on, size.X, ref y); // R-1162
        Setting(root, L.T(Text.ExcludeOppositeGender), () => config.OppositeGender == OppositeGenderPolicy.Exclude,
            on => config.OppositeGender = on ? OppositeGenderPolicy.Exclude : OppositeGenderPolicy.Include, size.X, ref y);
        Setting(root, L.T(Text.ExcludeGameMaster), () => config.ExcludeGameMaster, on => config.ExcludeGameMaster = on, size.X, ref y);
        y += Gap;
        BuildSpoilers(root, size.X, ref y);
        scroll.Tall = y;
        scroll.Size = general.Size;
        areas.Add(scroll);
        AddText(root, new Vector2(0f, startY), new Vector2(LabelWidth, RowHeight), L.T(Text.NativeStartPage));
        var start = new DropDownNode<int>
        {
            Position = new Vector2(LabelWidth + Gap, startY),
            Size = new Vector2(ModeWidth, RowHeight),
            MaxListOptions = 12,
            Options = [.. Enumerable.Range(0, startPages.Count)],
            GetLabelFunction = i => startPages[i].Title,
            OnOptionSelected = i =>
            {
                config.StartPage = startPages[i].Id;
                sources.Ui.Save();
            },
        };
        start.AttachNode(root);
        var startIndex = Math.Max(0, startPages.ToList().FindIndex(p => p.Id == config.StartPage));
        start.SetValueSilent(startIndex);
        startPage = start;
        BuildTabOrder(order, size);
        BuildTracking(tracking, size.X);

        BuildNotifications(notifications, size);

        root = appearance;
        y = 0f;
        Setting(root, L.T(Text.NativeHideTabBars), () => config.HideTabBars, on => config.HideTabBars = on, size.X, ref y); // R-432
        Setting(root, L.T(Text.QuestStateText), () => config.QuestStateText, on => config.QuestStateText = on, size.X, ref y); // R-1172
        Setting(root, L.T(Text.CompactHeads), () => config.CompactHeads, on => config.CompactHeads = on, size.X, ref y); // R-1329
        Setting(root, L.T(Text.HideDescriptions), () => config.HideDescriptions, on => config.HideDescriptions = on, size.X, ref y); // R-1344
        var noticeY = y; // attached last, its list is over what follows
        y += RowHeight + Gap;
        Heading(root, L.T(Text.NativeBarStyle), size.X, ref y);
        BuildBar(root, y, size.X);
        BuildNotice(root, noticeY);

        var debugScroll = new TallArea(); // R-1522
        debugScroll.AttachNode(debug);
        root = debugScroll.ContentNode;
        y = 0f;
        Heading(root, L.T(Text.NativeDebug), size.X, ref y);
        Setting(root, L.T(Text.NativeSimulateUnread), () => sources.Ui.SimulateUnread, on => sources.Ui.SimulateUnread = on, size.X, ref y); // R-375
        var storyY = y; // attached last, its list is drawn above the buttons
        y += RowHeight + (2 * Gap);
        Heading(root, L.T(Text.NativeNotifications), size.X, ref y); // R-425: one test button per type
        const int Columns = 3;
        var buttonWidth = (size.X - ((Columns - 1) * Gap)) / Columns;
        var types = NotifyTypes();
        for (var i = 0; i < types.Count; i++)
        {
            var (type, title, sample) = types[i];
            var button = new TextButtonNode
            {
                Position = new Vector2((i % Columns) * (buttonWidth + Gap), y + ((i / Columns) * (RowHeight + 4f))),
                Size = new Vector2(buttonWidth, RowHeight),
                String = L.F(Text.NativeTest, title),
                OnClick = () =>
                {
                    var (text, icon) = sample();
                    sources.Notifier?.Send(type, text, icon);
                },
            };
            button.AttachNode(root);
        }

        y += ((types.Count + Columns - 1) / Columns * (RowHeight + 4f)) + Gap;
        BuildMemory(root, size.X - ScrollRoom, ref y);
        BuildSimulation(root, storyY, size.X);
        debugScroll.Tall = y;
        debugScroll.Size = debug.Size;
        areas.Add(debugScroll);
    }

    /// <summary>R-1520, R-1532.</summary>
    private void BuildMemory(ResNode root, float width, ref float y)
    {
        Heading(root, L.T(Text.MemoryTitle), width, ref y);
        languageUse = AddText(root, new Vector2(0f, y), new Vector2(width, 3 * Line));
        languageUse.AlignmentType = AlignmentType.TopLeft;
        languageUse.TextFlags = TextFlags.WordWrap | TextFlags.MultiLine;
        y += (3 * Line) + Gap;
        var button = new TextButtonNode
        {
            Position = new Vector2(0f, y),
            Size = new Vector2(LabelWidth, RowHeight),
            String = L.T(Text.MemoryMeasure),
            OnClick = () =>
            {
                if (measure is null or { IsCompleted: true })
                {
                    measure = sources.MeasureMemory?.Invoke();
                }
            },
        };
        button.AttachNode(root);
        measured = AddText(root, new Vector2(LabelWidth + Gap, y), new Vector2(width - LabelWidth - Gap, RowHeight));
        y += RowHeight + Gap;
        AddText(root, new Vector2(0f, y), new Vector2(width, Line), L.T(Text.MemoryHelp), Labels.Grey);
        y += Line;
    }

    private void SyncMemory()
    {
        if (languageUse is null || measured is null)
        {
            return;
        }

        var told = sources.LanguageUse() is { } use ? $"{use.Now.Tell(L.Language)}\n{use.Most.TellMost(L.Language)}" : string.Empty;
        if (told != shownUse)
        {
            languageUse.String = shownUse = told;
        }

        var result = measure switch
        {
            null => string.Empty,
            { IsCompletedSuccessfully: true } => L.F(Text.MemoryMeasured, measure.Result.Bytes >> 20),
            { IsCompleted: true } => L.T(Text.MemoryFailed),
            _ => L.T(Text.MemoryMeasuring),
        };
        if (result != shownMeasure)
        {
            measured.String = shownMeasure = result;
        }
    }

    /// <summary>R-930, R-933, R-938.</summary>
    private void BuildSpoilers(ResNode root, float width, ref float y)
    {
        var at = y;
        void Rule(Text label, Func<SpoilerRules, bool> read, Action<SpoilerRules, bool> write)
            => Setting(root, L.T(label), () => read(sources.Ui.Config.Spoilers), on => sources.Ui.SetSpoilers(rules => write(rules, on)), width, ref at);
        Heading(root, L.T(Text.NativeSpoilers), width, ref at);
        Rule(Text.SpoilerExpansions, r => r.Expansions, (r, on) => r.Expansions = on);
        Rule(Text.SpoilerQuests, r => r.Quests, (r, on) => r.Quests = on);
        Rule(Text.SpoilerDuties, r => r.Duties, (r, on) => r.Duties = on);
        Rule(Text.SpoilerLevels, r => r.Levels, (r, on) => r.Levels = on);
        Rule(Text.SpoilerMaps, r => r.Maps, (r, on) => r.Maps = on);
        Rule(Text.SpoilerRemove, r => r.Remove, (r, on) => r.Remove = on);
        y = at;
    }

    /// <summary>R-946: the first choice is the real story.</summary>
    private void BuildSimulation(ResNode root, float y, float width)
    {
        AddText(root, new Vector2(0f, y), new Vector2(LabelWidth, RowHeight), L.T(Text.SimulateStory));
        var helpX = LabelWidth + ModeWidth + (2 * Gap);
        AddText(root, new Vector2(helpX, y), new Vector2(width - helpX, RowHeight), L.T(Text.SimulateStoryHelp), Labels.Grey);
        var stages = sources.Epic.Stages;
        string[] labels =
        [
            L.T(Text.SimulateStoryOff), .. stages.Select(s => L.F(Text.SimulateStoryAt, s.Patch, sources.ExpansionName(s.Expansion))), L.T(Text.SimulateStoryEnd),
        ];
        var choice = new DropDownNode<int>
        {
            Position = new Vector2(LabelWidth + Gap, y),
            Size = new Vector2(ModeWidth, RowHeight),
            MaxListOptions = 12,
            Options = [.. Enumerable.Range(0, labels.Length)],
            GetLabelFunction = i => labels[i],
            OnOptionSelected = i => sources.Ui.SimulateStory(i == 0 ? null : i - 1),
        };
        choice.AttachNode(root);
        choice.SetValueSilent(sources.Ui.SimulatedStory is { } stage ? Math.Min(stage + 1, labels.Length - 1) : 0);
    }

    /// <summary>R-924: everything, then each tab, on three columns.</summary>
    private void BuildTracking(ResNode root, float width)
    {
        const int Columns = 3;
        var y = 0f;
        Heading(root, L.T(Text.NativeTracking), width, ref y);
        Setting(root, L.T(Text.TrackingAll), () => !sources.Ui.Config.TrackingOff, sources.Ui.SetTracking, width, ref y);
        AddText(root, new Vector2(0f, y), new Vector2(width, Line), L.T(Text.TrackingAllHelp), Labels.Grey);
        y += Line + Gap;
        Setting(root, L.T(Text.EpicShow), () => !sources.Ui.Config.HideEpic, sources.Ui.SetEpic, width, ref y); // R-944
        y += Gap;
        Heading(root, L.T(Text.TrackingRulesTitle), width, ref y);
        Columned(TrackingRules.All, rule => new Toggle(L.T(TrackingRules.Label(rule)), () => sources.Ui.Applies(rule), on => sources.Ui.SetRule(rule, on))); // R-1120
        Heading(root, L.T(Text.TrackingByTab), width, ref y);
        Columned([.. tabEntries().Where(t => !Sections.IsInformation(t.Id))], entry => sources.Ui.TrackingToggle(entry.Id, entry.Title));

        void Columned<T>(IReadOnlyList<T> entries, Func<T, Toggle> toggleOf)
        {
            var rows = (entries.Count + Columns - 1) / Columns;
            var column = (width - ((Columns - 1) * Gap)) / Columns;
            foreach (var (index, entry) in entries.Index())
            {
                var toggle = toggleOf(entry);
                var at = y + ((index % rows) * (Line + 4f));
                Setting(root, toggle.Label, toggle.Read, toggle.Write, column, ref at, (index / rows) * (column + Gap));
            }

            y += (rows * (Line + 4f)) + Gap;
        }
    }

    /// <summary>R-522: one list per group; one line per place, on three columns, with its up and down buttons.</summary>
    private void BuildTabOrder(ResNode root, Vector2 size)
    {
        const float ResetWidth = 240f;
        const int Columns = 3;
        var y = 0f;
        var reset = new TextButtonNode
        {
            Position = new Vector2(size.X - ResetWidth, -4f),
            Size = new Vector2(ResetWidth, 24f),
            String = L.T(Text.NativeTabOrderReset),
            OnClick = () => sources.Ui.SetTabOrder([]),
        };
        reset.AttachNode(root);
        var columnWidth = (size.X - ((Columns - 1) * 2 * Gap)) / Columns;
        var followed = tabEntries().Count(t => !Sections.IsBelow(t.Id)); // R-724, R-1366: these come first
        List(Text.NativeTabsFollowed, 0, followed);
        y += 2 * Gap;
        List(Text.NativeTabsInformation, followed, tabEntries().Count - followed);

        void List(Text title, int first, int count)
        {
            Heading(root, L.T(title), size.X, ref y);
            var rows = (count + Columns - 1) / Columns;
            for (var i = 0; i < count; i++)
            {
                var index = first + i;
                var position = new Vector2((i / rows) * (columnWidth + (2 * Gap)), y + ((i % rows) * (RowHeight + 4f)));
                void Button(CircleButtonIcon icon, Text tooltip, float x, int step)
                {
                    var button = new CircleButtonNode
                    {
                        Position = position + new Vector2(x, 0f),
                        Size = new Vector2(RowHeight, RowHeight),
                        Icon = icon,
                        TextTooltip = L.T(tooltip),
                        OnClick = () => sources.Ui.SetTabOrder(TabOrder.Move([.. tabEntries().Select(t => t.Id)], index, step)),
                    };
                    button.AttachNode(root);
                }

                if (i > 0)
                {
                    Button(CircleButtonIcon.UpArrow, Text.NativeMoveUp, 0f, -1);
                }

                if (i < count - 1)
                {
                    Button(CircleButtonIcon.ArrowDown, Text.NativeMoveDown, RowHeight + 2f, 1);
                }

                tabLabels.Add(AddText(root, position + new Vector2((2 * RowHeight) + 10f, 0f), new Vector2(columnWidth - (2 * RowHeight) - 10f, RowHeight)));
            }

            y += rows * (RowHeight + 4f);
        }
    }

    /// <summary>R-520, R-522: the titles, and the start page choices, follow the order.</summary>
    private void SyncTabOrder()
    {
        var version = HashCode.Combine(sources.Ui.TabOrderVersion, sources.Ui.TrackingVersion); // R-923
        if (shownOrder == version || startPage is null)
        {
            return;
        }

        shownOrder = version;
        foreach (var (label, entry) in tabLabels.Zip(tabEntries()))
        {
            label.String = entry.Title;
        }

        startPages = startPageChoices();
        startPage.Options = [.. Enumerable.Range(0, startPages.Count)];
        startPage.SetValueSilent(Math.Max(0, startPages.ToList().FindIndex(p => p.Id == sources.Ui.Config.StartPage)));
    }

    /// <summary>R-490 to R-493: shape and colours of the bars, with a framed preview under them.</summary>
    private void BuildBar(ResNode root, float y, float width)
    {
        const float Edge = 1f;
        const float FrameHeight = 64f;
        var config = sources.Ui.Config;
        var shapeY = y;
        y += RowHeight + Gap;
        Color(L.T(Text.BarCustomColor), Configuration.DefaultBarColor, () => config.BarColor, c => config.BarColor = c);
        Color(L.T(Text.BarCustomBack), Configuration.DefaultBarBackColor, () => config.BarBackColor, c => config.BarBackColor = c);
        Color(L.T(Text.BarCustomFilter), Configuration.DefaultBarFilterColor, () => config.BarFilterColor, c => config.BarFilterColor = c); // R-963

        y += Gap;
        AddText(root, new Vector2(0f, y), new Vector2(width, Line), L.T(Text.BarPreview), Labels.Grey);
        y += Line + 2f;
        Fill(new Vector2(0f, y), new Vector2(width, FrameHeight), new Vector4(0f, 0f, 0f, 0.35f));
        Fill(new Vector2(0f, y), new Vector2(width, Edge), Labels.Grey);
        Fill(new Vector2(0f, y + FrameHeight - Edge), new Vector2(width, Edge), Labels.Grey);
        Fill(new Vector2(0f, y), new Vector2(Edge, FrameHeight), Labels.Grey);
        Fill(new Vector2(width - Edge, y), new Vector2(Edge, FrameHeight), Labels.Grey);
        preview = new StyledBar { Position = new Vector2(20f, y + ((FrameHeight - 16f) / 2f)), Size = new Vector2(width - 40f, 16f), Progress = 0.62f, Filter = new FilterShare(0.12f, 0.08f, string.Empty) };
        preview.AttachNode(root);

        // The drop-down last: its list is drawn above the rest.
        AddText(root, new Vector2(0f, shapeY), new Vector2(LabelWidth, RowHeight), L.T(Text.BarCustomShape));
        var shapes = Enum.GetValues<BarShape>();
        var shape = new DropDownNode<int>
        {
            Position = new Vector2(LabelWidth + Gap, shapeY),
            Size = new Vector2(SoundWidth, RowHeight),
            Options = [.. Enumerable.Range(0, shapes.Length)],
            GetLabelFunction = i => L.T(BarShapes.Label(shapes[i])),
            OnOptionSelected = i =>
            {
                config.BarShape = shapes[i];
                sources.Ui.Save();
            },
        };
        shape.AttachNode(root);
        shape.SetValueSilent(Math.Max(0, Array.IndexOf(shapes, config.BarShape)));

        void Fill(Vector2 position, Vector2 size, Vector4 color)
        {
            var node = new ColorImageNode { Position = position, Size = size, DisplayedColor = color };
            node.AttachNode(root);
        }

        void Color(string label, Vector4 standard, Func<Vector4> read, Action<Vector4> write)
        {
            var saved = read();
            var edit = new ColorEditNode
            {
                Position = new Vector2(0f, y),
                Size = new Vector2(LabelWidth + SoundWidth, RowHeight),
                String = label,
                CurrentColor = saved,
                DefaultColor = standard,
                OnColorPreviewed = write, // R-492: seen at once, saved when confirmed
            };
            edit.OnColorConfirmed = c =>
            {
                write(c);
                saved = c;
                sources.Ui.Save();
            };
            edit.OnColorCancelled = () => write(saved);
            edit.AttachNode(root);
            y += RowHeight + 4f;
        }
    }

    /// <summary>R-421, R-425: every notification type, its title and a sample message with its icon.</summary>
    private List<(string Type, string Title, Func<(string Text, uint Icon)> Sample)> NotifyTypes()
    {
        var types = new List<(string, string, Func<(string, uint)>)>
        {
            (Sections.Outfit, OutfitView.Title, () => (L.F(Text.SetCompletedMessage, L.T(Text.NotifyTestItem)), 0u)),
        };
        foreach (var tab in sources.Tabs.Where(t => !Sections.IsInformation(t.Section))) // R-421
        {
            types.Add((tab.Section, tab.Title, () =>
            {
                var entry = tab.View.Entries.FirstOrDefault(e => e.Item.Icon != 0);
                return (NotifyChoices.Unlocked(tab.Title, entry is null ? L.T(Text.NotifyTestItem) : tab.NameOf(entry.Item), L.Language), entry?.Item.Icon ?? 0u);
            }));
        }

        return types;
    }

    /// <summary>R-421 to R-423: per type, the mode and the sound; rows attached bottom first, so that a list is drawn above the rows below.</summary>
    private void BuildNotifications(ResNode root, Vector2 size)
    {
        var config = sources.Ui.Config;
        var y = 0f;
        Heading(root, L.T(Text.NativeNotifications), size.X, ref y);
        var types = NotifyTypes();
        var modes = NotifyChoices.Modes;
        var sounds = NotifyChoices.Sounds(L.Language);
        const float Pitch = RowHeight + 4f;
        var top = y;
        var scroll = new TallArea { Position = new Vector2(0f, top) }; // an open list is drawn over the window, not cut by the area
        scroll.Tall = types.Count * Pitch;
        scroll.Size = new Vector2(size.X, size.Y - 28f - (2 * Gap) - top);
        areas.Add(scroll);
        scroll.AttachNode(root);
        root = scroll.ContentNode;
        for (var i = types.Count - 1; i >= 0; i--)
        {
            var (type, title, _) = types[i];
            var rowY = i * Pitch;
            AddText(root, new Vector2(0f, rowY), new Vector2(LabelWidth, RowHeight), title);
            var setting = sources.Notifier?.SettingOf(type) ?? NotifySetting.Off;
            void Save(Func<NotifySetting, NotifySetting> change)
            {
                config.Notifications[type] = change(sources.Notifier?.SettingOf(type) ?? NotifySetting.Off);
                sources.Ui.Save();
            }

            var sound = new DropDownNode<int>
            {
                Position = new Vector2(LabelWidth + Gap + ModeWidth + Gap, rowY),
                Size = new Vector2(SoundWidth, RowHeight),
                MaxListOptions = 10,
                Options = [.. Enumerable.Range(0, sounds.Count)],
                GetLabelFunction = n => sounds[n],
                OnOptionSelected = n => Save(s => NotifyChoices.WithSound(s, n)),
            };
            sound.AttachNode(root);
            sound.SetValueSilent(setting.Sound);
            var listen = new CircleButtonNode // R-428
            {
                Position = new Vector2(LabelWidth + Gap + ModeWidth + Gap + SoundWidth + Gap, rowY),
                Size = new Vector2(RowHeight, RowHeight),
                Icon = CircleButtonIcon.Volume,
                TextTooltip = L.T(Text.NativeListen),
                OnClick = () => Services.Notifier.Preview((sources.Notifier?.SettingOf(type) ?? NotifySetting.Off).Sound),
            };
            listen.AttachNode(root);
            var mode = new DropDownNode<int>
            {
                Position = new Vector2(LabelWidth + Gap, rowY),
                Size = new Vector2(ModeWidth, RowHeight),
                MaxListOptions = 10,
                Options = [.. Enumerable.Range(0, modes.Count)],
                GetLabelFunction = m => NotifyChoices.ModeLabel(modes[m].Mode, modes[m].Channel, L.Language),
                OnOptionSelected = m => Save(s => NotifyChoices.WithMode(s, m)),
            };
            mode.AttachNode(root);
            mode.SetValueSilent(NotifyChoices.IndexOf(setting));
        }
    }

    protected override void ReleaseNodes()
    {
        boxes.Clear();
        areas.Clear();
        preview = null;
        languageUse = null;
        measured = null;
        tabLabels.Clear();
        startPage = null;
        shownOrder = -1;
        shownUse = string.Empty;
        shownMeasure = string.Empty;
    }

    public override void Refresh()
    {
        SyncTabOrder();
        preview?.Sync(); // R-492, R-493
        areas.ForEach(a => a.Tick());
        SyncMemory();

        foreach (var (box, read) in boxes)
        {
            if (box.IsChecked != read())
            {
                box.SetValueSilent(read()); // changed in the ImGui window
            }
        }
    }

    /// <summary>R-396: the default category style.</summary>
    private static void Heading(ResNode root, string text, float width, ref float y)
        => y += NativeSeparator.Category(root, text, new Vector2(0f, y), width);

    /// <summary>R-1211.</summary>
    private void BuildNotice(ResNode root, float y)
    {
        var label = new TextNode { Position = new Vector2(0f, y), Size = new Vector2(LabelWidth, RowHeight), AlignmentType = AlignmentType.Left, String = L.T(Text.ScheduleNotice) };
        label.AttachNode(root);
        var choice = new DropDownNode<int>
        {
            Position = new Vector2(LabelWidth + Gap, y),
            Size = new Vector2(ModeWidth, RowHeight),
            Options = [5, 10, 15, 20, 30],
            GetLabelFunction = minutes => L.F(Text.ScheduleMinutes, minutes),
            OnOptionSelected = minutes =>
            {
                sources.Ui.Config.ScheduleNotice = minutes;
                sources.Ui.Save();
            },
        };
        choice.AttachNode(root);
        choice.SetValueSilent(sources.Ui.Config.ScheduleNotice);
    }

    private void Setting(ResNode root, string label, Func<bool> read, Action<bool> write, float width, ref float y, float x = 0f)
    {
        var box = new CheckboxNode
        {
            Position = new Vector2(x, y),
            Size = new Vector2(width, 20f),
            String = label,
            OnChecked = on =>
            {
                write(on);
                sources.Ui.Save();
            },
        };
        box.AttachNode(root);
        box.SetValueSilent(read());
        boxes.Add((box, read));
        y += Line + 4f;
    }
}

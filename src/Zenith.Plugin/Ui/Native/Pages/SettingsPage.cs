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

/// <summary>
/// Spec R-324, R-336: settings that are not filters (notifications, outfit counting, 1.0 content), shared with the ImGui window.
/// </summary>
internal sealed class SettingsPage(
    NativeSources sources, Func<IReadOnlyList<(string Id, string Title)>> startPageChoices) : NativePage
{
    private const float LabelWidth = 200f;
    private const float ModeWidth = 300f;
    private const float LogbookLabelWidth = 340f; // R-2288
    private const float ExampleWidth = 560f;
    private const float SoundWidth = 140f;
    private const float RowHeight = 28f;
    private const float ScrollRoom = 24f;

    private readonly List<(CheckboxNode Box, Func<bool> Read)> boxes = [];
    private readonly List<TallArea> areas = []; // R-1522
    private StyledBar? preview; // R-493
    private StyledBar? previewDone; // R-1611
    private readonly TabSettings tabSettings = new(sources); // F239
    private Action? showLogbook;
    private bool logbookWanted;
    private readonly MarkerExamples examples = new(sources); // F240
    private ResNode? examplesPane;
    private readonly List<(ResNode Holder, DropDownNode<int> Choice, Func<bool> On)> dependents = []; // R-2288
    private DropDownNode<int>? startPage;
    private TextInputNode? keysField; // R-2180
    private TextNode? keysNote;
    private bool choosingKeys;
    private bool keysAnswered;
    private bool keysWritten; // the field wrote what was typed
    private IReadOnlyList<(string Id, string Title)> startPages = [];
    private int shownOrder = -1;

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
        var logbook = Pane();
        var appearance = Pane();
        var order = Pane();
        var debug = Pane();
        var panes = new[] { general, logbook, order, appearance, debug };
        void Select(ResNode shown)
        {
            foreach (var pane in panes)
            {
                pane.IsVisible = pane == shown;
            }
        }

        tabs.AddTab(L.T(Text.NativeGeneral), () => Select(general));
        tabs.AddTab(L.T(Text.NativeInterface), () => Select(appearance)); // R-2292
        tabs.AddTab(L.T(Text.NativeTabs), () => Select(order)); // R-522
        tabs.AddTab(L.T(Text.LogbookTitle), () => Select(logbook)); // R-2280
        tabs.AddTab(L.T(Text.NativeDebug), () => Select(debug));
        Select(general);
        showLogbook = () => tabs.SelectTab(L.T(Text.LogbookTitle));

        var scroll = new TallArea(); // R-1490, R-1522: more lines than the window has room for
        scroll.AttachNode(general);
        root = scroll.ContentNode;
        var y = 0f;
        BuildTracking(root, size.X - ScrollRoom, ref y); // R-2291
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
        if (sources.Shortcut is not null)
        {
            Heading(root, L.T(Text.ShortcutsTitle), size.X - ScrollRoom, ref y); // R-2294
            BuildShortcut(root, y, size.X - ScrollRoom);
            y += RowHeight + Gap;
            BuildHover(root, size.X - ScrollRoom, ref y);
        }

        scroll.Tall = y;
        scroll.Size = general.Size;
        areas.Add(scroll);
        BuildLogbook(logbook, logbook.Size);
        tabSettings.Build(order, order.Size);
        BuildInterface(appearance);

        root = debug;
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
                    sources.Notifier?.Send(type, sample());
                },
            };
            button.AttachNode(root);
        }

        BuildSimulation(root, storyY, size.X);
    }

    /// <summary>R-2292: what is hidden, what is pointed out, and how it all looks.</summary>
    private void BuildInterface(ResNode pane)
    {
        var config = sources.Ui.Config;
        var scroll = new TallArea();
        scroll.AttachNode(pane);
        var root = scroll.ContentNode;
        var width = pane.Width - ScrollRoom;
        var y = RowHeight + (2 * Gap); // under the first drop-down, attached last: its list is over what follows
        BuildSpoilers(root, width, ref y);
        y += Gap;
        Heading(root, L.T(Text.ShopColoursTitle), width, ref y); // R-1961
        Marker(MarkerSample.Wished, Text.ShopColours, () => config.ShopColours, on => config.ShopColours = on);
        Marker(MarkerSample.Obtained, Text.ShopObtained, () => config.ShopObtained, on => config.ShopObtained = on);
        Marker(MarkerSample.Container, Text.TooltipBar, () => config.TooltipBar, on => config.TooltipBar = on); // R-2071
        AddText(root, new Vector2(0f, y), new Vector2(LogbookLabelWidth, MarkerExamples.Height), L.T(Text.ShopMissing));
        examples.Add(root, new Vector2(LogbookLabelWidth + Gap, y), ExampleWidth, MarkerSample.Missing, () => config.StarTypes.Count > 0);
        y += MarkerExamples.Height + 4f;
        BuildStars(root, width, ref y);
        examplesPane = pane;
        y += Gap;
        Heading(root, L.T(Text.NativeAppearance), width, ref y);
        Setting(root, L.T(Text.NativeHideTabBars), () => config.HideTabBars, on => config.HideTabBars = on, width, ref y); // R-432
        Setting(root, L.T(Text.QuestStateText), () => config.QuestStateText, on => config.QuestStateText = on, width, ref y); // R-1172
        Setting(root, L.T(Text.CompactHeads), () => config.CompactHeads, on => config.CompactHeads = on, width, ref y); // R-1329
        Setting(root, L.T(Text.HideDescriptions), () => config.HideDescriptions, on => config.HideDescriptions = on, width, ref y); // R-1344
        var noticeY = y; // attached last, its list is over what follows
        y += RowHeight + Gap;
        var cardY = y;
        y += RowHeight + Gap;
        Heading(root, L.T(Text.NativeBarStyle), width, ref y);
        scroll.Tall = BuildBar(root, y, width);
        BuildNotice(root, noticeY);
        BuildCardPlace(root, cardY);
        BuildStartPage(root, 0f);
        scroll.Size = pane.Size;
        areas.Add(scroll);

        void Marker(MarkerSample sample, Text label, Func<bool> read, Action<bool> write) // R-2300: its example is on its line
        {
            var boxY = y + 4f;
            Setting(root, L.T(label), read, write, LogbookLabelWidth, ref boxY);
            examples.Add(root, new Vector2(LogbookLabelWidth + Gap, y), ExampleWidth, sample, read);
            y += MarkerExamples.Height + 4f;
        }
    }

    /// <summary>R-420, R-2431.</summary>
    private void BuildStartPage(ResNode root, float y)
    {
        AddText(root, new Vector2(0f, y), new Vector2(LabelWidth, RowHeight), L.T(Text.NativeStartPage));
        var start = new DropDownNode<int>
        {
            Position = new Vector2(LabelWidth + Gap, y),
            Size = new Vector2(ModeWidth, RowHeight),
            MaxListOptions = 12,
            Options = [.. Enumerable.Range(0, startPages.Count)],
            GetLabelFunction = i => startPages[i].Title,
            OnOptionSelected = i =>
            {
                sources.Ui.Config.StartPage = startPages[i].Id;
                sources.Ui.Save();
            },
        };
        start.AttachNode(root);
        start.SetValueSilent(StartIndex());
        startPage = start;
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

    /// <summary>R-2460: what the shortcut opens under the mouse, on two columns.</summary>
    private void BuildHover(ResNode root, float width, ref float y)
    {
        const int Columns = 2;
        const float HelpRoom = 24f + Gap;
        Heading(root, L.T(Text.HoverTitle), width, ref y);
        AddText(root, new Vector2(0f, y), new Vector2(width, RowHeight), L.T(Text.HoverHelp), Inks.Grey);
        y += RowHeight;
        var off = sources.Ui.Config.HoverOff;
        var column = (width - Gap) / Columns;
        var next = y;
        foreach (var (index, kind) in HoverKinds.All.Index())
        {
            var at = y;
            var box = Setting(root, HoverLabel(kind), () => HoverKinds.Has(off, kind), on => _ = on ? off.Remove(kind.ToString()) : off.Add(kind.ToString()), column - HelpRoom, ref at, index % Columns * (column + Gap));
            if (HoverNote(kind) is { } note)
            {
                Help(root, box, L.T(note));
            }

            next = at;
            if (index % Columns == Columns - 1)
            {
                y = at;
            }
        }

        y = next + Gap;
    }

    private static string HoverLabel(HoverKind kind) => L.T(kind switch
    {
        HoverKind.Item => Text.InfoItems,
        HoverKind.Collection => Text.HoverCollection,
        HoverKind.Line => Text.HoverLine,
        HoverKind.Person => Text.TabNpcs,
        HoverKind.Monster => Text.TabMonsters,
        HoverKind.Beast => Text.TabBeasts,
        HoverKind.Player => Text.HoverPlayer,
        HoverKind.Node => Text.HoverNode,
        _ => Text.HoverCoffer,
    });

    private static Text? HoverNote(HoverKind kind) => kind switch
    {
        HoverKind.Collection => Text.HoverCollectionHelp,
        HoverKind.Beast => Text.HoverBeastHelp,
        HoverKind.Player => Text.HoverPlayerHelp,
        HoverKind.Coffer => Text.HoverCofferHelp,
        _ => null,
    };

    /// <summary>R-946: the first choice is the real story.</summary>
    private void BuildSimulation(ResNode root, float y, float width)
    {
        AddText(root, new Vector2(0f, y), new Vector2(LabelWidth, RowHeight), L.T(Text.SimulateStory));
        var helpX = LabelWidth + ModeWidth + (2 * Gap);
        AddText(root, new Vector2(helpX, y), new Vector2(width - helpX, RowHeight), L.T(Text.SimulateStoryHelp), Inks.Grey);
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

    /// <summary>R-2150: one box for each type, on three columns, under what they are for.</summary>
    private void BuildStars(ResNode root, float width, ref float y)
    {
        const int Columns = 3;
        const float Indent = 20f;
        width -= Indent;
        var rows = (StarTypes.All.Count + Columns - 1) / Columns;
        var column = (width - ((Columns - 1) * Gap)) / Columns;
        foreach (var (index, section) in StarTypes.All.Index())
        {
            var toggle = sources.Ui.StarToggle(section, section == Sections.Outfit ? L.T(Text.FamilyEquipment) : Labels.Of(Enum.Parse<CollectibleKind>(section)));
            var at = y + ((index % rows) * (Line + 4f));
            Setting(root, toggle.Label, toggle.Read, toggle.Write, column, ref at, Indent + ((index / rows) * (column + Gap)));
        }

        y += rows * (Line + 4f);
    }

    /// <summary>R-924: everything, then the rules; each tab is in <see cref="TabSettings"/>.</summary>
    private void BuildTracking(ResNode root, float width, ref float y)
    {
        Heading(root, L.T(Text.NativeTracking), width, ref y);
        Setting(root, L.T(Text.EpicShow), () => !sources.Ui.Config.HideEpic, sources.Ui.SetEpic, width, ref y); // R-944
        var tracking = Setting(root, L.T(Text.TrackingAll), () => !sources.Ui.Config.TrackingOff, sources.Ui.SetTracking, width, ref y);
        Help(root, tracking, L.T(Text.TrackingAllHelp)); // R-2402
        var config = sources.Ui.Config;
        var languages = Setting(root, L.T(Text.OtherLanguages), () => config.OtherLanguages, on => config.OtherLanguages = on, width, ref y); // R-1490
        Help(root, languages, L.T(Text.OtherLanguagesHelp)); // R-2430
        var combat = Setting(root, L.T(Text.CombatLock), () => config.CombatLock, on => config.CombatLock = on, width, ref y); // R-2456
        Help(root, combat, L.T(Text.CombatLockHelp));
        foreach (var rule in TrackingRules.OfAll) // R-1120
        {
            Setting(root, L.T(TrackingRules.Setting(rule)), () => sources.Ui.Applies(rule), on => sources.Ui.SetRule(rule, on), width, ref y);
        }

        y += Gap;
    }

    /// <summary>R-2280: the logbook and its reminders.</summary>
    private void BuildLogbook(ResNode pane, Vector2 size)
    {
        var config = sources.Ui.Config;
        var scroll = new TallArea();
        scroll.AttachNode(pane);
        var root = scroll.ContentNode;
        var width = size.X - ScrollRoom;
        var y = 0f;
        Heading(root, L.T(Text.LogbookTitle), width, ref y); // R-2095
        Setting(root, L.T(Text.LogbookShown), () => config.Logbook, on => config.Logbook = on, width, ref y); // R-2230
        var dutyY = y + 4f; // in the middle of its line
        Setting(root, L.T(Text.LogbookInDuties), () => config.LogbookInDuties, on => config.LogbookInDuties = on, LogbookLabelWidth, ref dutyY); // R-2231
        BuildLootWindow(root, y); // R-1933
        y += RowHeight + Gap;
        var hideY = y + 4f;
        Setting(root, L.T(Text.LogbookHideAfter), () => config.LogbookAutoHide, on => config.LogbookAutoHide = on, LogbookLabelWidth, ref hideY); // R-2289
        BuildHideAfter(root, y);
        y += RowHeight + (2 * Gap);
        Heading(root, L.T(Text.LogbookOpeningTitle), width, ref y);
        foreach (var (call, label) in new[] { (LogbookCalls.Reminders, Text.LogbookCallReminders), (LogbookCalls.Vistas, Text.LogbookCallVistas), (LogbookCalls.Fish, Text.LogbookCallFish) }) // R-2140
        {
            Setting(root, L.T(label), () => config.LogbookCalls.HasFlag(call), on => config.LogbookCalls = on ? config.LogbookCalls | call : config.LogbookCalls & ~call, width, ref y);
        }

        y += Gap;
        Heading(root, L.T(Text.LogbookSectionsTitle), width, ref y); // R-2288
        foreach (var section in LogbookInfo.All)
        {
            Setting(root, L.T(LogbookInfo.Label(section)), () => !config.LogbookHidden.HasFlag(section), on => config.LogbookHidden = on ? config.LogbookHidden & ~section : config.LogbookHidden | section, width, ref y);
        }

        y += Gap;
        Heading(root, L.T(Text.Reminders), width, ref y); // R-2112
        Setting(root, L.T(Text.RemindersShown), () => config.Reminders, on => config.Reminders = on, width, ref y);
        foreach (var kind in Reminders.All)
        {
            Setting(root, L.T(Reminders.Label(kind)), () => !config.RemindersHidden.HasFlag(kind), on => config.RemindersHidden = on ? config.RemindersHidden & ~kind : config.RemindersHidden | kind, width, ref y);
        }

        scroll.Tall = y;
        scroll.Size = pane.Size;
        areas.Add(scroll);
    }

    /// <summary>R-520: the start page choices follow the order.</summary>
    private void SyncTabOrder()
    {
        var version = HashCode.Combine(sources.Ui.TabOrderVersion, sources.Ui.TrackingVersion); // R-923
        if (shownOrder == version || startPage is null)
        {
            return;
        }

        shownOrder = version;
        startPages = startPageChoices();
        startPage.Options = [.. Enumerable.Range(0, startPages.Count)];
        startPage.SetValueSilent(StartIndex());
    }

    /// <summary>The page chosen, else the first one: before it is the page last shown (R-2190).</summary>
    private int StartIndex() => startPages.ToList().FindIndex(p => p.Id == sources.Ui.Config.StartPage) is >= 0 and var chosen ? chosen : 1;

    /// <summary>R-490 to R-493: shape and colours of the bars, with a framed preview under them.</summary>
    /// <returns>Where it ends.</returns>
    private float BuildBar(ResNode root, float y, float width)
    {
        const float Edge = 1f;
        const float FrameHeight = 64f;
        var config = sources.Ui.Config;
        var shapeY = y;
        y += RowHeight + Gap;
        Color(L.T(Text.BarCustomColor), Configuration.DefaultBarColor, () => config.BarColor, c => config.BarColor = c);
        Color(L.T(Text.BarCustomDone), Configuration.DefaultBarDoneColor, () => config.BarDoneColor, c => config.BarDoneColor = c); // R-1611
        Color(L.T(Text.BarCustomBack), Configuration.DefaultBarBackColor, () => config.BarBackColor, c => config.BarBackColor = c);
        Color(L.T(Text.BarCustomFilter), Configuration.DefaultBarFilterColor, () => config.BarFilterColor, c => config.BarFilterColor = c); // R-963

        y += Gap;
        AddText(root, new Vector2(0f, y), new Vector2(width, Line), L.T(Text.BarPreview), Inks.Grey);
        y += Line + 2f;
        Fill(new Vector2(0f, y), new Vector2(width, FrameHeight), new Vector4(0f, 0f, 0f, 0.35f));
        Fill(new Vector2(0f, y), new Vector2(width, Edge), Inks.Grey);
        Fill(new Vector2(0f, y + FrameHeight - Edge), new Vector2(width, Edge), Inks.Grey);
        Fill(new Vector2(0f, y), new Vector2(Edge, FrameHeight), Inks.Grey);
        Fill(new Vector2(width - Edge, y), new Vector2(Edge, FrameHeight), Inks.Grey);
        preview = new StyledBar { Position = new Vector2(20f, y + 12f), Size = new Vector2(width - 40f, 16f), Progress = 0.62f, Filter = new FilterShare(0.12f, 0.08f, string.Empty) };
        preview.AttachNode(root);
        previewDone = new StyledBar { Position = new Vector2(20f, y + FrameHeight - 28f), Size = new Vector2(width - 40f, 16f), Progress = 1f };
        previewDone.AttachNode(root);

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
        return y + FrameHeight;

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

    /// <summary>R-421, R-425: every notification type, its title and a sample.</summary>
    private List<(string Type, string Title, Func<Announcement> Sample)> NotifyTypes()
    {
        var types = new List<(string, string, Func<Announcement>)>
        {
            (Sections.Outfit, OutfitView.Title, () =>
            {
                var set = sources.Outfits.View.Entries.FirstOrDefault()?.Set;
                return Announcement.Completed(set?.Name ?? L.T(Text.NotifyTestItem), set is null ? 0 : sources.Outfits.IconOf(set.SetId), L.Language, set?.SetId ?? 0);
            }),
        };
        foreach (var tab in sources.Tabs.Where(TabSettings.Notifies))
        {
            types.Add((tab.Section, tab.Title, () =>
            {
                var entry = tab.View.Entries.FirstOrDefault(e => e.Item.Icon != 0);
                return Announcement.Unlocked(tab.Title, entry is null ? L.T(Text.NotifyTestItem) : tab.NameOf(entry.Item), entry?.Item.Icon ?? 0u, L.Language, entry is null ? 0 : tab.ItemOf(entry.Item.Id));
            }));
        }

        return types;
    }

    /// <summary>R-1685.</summary>
    private void BuildCardPlace(ResNode root, float y)
    {
        AddText(root, new Vector2(0f, y), new Vector2(LabelWidth, RowHeight), L.T(Text.CardPlaceLabel));
        var place = new DropDownNode<int>
        {
            Position = new Vector2(LabelWidth + Gap, y),
            Size = new Vector2(ModeWidth, RowHeight),
            MaxListOptions = 2,
            Options = [(int)CardPlace.Atma, (int)CardPlace.Notices],
            GetLabelFunction = p => L.T(p == (int)CardPlace.Notices ? Text.CardPlaceNotices : Text.CardPlaceAtma),
            OnOptionSelected = p =>
            {
                sources.Ui.Config.CardPlace = (CardPlace)p;
                sources.Ui.Save();
            },
        };
        place.AttachNode(root);
        place.SetValueSilent((int)sources.Ui.Config.CardPlace);
    }

    protected override void ReleaseNodes()
    {
        boxes.Clear();
        areas.Clear();
        preview = null;
        previewDone = null;
        tabSettings.Release();
        showLogbook = null;
        dependents.Clear();
        examples.Release();
        examplesPane = null;
        startPage = null;
        (keysField, keysNote, choosingKeys) = (null, null, false);
        shownOrder = -1;
    }

    protected override void OnHidden()
    {
        if (choosingKeys)
        {
            keysField?.ClearFocus();
        }
    }

    /// <summary>R-2280: at the next refresh, once built.</summary>
    public void OpenLogbook() => logbookWanted = true;

    public override void Refresh()
    {
        if (logbookWanted)
        {
            logbookWanted = false;
            showLogbook?.Invoke();
        }

        tabSettings.Sync();
        if (examplesPane?.IsVisible == true)
        {
            examples.Sync();
        }

        foreach (var (holder, choice, on) in dependents)
        {
            if (choice.IsEnabled != on())
            {
                choice.IsEnabled = on();
                holder.Alpha = on() ? 1f : 0.45f; // under the mouse, the drop-down alone would light up again
            }
        }

        ReadKeys();
        SyncTabOrder();
        previewDone?.Sync();
        preview?.Sync(); // R-492, R-493
        areas.ForEach(a => a.Tick());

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

    /// <summary>R-2101.</summary>
    private void BuildHideAfter(ResNode root, float y)
    {
        var choice = new DropDownNode<int>
        {
            Size = new Vector2(ModeWidth, RowHeight),
            Options = [5, 10, 15, 30, 60, 120, 300],
            GetLabelFunction = seconds => L.F(Text.LogbookSeconds, seconds),
            OnOptionSelected = seconds =>
            {
                sources.Ui.Config.LogbookHideAfter = seconds;
                sources.Ui.Save();
            },
        };
        BesideBox(root, y, choice, () => sources.Ui.Config.LogbookAutoHide);
        choice.SetValueSilent(sources.Ui.Config.LogbookHideAfter);
    }

    /// <summary>R-1933.</summary>
    private void BuildShortcut(ResNode root, float y, float width)
    {
        if (sources.Shortcut is null)
        {
            return;
        }

        AddText(root, new Vector2(0f, y), new Vector2(LabelWidth, RowHeight), L.T(Text.Shortcut));
        const float NoteLeft = LabelWidth + ModeWidth + (3 * Gap);
        keysNote = AddText(root, new Vector2(NoteLeft, y), new Vector2(width - NoteLeft, RowHeight), string.Empty, Inks.Grey);
        keysField = new TextInputNode // the game gives it the keyboard: the keys pressed there do nothing else
        {
            Position = new Vector2(LabelWidth + Gap, y),
            Size = new Vector2(ModeWidth, RowHeight),
            PlaceholderString = L.T(Text.ShortcutNone),
            AutoSelectAll = false,
            OnFocused = () => ChooseKeys(true),
            OnUnfocused = () => ChooseKeys(false),
            OnInputReceived = _ => keysWritten = true,
        };
        keysField.AttachNode(root);
        ChooseKeys(false);
    }

    private void ChooseKeys(bool on)
    {
        choosingKeys = on;
        keysAnswered = false;
        keysWritten = true;
        if (keysNote is null || sources.Shortcut is not { } shortcut)
        {
            return;
        }

        var used = on ? [] : shortcut.UsedBy();
        keysNote.String = on ? L.T(Text.ShortcutPress) : used.Count > 0 ? L.F(Text.ShortcutUsed, string.Join(", ", used)) : string.Empty; // R-2182
        keysNote.TextColor = used.Count > 0 ? Inks.Yellow : Inks.Grey;
        keysNote.TextTooltip = used.Count > 0 ? L.T(Text.ShortcutUsedHelp) : string.Empty;
    }

    /// <summary>R-2180: the keys pressed while the field is chosen.</summary>
    private void ReadKeys()
    {
        if (keysField is null || sources.Shortcut is not { } shortcut)
        {
            return;
        }

        if (choosingKeys)
        {
            var (answer, combo) = shortcut.Read();
            if (keysAnswered && answer == KeyAnswer.None)
            {
                keysField.ClearFocus(); // once the keys are up: the game would take them for itself
            }
            else if (!keysAnswered && answer != KeyAnswer.None)
            {
                keysAnswered = keysWritten = true;
                if (answer != KeyAnswer.Cancelled)
                {
                    shortcut.Combo = combo;
                }
            }
        }

        if (keysWritten)
        {
            keysWritten = false;
            keysField.SetValueSilent(shortcut.Name);
        }
    }

    private void BuildLootWindow(ResNode root, float y)
    {
        var choice = new DropDownNode<int>
        {
            Size = new Vector2(ModeWidth, RowHeight),
            Options = [(int)LootWindowMode.Missing, (int)LootWindowMode.Always, (int)LootWindowMode.Never],
            GetLabelFunction = mode => L.T((LootWindowMode)mode switch { LootWindowMode.Always => Text.LootWindowAlways, LootWindowMode.Never => Text.LootWindowNever, _ => Text.LootWindowMissing }),
            OnOptionSelected = mode =>
            {
                sources.Ui.Config.LootWindow = (LootWindowMode)mode;
                sources.Ui.Save();
            },
        };
        BesideBox(root, y, choice, () => sources.Ui.Config.LogbookInDuties);
        choice.SetValueSilent((int)sources.Ui.Config.LootWindow);
    }

    /// <summary>R-2288, R-2289: a drop-down on the line of a box, greyed out without it.</summary>
    private void BesideBox(ResNode root, float y, DropDownNode<int> choice, Func<bool> on)
    {
        var holder = new ResNode { Position = new Vector2(LogbookLabelWidth + Gap, y), Size = new Vector2(ModeWidth, RowHeight) };
        holder.AttachNode(root);
        choice.AttachNode(holder);
        dependents.Add((holder, choice, on));
    }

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

    private CheckboxNode Setting(ResNode root, string label, Func<bool> read, Action<bool> write, float width, ref float y, float x = 0f)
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
        return box;
    }

    /// <summary>R-2402: a "?" after a box, only for its tooltip. It looks disabled but is not: the tooltip would be lost.</summary>
    private static void Help(ResNode root, CheckboxNode box, string text)
    {
        const float Side = 24f;
        var holder = new ResNode { Position = new Vector2(box.X + box.Width + Gap, box.Y + ((box.Height - Side) / 2f)), Size = new Vector2(Side, Side), Alpha = 0.6f };
        holder.AttachNode(root);
        var help = new CircleButtonNode { Size = new Vector2(Side, Side), Icon = CircleButtonIcon.QuestionMark, TextTooltip = text };
        help.AttachNode(holder);
    }
}

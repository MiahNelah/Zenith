using Zenith.Core.Notifications;
using System.Numerics;
using Zenith.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace Zenith.Ui.Native;

/// <summary>
/// Spec F28: the native window. A side bar (R-270) selects the page: recap, wishlist, or a collectible section;
/// outfit sets (R-283). Display only: every figure comes from <see cref="DisplayRows"/>.
/// </summary>
internal sealed unsafe class CollectionAddon : NativeAddon
{
    public static readonly Vector2 WindowSize = new(1120f, 660f); // R-905

    private const string RecapId = "Recap";
    private const string EpicId = "Epic"; // F93
    internal const string AdviceId = "Advice"; // F39
    internal const string AdviceSettingsId = "SettingsAdvice"; // R-551: the game cuts window names, so the difference comes first
    private const string SettingsId = "Settings";
    private const string SearchId = "Search"; // F241

    /// <summary>R-910: the settings window of a section; a digit first, which no section starts with (see above).</summary>
    internal static string SettingsOf(string section, bool tracking) => $"0{section}{(tracking ? string.Empty : "-")}";

    /// <summary>R-921: another window when the tab is not followed, its filters are not the same.</summary>
    internal static string FiltersOf(string section, bool followed) => followed ? section : $"{section}-";

    private const float SidebarWidth = 54f; // R-1920
    private const float Gap = 8f;
    private const int PinnedMost = 4; // see Pinned
    private const float GearSize = 28f;
    private const float SearchWidth = 520f;

    private readonly NativeSources sources;
    private readonly Dictionary<string, NativePage> pages = new(StringComparer.Ordinal);
    private readonly HashSet<string> nativeSections;
    private RailNode? rail; // R-1920
    private TabStripNode? strip; // R-1921
    private readonly Dictionary<string, string> lastOf = new(StringComparer.Ordinal); // R-1921: the tab last shown, by family
    private readonly Dictionary<string, float> topOf = new(StringComparer.Ordinal); // where each page was built, by page
    private string current = RecapId;
    private int shownWishes = -1;
    private int shownAdvice = -1;
    private int shownOrder = -1;
    private IReadOnlySet<string> finished = new HashSet<string>(); // R-1590
    private IReadOnlySet<string> finishedGroups = new HashSet<string>(); // R-1925: a tab with those under it
    private long finishedAt;
    private bool? shownHideBars;
    private int? shownTracking; // R-921

    private readonly Action closeOptions;
    private readonly Action moved;
    private readonly PreviewLinks preview;
    private readonly SettingsPage settings;
    private readonly SearchPage search; // F241
    private TextInputNode? searchInput;
    private string beforeSearch = RecapId;
    private bool closing; // R-2318: the mouse is on the close button
    private bool escapeHeld;
    private long cancelledAt;
    private readonly Dictionary<string, CardPage> cards = new(StringComparer.Ordinal); // R-1727, by section
    private string? listOnce; // R-1726: the section, for a line that no card has
    private Vector2? shownAt;

    public CollectionAddon(NativeSources sources, Action<string, Func<SectionOptions>> openOptions, Action closeOptions, PreviewLinks preview, Action moved)
    {
        this.sources = sources;
        this.closeOptions = closeOptions;
        this.moved = moved;
        this.preview = preview;
        pages[RecapId] = new RecapPage(sources, Navigate);
        pages[EpicId] = new EpicPage(sources); // F93
        pages[MainWindow.WishlistId] = new WishlistPage(sources, openOptions, Open, preview); // F107
        pages[AdviceId] = new AdvicePage(sources, openOptions, Open); // F39, R-442
        pages[Sections.Outfit] = new OutfitPage(sources, openOptions, preview);
        foreach (var tab in sources.Tabs.Where(t => !Core.Collectibles.SideContents.Replaced(t.Section)))
        {
            pages[tab.Section] = tab.Kind == Core.Collectibles.CollectibleKind.SideContent ? new SideContentPage(sources, preview) /* F174 */ : new SectionPage(tab, sources, openOptions, preview, Open, tab.Kind is Core.Collectibles.CollectibleKind.Dungeon or Core.Collectibles.CollectibleKind.VariantDungeon or Core.Collectibles.CollectibleKind.DeepDungeon or Core.Collectibles.CollectibleKind.TreasureDungeon or Core.Collectibles.CollectibleKind.Trial or Core.Collectibles.CollectibleKind.Raid or Core.Collectibles.CollectibleKind.AllianceRaid or Core.Collectibles.CollectibleKind.Tribe or Core.Collectibles.CollectibleKind.Delivery or Core.Collectibles.CollectibleKind.Event or Core.Collectibles.CollectibleKind.Job or Core.Collectibles.CollectibleKind.HuntingLog or Core.Collectibles.CollectibleKind.AetherCurrent or Core.Collectibles.CollectibleKind.Vista ? () => ShowCards(tab.Section, true) : null);
        }

        foreach (var kind in (Core.Collectibles.CollectibleKind[])[Core.Collectibles.CollectibleKind.Raid, Core.Collectibles.CollectibleKind.AllianceRaid, Core.Collectibles.CollectibleKind.Dungeon, Core.Collectibles.CollectibleKind.Trial]) // F182, F184, F185
        {
            cards[Sections.Of(kind)] = new RaidPage(kind, sources, preview, () => ShowCards(Sections.Of(kind), false));
        }

        foreach (var kind in (Core.Collectibles.CollectibleKind[])[Core.Collectibles.CollectibleKind.VariantDungeon, Core.Collectibles.CollectibleKind.DeepDungeon, Core.Collectibles.CollectibleKind.TreasureDungeon]) // F188, F194, F232
        {
            cards[Sections.Of(kind)] = new DungeonPage(kind, sources, preview, () => ShowCards(Sections.Of(kind), false));
        }

        foreach (var kind in (Core.Collectibles.CollectibleKind[])[Core.Collectibles.CollectibleKind.Tribe, Core.Collectibles.CollectibleKind.Delivery]) // F183
        {
            cards[Sections.Of(kind)] = new StandingPage(kind, sources, preview, () => ShowCards(Sections.Of(kind), false));
        }

        cards[Sections.Of(Core.Collectibles.CollectibleKind.Event)] = new EventPage(sources, preview, () => ShowCards(Sections.Of(Core.Collectibles.CollectibleKind.Event), false)); // F192
        cards[Sections.Of(Core.Collectibles.CollectibleKind.Job)] = new JobPage(sources, preview, () => ShowCards(Sections.Of(Core.Collectibles.CollectibleKind.Job), false)); // F193
        cards[Sections.Of(Core.Collectibles.CollectibleKind.HuntingLog)] = new HuntingLogPage(sources, preview, () => ShowCards(Sections.Of(Core.Collectibles.CollectibleKind.HuntingLog), false)); // F196
        cards[Sections.Of(Core.Collectibles.CollectibleKind.AetherCurrent)] = new CurrentPage(sources, preview, () => ShowCards(Sections.Of(Core.Collectibles.CollectibleKind.AetherCurrent), false)); // F197
        cards[Sections.Of(Core.Collectibles.CollectibleKind.Vista)] = new VistaPage(sources, preview, () => ShowCards(Sections.Of(Core.Collectibles.CollectibleKind.Vista), false)); // F198
        foreach (var (section, page) in cards)
        {
            pages[CardsOf(section)] = page;
        }


        settings = new SettingsPage(sources, () => [(Tracking.LastVisited, L.T(Core.Localization.Text.StartPageLast)), .. StartPageChoices()]);
        search = new SearchPage(sources, Open, preview);
        pages[SearchId] = search;
        pages[SettingsId] = settings; // R-324, reached from the title bar (R-354)
        nativeSections = [Sections.Outfit, .. sources.Tabs.Select(t => t.Section)];
    }

    /// <summary>R-420: every page but the settings.</summary>
    private List<(string Id, string Title)> StartPageChoices()
        => [.. Pinned().Select(id => (id, id switch
        {
            RecapId => RecapView.Title,
            EpicId => L.T(Core.Localization.Text.Epic),
            AdviceId => L.T(Core.Localization.Text.TabAdvice),
            _ => WishlistView.Title,
        })), .. Listed(null)]; // R-923, R-2284

    /// <summary>R-923, R-944: the pages above the line.</summary>
    private IReadOnlyList<string> Pinned()
        => sources.Ui.Config.TrackingOff ? [MainWindow.WishlistId, AdviceId] /* R-2403 */ : sources.Epic.Shown ? [RecapId, EpicId, MainWindow.WishlistId, AdviceId] : [RecapId, MainWindow.WishlistId, AdviceId];

    /// <summary>R-923: the page to open without another choice.</summary>
    private string UsualPage => sources.Ui.Config.TrackingOff ? Listed(null).Select(t => t.Id).FirstOrDefault() ?? MainWindow.WishlistId : RecapId;

    /// <summary>R-520, R-1923: the outfits and every collection, by family, in the player's order.</summary>
    private List<(string Id, string Title)> TabEntries()
    {
        var titles = sources.Tabs.ToDictionary(t => t.Section, t => t.Title, StringComparer.Ordinal);
        titles[Sections.Outfit] = OutfitView.Title;
        return [.. sources.Ui.Ordered([.. titles.Keys]).Where(t => !Core.Collectibles.SideContents.Replaced(t)).Select(t => (t, titles[t]))]; // R-1646
    }

    /// <summary>R-2284: those that are not hidden, and the one displayed.</summary>
    private List<(string Id, string Title)> Listed(string? displayed)
    {
        var tabs = TabEntries();
        var listed = TabVisibility.Listed(sources.Ui.Config.HiddenTabs, tabs.Select(t => t.Id), displayed);
        return [.. tabs.Where(t => listed.Contains(t.Id))];
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        current = OpenAt ?? Tracking.StartPage(sources.Ui.Config.StartPage is { } chosen ? SubTabs.PageOf(chosen) /* R-1646 */ : null, SubTabs.PageOf(sources.Ui.Config.LastPage), [.. StartPageChoices().Select(p => p.Id)], UsualPage); // R-420, R-923
        OpenAt = null;
        rail = new RailNode(PinnedMost + TabFamilies.All.Count, sources.OwnIcon?.Invoke(), id =>
        {
            if (TabFamilies.All.Any(f => f.Id == id))
            {
                OpenFamily(id);
            }
            else
            {
                Navigate(id);
            }
        }) { Position = ContentStartPosition, Size = new Vector2(SidebarWidth, ContentSize.Y) };
        rail.AttachNode(this);
        strip = new TabStripNode(Navigate) { Position = PageStart, IsVisible = false };
        strip.AttachNode(this);
        NativeSeparator.Vertical(RootNode, ContentStartPosition.X + SidebarWidth + (Gap / 2f), ContentStartPosition.Y, ContentSize.Y); // R-358, R-370
        if (WindowNode is KamiToolKit.UI.Nodes.Components.WindowNode window) // R-354: a round gear left of the close button
        {
            window.ShowConfigButton = false;
            logbook = new CircleButtonNode
            {
                Size = new Vector2(GearSize, GearSize),
                Position = new Vector2(Size.X - 33f - (2 * (GearSize + 4f)), 5f),
                Icon = LogbookIcon,
                TextTooltip = L.T(Core.Localization.Text.LogbookTitle),
                OnClick = Logbook,
                IsVisible = sources.Ui.Config.Logbook, // R-2230
            };
            logbook.AttachNode(window.HeaderContainerNode);
            ring = new KamiToolKit.UI.Nodes.Simplified.SimpleImageNode // only drawn: the button under it takes the clicks
            {
                Size = logbook.Size,
                Position = logbook.Position,
                TexturePath = "ui/uld/CircleButtons.tex",
                TextureCoordinates = new Vector2(84f, 84f), // CircleButtonIcon.ActiveRing
                TextureSize = new Vector2(28f, 28f),
                WrapMode = KamiToolKit.Core.Enums.WrapMode.Stretch,
                IsVisible = LogbookOpen(),
            };
            ring.AttachNode(window.HeaderContainerNode);
            var gear = new CircleButtonNode
            {
                Size = new Vector2(GearSize, GearSize),
                Position = new Vector2(Size.X - 33f - GearSize - 4f, 5f),
                Icon = CircleButtonIcon.GearCog,
                TextTooltip = L.T(Core.Localization.Text.NativeSettings),
                OnClick = () => Show(SettingsId),
            };
            gear.AttachNode(window.HeaderContainerNode);
            searchInput = new TextInputNode // R-2310: whatever the page
            {
                Size = new Vector2(SearchWidth, GearSize),
                Position = new Vector2(MathF.Floor((Size.X - SearchWidth) / 2f), 5f),
                PlaceholderString = L.T(Core.Localization.Text.Search),
                OnInputReceived = text => Search(text.ExtractText()),
                OnFocused = () => Search(search.Text),
                OnEscapeEntered = CancelSearch,
            };
            searchInput.AttachNode(window.HeaderContainerNode);
            window.CloseButtonNode.AddEvent(AtkEventType.MouseOver, () => closing = true);
            window.CloseButtonNode.AddEvent(AtkEventType.MouseOut, () => closing = false);
        }

        Show(current);
    }

    /// <summary>R-2310: the results while there is a text, then the page that was there.</summary>
    private void Search(string text)
    {
        search.Text = text;
        if (string.IsNullOrWhiteSpace(text))
        {
            if (current == SearchId)
            {
                Show(pages.ContainsKey(beforeSearch) ? beforeSearch : UsualPage);
            }
        }
        else if (current != SearchId)
        {
            beforeSearch = current;
            Show(SearchId);
        }
    }

    private void CancelSearch()
    {
        if (current != SearchId && search.Text.Length == 0)
        {
            return;
        }

        cancelledAt = Environment.TickCount64;
        searchInput?.SetValueSilent(string.Empty);
        Search(string.Empty);
    }

    /// <summary>R-2318: Escape ends the search first, and closes the window only when there is none. The close button always works.</summary>
    private void WatchEscape()
    {
        const long Settling = 300; // the game may read the same key a little later
        var held = sources.EscapeHeld();
        var pressed = held && !escapeHeld;
        escapeHeld = held;
        if (pressed && current == SearchId && !Game.GameStateReader.IsWriting() /* the field tells it itself, and the chat keeps its key */)
        {
            CancelSearch();
        }

        var recent = Environment.TickCount64 - cancelledAt < Settling;
        if (recent && search.Text.Length == 0 && searchInput is { String.IsEmpty: false } field)
        {
            field.SetValueSilent(string.Empty); // the game gives a field its text back on Escape
        }

        var keep = !closing && (current == SearchId || recent || (held && !RespectCloseAll));
        if (RespectCloseAll == keep)
        {
            RespectCloseAll = !keep; // nothing has the keyboard
            DisableClose = keep; // the window has it
        }
    }

    /// <summary>R-2090: the window of the zone.</summary>
    public Action Logbook { get; init; } = () => { };

    /// <summary>R-2090: whether it is there, however it was opened.</summary>
    public Func<bool> LogbookOpen { get; init; } = () => false;

    private CircleButtonNode? logbook;
    private KamiToolKit.UI.Nodes.Simplified.SimpleImageNode? ring; // golden, around the lit page

    /// <summary>The same page, lit.</summary>
    private CircleButtonIcon LogbookIcon => LogbookOpen() ? CircleButtonIcon.InsetDocument : CircleButtonIcon.Document;

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        var at = RootNode.ScreenPosition;
        if (shownAt is { } before && Vector2.DistanceSquared(before, at) > 0.25f)
        {
            moved(); // R-363: the preview window follows
        }

        shownAt = at;
        WatchEscape();
        rail?.Tick();
        if (logbook is not null && logbook.IsVisible != sources.Ui.Config.Logbook)
        {
            logbook.IsVisible = sources.Ui.Config.Logbook; // R-2230
        }

        if (logbook is not null && logbook.Icon != LogbookIcon)
        {
            logbook.Icon = LogbookIcon;
            ring!.IsVisible = LogbookOpen();
        }

        sources.PruneWishlist(); // R-242, also when the ImGui window is closed
        NativeBars.Use(sources.Ui.Config); // R-388, R-490
        if (shownHideBars is { } hidden && hidden != sources.Ui.Config.HideTabBars)
        {
            foreach (var (id, built) in pages.Where(p => p.Value is SectionPage or OutfitPage && p.Value.Built))
            {
                built.Discard(); // R-432: rebuilt with the new header when shown
                if (id == current)
                {
                    Show(current);
                }
            }
        }

        shownHideBars = sources.Ui.Config.HideTabBars;
        if (shownTracking is { } version && version != sources.Ui.TrackingVersion)
        {
            foreach (var built in pages.Values.Where(p => p is not SettingsPage && p.Built))
            {
                built.Discard(); // R-921: built again with what is followed now
            }

            if (current is RecapId or EpicId or MainWindow.WishlistId or AdviceId && !Pinned().Contains(current))
            {
                current = Tracking.StartPage(null, [.. StartPageChoices().Select(p => p.Id)], UsualPage);
            }

            Show(current);
        }

        shownTracking = sources.Ui.TrackingVersion;
        if (FinishedChanged() || sources.Ui.WishlistVersion != shownWishes || (sources.Advice?.Current.Count ?? 0) != shownAdvice || sources.Ui.TabOrderVersion != shownOrder)
        {
            RefreshSidebar(); // wishlist count
        }

        if (pages.TryGetValue(PageOf(current), out var page))
        {
            page.Refresh();
        }
    }

    /// <summary>R-772: the other windows belong to this one.</summary>
    protected override void OnHide(AtkUnitBase* addon)
    {
        base.OnHide(addon);
        closeOptions();
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        SheetHover.Forget();
        logbook = null;
        ring = null;
        searchInput = null;
        (closing, escapeHeld, cancelledAt, RespectCloseAll) = (false, false, 0, true);
        DisableClose = false;
        search.Text = string.Empty;
        base.OnFinalize(addon);
        closeOptions(); // R-772: closed without being hidden first
        rail = null;
        strip = null;
        shownTracking = null;
        shownAt = null;
        shownWishes = -1;
        shownAdvice = -1;
        shownHideBars = null;
        foreach (var page in pages.Values)
        {
            page.Release();
        }
    }

    /// <summary>R-274: a native page, or the ImGui window for outfit sets; unknown ids do nothing.</summary>
    private void Navigate(string? id)
    {
        listOnce = null;
        if (id is not null && cards.TryGetValue(id, out var all))
        {
            all.Home(); // R-1724
        }

        if (id is RecapId or EpicId or MainWindow.WishlistId or AdviceId or SettingsId)
        {
            Show(id);
            return;
        }

        switch (NativeNavigation.Resolve(id, nativeSections))
        {
            case { Native: true, Section: var section }:
                Show(section);
                break;
            case { Native: false, Section: var other }:
                sources.ShowInImGui(other);
                break;
        }
    }

    /// <summary>R-307: a wishlist line opened where it lives.</summary>
    public void Open(WishLink link)
    {
        switch (pages.GetValueOrDefault(SubTabs.PageOf(link.Section)))
        {
            case OutfitPage outfits:
                outfits.Select(link.SetId, !link.KeepsDetails);
                break;
            case SectionPage when CardsWanted(link.Section) && cards[link.Section].Reveal(link.Item): // R-1726
                listOnce = null;
                break;
            case SectionPage section:
                listOnce = link.Section;
                section.Open(link);
                break;
            case SideContentPage: // R-1646: the page of the zone says the rest
                break;
            default:
                return;
        }

        Show(link.Section);
    }

    /// <summary>R-451: the page shown at the next opening instead of the start page, once.</summary>
    public string? OpenAt { get; set; }

    /// <summary>R-451, R-452: shows the settings, now or at the next opening.</summary>
    /// <param name="logbook">R-2280: at the options of the logbook.</param>
    public void ShowSettings(bool logbook = false)
    {
        if (logbook)
        {
            settings.OpenLogbook();
        }

        if (IsOpen)
        {
            Show(SettingsId);
        }
        else
        {
            OpenAt = SettingsId;
            Open();
        }
    }

    /// <summary>Not a section, only the other page of one.</summary>
    private static string CardsOf(string section) => $"{section}Cards";

    private bool CardsWanted(string section) => cards.ContainsKey(section) && !sources.Ui.Config.ListTabs.Contains(section);

    /// <summary>R-1727: the cards or the list.</summary>
    private string PageOf(string id) => CardsWanted(id) && listOnce != id ? CardsOf(id) : id;

    private void ShowCards(string section, bool on)
    {
        listOnce = null;
        if (on ? sources.Ui.Config.ListTabs.Remove(section) : sources.Ui.Config.ListTabs.Add(section))
        {
            sources.Ui.Save();
        }

        closeOptions();
        Show(section);
    }

    private void Show(string id)
    {
        id = SubTabs.PageOf(id); // R-1646
        var key = PageOf(id);
        if (!pages.TryGetValue(key, out var page))
        {
            return;
        }

        if (id != current)
        {
            closeOptions(); // R-335
        }

        current = id;
        if (id is not (SettingsId or SearchId) && sources.Ui.Config.LastPage != id) // R-2190
        {
            sources.Ui.Config.LastPage = id;
            if (sources.Ui.Config.StartPage == Tracking.LastVisited)
            {
                sources.Ui.Save();
            }
        }

        if (TabFamilies.Of(id) is { } family)
        {
            lastOf[family.Id] = id;
        }

        var top = ShowStrip();
        if (page.Built && topOf.GetValueOrDefault(key) != top)
        {
            page.Discard(); // R-1922: the tabs above it take another height
        }

        if (!page.Built)
        {
            topOf[key] = top;
            page.Build(this, PageStart + new Vector2(0f, top), new Vector2(PageWidth, ContentSize.Y - top));
        }

        foreach (var (one, other) in pages)
        {
            other.SetVisible(one == key);
        }

        page.Refresh();
        if (page is SectionPage { PreviewStart: { } start })
        {
            preview.Show(start.Icon, start.Name); // R-373
        }

        RefreshSidebar();
    }

    /// <summary>R-335: the window on screen (position, size), null when closed.</summary>
    public (Vector2 Position, Vector2 Size)? Frame => IsOpen ? (RootNode.ScreenPosition, Size * RootNode.Scale) : null;

    private Vector2 PageStart => ContentStartPosition + new Vector2(SidebarWidth + Gap, 0f);

    private float PageWidth => ContentSize.X - SidebarWidth - Gap;

    /// <summary>R-1921: the tab last shown in the family, else its first one.</summary>
    private void OpenFamily(string id)
    {
        var tabs = Listed(current).Select(t => t.Id).Where(t => TabFamilies.Of(t)?.Id == id).ToList();
        Navigate(lastOf.GetValueOrDefault(id) is { } last && tabs.Contains(last) ? last : tabs.FirstOrDefault());
    }

    /// <summary>R-1921: the tabs of the family shown; returns the height they take, 0 for a page of no family.</summary>
    private float ShowStrip()
    {
        if (strip is null)
        {
            return 0f;
        }

        var family = TabFamilies.Of(current);
        strip.IsVisible = family is not null;
        if (family is null)
        {
            return 0f;
        }

        var tabs = Listed(current).Where(t => TabFamilies.Of(t.Id) == family).ToList();
        var under = TabFamilies.Under(tabs.Select(t => t.Id), current);
        return strip.Show(
            [.. tabs.Where(t => TabFamilies.IsFirstLevel(t.Id)).Select(t => new StripTab(t.Id, t.Title, t.Id == (family.OneGroup ? current : SubTabs.LeaderOf(current)), (family.OneGroup ? finished : finishedGroups).Contains(t.Id)))],
            [.. tabs.Where(t => under.Contains(t.Id)).Select(t => new StripTab(t.Id, t.Title, t.Id == current, finished.Contains(t.Id)))],
            PageWidth);
    }

    /// <summary>R-1590: looked at once a second.</summary>
    private bool FinishedChanged()
    {
        const long Pause = 1000;
        if (Environment.TickCount64 - finishedAt < Pause)
        {
            return false;
        }

        finishedAt = Environment.TickCount64;
        var now = Finished();
        return !now.SetEquals(finished);
    }

    private IReadOnlySet<string> Finished()
        => sources.Ui.Config.TrackingOff ? new HashSet<string>() : SubTabs.Finished(sources.Recap().Sections, new HashSet<string>());

    private void RefreshSidebar()
    {
        if (rail is null)
        {
            return;
        }

        var wished = sources.Ui.CurrentWishlist?.Count(k => Wishlist.Parse(k) is not null) ?? 0;
        shownAdvice = sources.Advice?.Current.Count ?? 0;
        finished = Finished();
        finishedGroups = sources.Ui.Config.TrackingOff ? finished : SubTabs.Finished(sources.Recap().Sections, SubTabs.Groups.Select(g => g.Leader).ToHashSet(StringComparer.Ordinal));
        var done = sources.Ui.Config.TrackingOff ? new HashSet<string>() : TabFamilies.Finished(sources.Recap().Sections); // R-1924
        var open = TabFamilies.Of(current);
        ShowStrip(); // its colours
        var families = Listed(current).Select(t => TabFamilies.Of(t.Id)).ToHashSet();
        rail.Show(
            [.. Pinned().Select(id => id switch // R-923: none, the families take their place
            {
                RecapId => new RailEntry(id, RecapView.Title, 61810 /* until its own is read */, id == current, Own: true),
                EpicId => new RailEntry(id, L.T(Core.Localization.Text.Epic), 61757, id == current),
                AdviceId => new RailEntry(id, AdviceRows.TabTitle(shownAdvice, L.Language), 61845, id == current), // R-405
                _ => new RailEntry(id, wished == 0 ? WishlistView.Title : $"{WishlistView.Title} ({wished})", 61817, id == current),
            })],
            [.. sources.Ui.Families.Where(families.Contains).Select(f => new RailEntry(f.Id, L.T(f.Title), f.Icon, f == open, done.Contains(f.Id)))]);
        shownOrder = sources.Ui.TabOrderVersion;
        shownWishes = sources.Ui.WishlistVersion;
    }
}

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

    /// <summary>R-910: the settings window of a section; a digit first, which no section starts with (see above).</summary>
    internal static string SettingsOf(string section, bool tracking) => $"0{section}{(tracking ? string.Empty : "-")}";

    /// <summary>R-921: another window when the tab is not followed, its filters are not the same.</summary>
    internal static string FiltersOf(string section, bool followed) => followed ? section : $"{section}-";

    private const float SidebarWidth = 190f;
    private const float Gap = 8f;
    private const float GearSize = 28f;

    private readonly NativeSources sources;
    private readonly Dictionary<string, NativePage> pages = new(StringComparer.Ordinal);
    private readonly HashSet<string> nativeSections;
    private ListNode<NavEntry, NavRowNode>? pinned; // R-380: recap and wishlist, above the line
    private ListNode<NavEntry, NavRowNode>? sidebar;
    private string current = RecapId;
    private int shownWishes = -1;
    private int shownAdvice = -1;
    private int shownOrder = -1;
    private IReadOnlySet<string> finished = new HashSet<string>(); // R-1590
    private long finishedAt;
    private bool? shownHideBars;
    private int? shownTracking; // R-921
    private NodeBase? separator;
    private int? shownPinned;

    private readonly Action closeOptions;
    private readonly Action moved;
    private readonly PreviewLinks preview;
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
            pages[tab.Section] = tab.Kind == Core.Collectibles.CollectibleKind.SideContent ? new SideContentPage(sources, preview) /* F174 */ : new SectionPage(tab, sources, openOptions, preview, Open, tab.Kind is Core.Collectibles.CollectibleKind.Dungeon or Core.Collectibles.CollectibleKind.VariantDungeon or Core.Collectibles.CollectibleKind.DeepDungeon or Core.Collectibles.CollectibleKind.Trial or Core.Collectibles.CollectibleKind.Raid or Core.Collectibles.CollectibleKind.AllianceRaid or Core.Collectibles.CollectibleKind.Tribe or Core.Collectibles.CollectibleKind.Delivery or Core.Collectibles.CollectibleKind.Event or Core.Collectibles.CollectibleKind.Job or Core.Collectibles.CollectibleKind.HuntingLog or Core.Collectibles.CollectibleKind.AetherCurrent or Core.Collectibles.CollectibleKind.Vista ? () => ShowCards(tab.Section, true) : null);
        }

        foreach (var kind in (Core.Collectibles.CollectibleKind[])[Core.Collectibles.CollectibleKind.Raid, Core.Collectibles.CollectibleKind.AllianceRaid, Core.Collectibles.CollectibleKind.Dungeon, Core.Collectibles.CollectibleKind.Trial]) // F182, F184, F185
        {
            cards[Sections.Of(kind)] = new RaidPage(kind, sources, preview, () => ShowCards(Sections.Of(kind), false));
        }

        foreach (var kind in (Core.Collectibles.CollectibleKind[])[Core.Collectibles.CollectibleKind.VariantDungeon, Core.Collectibles.CollectibleKind.DeepDungeon]) // F188, F194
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


        pages[SettingsId] = new SettingsPage(sources, StartPageChoices, TabEntries); // R-324, reached from the title bar (R-354)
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
        })), .. TreeEntries().Select(t => (t.Id, t.Title))]; // R-923

    /// <summary>R-923, R-944: the pages above the line.</summary>
    private IReadOnlyList<string> Pinned()
        => sources.Ui.Config.TrackingOff ? [MainWindow.WishlistId] : sources.Epic.Shown ? [RecapId, EpicId, MainWindow.WishlistId, AdviceId] : [RecapId, MainWindow.WishlistId, AdviceId];

    /// <summary>R-923: the page to open without another choice.</summary>
    private string UsualPage => sources.Ui.Config.TrackingOff ? TabEntries()[0].Id : RecapId;

    /// <summary>R-520: the outfits and every collection, in the player's order.</summary>
    private List<(string Id, string Title)> TabEntries() => [.. TreeEntries().Where(t => !t.Under).Select(t => (t.Id, t.Title))];

    /// <summary>R-1250: the same, each one followed by those under it.</summary>
    /// <param name="folded">Null for every entry.</param>
    private List<(string Id, string Title, bool Under)> TreeEntries(HashSet<string>? folded = null)
    {
        var titles = sources.Tabs.ToDictionary(t => t.Section, t => t.Title, StringComparer.Ordinal);
        titles[Sections.Outfit] = OutfitView.Title;
        return [.. SubTabs.Tree(sources.Ui.Ordered([Sections.Outfit, .. sources.Tabs.Select(t => t.Section)]), folded).Select(t => (t.Section, titles[t.Section], t.Under))];
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        current = OpenAt ?? Tracking.StartPage(sources.Ui.Config.StartPage is { } chosen ? SubTabs.PageOf(chosen) /* R-1646 */ : null, [.. StartPageChoices().Select(p => p.Id)], UsualPage); // R-420, R-923
        OpenAt = null;
        // R-380: two lists with the game line between them, so that the line is never an entry (never selectable).
        var pinnedHeight = 3 * NavRowNode.ItemHeight;
        pinned = new ListNode<NavEntry, NavRowNode>
        {
            Position = ContentStartPosition,
            Size = new Vector2(SidebarWidth, pinnedHeight),
            AllowReselection = true,
            AutoResetScroll = false,
            OnOptionSelected = entry => Navigate(entry.Id),
        };
        pinned.AttachNode(this);
        separator = NativeSeparator.Below(RootNode, ContentStartPosition.Y + pinnedHeight + 3f, SidebarWidth - 4f, ContentStartPosition.X + 2f);
        var listTop = pinnedHeight + 10f;
        sidebar = new ListNode<NavEntry, NavRowNode>
        {
            Position = ContentStartPosition + new Vector2(0f, listTop),
            Size = new Vector2(SidebarWidth, ContentSize.Y - listTop),
            AllowReselection = true,
            AutoResetScroll = false,
            OnOptionSelected = entry =>
            {
                if (entry.IsSeparator)
                {
                    RefreshSidebar(); // R-724: the page shown stays the chosen entry
                }
                else
                {
                    Navigate(entry.Id);
                }
            },
        };
        sidebar.AttachNode(this);
        NativeSeparator.Vertical(RootNode, ContentStartPosition.X + SidebarWidth + (Gap / 2f), ContentStartPosition.Y, ContentSize.Y); // R-358, R-370
        if (WindowNode is KamiToolKit.UI.Nodes.Components.WindowNode window) // R-354: a round gear left of the close button
        {
            window.ShowConfigButton = false;
            var gear = new CircleButtonNode
            {
                Size = new Vector2(GearSize, GearSize),
                Position = new Vector2(Size.X - 33f - GearSize - 4f, 5f),
                Icon = CircleButtonIcon.GearCog,
                TextTooltip = L.T(Core.Localization.Text.NativeSettings),
                OnClick = () => Show(SettingsId),
            };
            gear.AttachNode(window.HeaderContainerNode);
        }

        Show(current);
    }

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        var at = RootNode.ScreenPosition;
        if (shownAt is { } before && Vector2.DistanceSquared(before, at) > 0.25f)
        {
            moved(); // R-363: the preview window follows
        }

        shownAt = at;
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
        base.OnFinalize(addon);
        closeOptions(); // R-772: closed without being hidden first
        sidebar = null;
        separator = null;
        shownPinned = null;
        shownTracking = null;
        pinned = null;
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
    public void ShowSettings()
    {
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
        if (!page.Built)
        {
            var origin = ContentStartPosition + new Vector2(SidebarWidth + Gap, 0f);
            page.Build(this, origin, ContentSize - new Vector2(SidebarWidth + Gap, 0f));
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

    /// <summary>R-1261.</summary>
    private void Fold(string id)
    {
        if (!sources.Ui.Config.FoldedTabs.Remove(id))
        {
            sources.Ui.Config.FoldedTabs.Add(id);
        }

        sources.Ui.Save();
        RefreshSidebar();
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
        => sources.Ui.Config.TrackingOff ? new HashSet<string>() : SubTabs.Finished(sources.Recap().Sections, sources.Ui.Config.FoldedTabs);

    private void RefreshSidebar()
    {
        if (sidebar is null || pinned is null)
        {
            return;
        }

        var wished = sources.Ui.CurrentWishlist?.Count(k => Wishlist.Parse(k) is not null) ?? 0;
        var folded = sources.Ui.Config.FoldedTabs;
        NavEntry Entry(string id, string label) => new(id, label, id == SubTabs.EntryOf(current, folded));
        shownAdvice = sources.Advice?.Current.Count ?? 0;
        finished = Finished();
        var above = Pinned();
        var hasPinned = above.Count > 0; // R-923: else the tabs take their place
        if (shownPinned != above.Count)
        {
            shownPinned = above.Count;
            pinned.IsVisible = hasPinned;
            var room = above.Count * NavRowNode.ItemHeight;
            if (hasPinned)
            {
                pinned.Size = new Vector2(SidebarWidth, room);
            }

            separator?.IsVisible = hasPinned;
            separator?.Position = ContentStartPosition + new Vector2(2f, room + 3f);
            var top = hasPinned ? room + 10f : 0f;
            sidebar.Position = ContentStartPosition + new Vector2(0f, top);
            sidebar.Size = new Vector2(SidebarWidth, ContentSize.Y - top);
        }

        if (hasPinned)
        {
            pinned.Options =
            [
                .. above.Select(id => Entry(id, id switch
                {
                    RecapId => RecapView.Title,
                    EpicId => L.T(Core.Localization.Text.Epic),
                    AdviceId => AdviceRows.TabTitle(shownAdvice, L.Language), // R-405
                    _ => wished == 0 ? WishlistView.Title : $"{WishlistView.Title} ({wished})",
                })),
            ];
        }

        var tabs = TreeEntries(folded).ToLookup(t => Sections.IsBelow(SubTabs.LeaderOf(t.Id)), t => Entry(t.Id, t.Title) with { Under = t.Under, Finished = finished.Contains(t.Id), Folded = SubTabs.Folds(t.Id) ? folded.Contains(t.Id) : null, Fold = Fold }); // R-520, R-724
        sidebar.Options = [.. tabs[false], new NavEntry(string.Empty, string.Empty, false) { IsSeparator = true }, .. tabs[true]];
        shownOrder = sources.Ui.TabOrderVersion;
        shownWishes = sources.Ui.WishlistVersion;
    }
}

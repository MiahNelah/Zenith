using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;
using Zenith.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace Zenith.Ui;

/// <summary>One collectible section (spec F13): filters, list, optional grouping by expansion (F21). Display only.</summary>
internal sealed class CollectibleTab
{
    private readonly IReadOnlyList<Collectible> catalog;
    private readonly SourceMetadata metadata;
    private readonly IReadOnlyDictionary<uint, string> patches;
    private readonly CollectibleTracker tracker;
    private readonly CollectibleFilterSettings settings;
    private readonly UiContext ui;
    private readonly OwnershipTracker holdings;
    private readonly Func<uint, string> itemName;
    private readonly bool restorable;

    private CollectibleView? view;
    private IReadOnlyList<CollectibleEntry> visible = [];
    private IReadOnlyList<ExpansionGroup<CollectibleEntry>> groups = [];
    private int viewVersion = -1;
    private int holdingsVersion = -1;
    private ContentExclusion? lastExclusion;
    private bool filterDirty = true;
    private string search = string.Empty;

    /// <summary>R-302: item that unlocks a collectible (its id), 0 for none.</summary>
    public Func<uint, uint> ItemOf { get; init; } = _ => 0;

    /// <summary>R-295: name shown for a collectible (titles: the character's form).</summary>
    public Func<Collectible, string> NameOf { get; init; } = c => c.Name;

    /// <summary>R-474: more filters.</summary>
    public IReadOnlyList<Facet> FacetList { get; init; } = [];

    /// <summary>R-505: relic lines (weapons and tools only).</summary>
    public IReadOnlyList<RelicLine> Lines { get; init; } = [];

    /// <summary>R-507: whether an item counts in the global progress.</summary>
    public Func<uint, bool> InTotal { get; init; } = _ => true;

    /// <summary>F53: the duties of the tab.</summary>
    public IReadOnlyDictionary<uint, DutyRow> Duties { get; init; } = new Dictionary<uint, DutyRow>();

    public RowExtra? Extra(uint id) => Note is { } tell ? tell(id) is { } note ? new RowExtra(note) : null : Duties.GetValueOrDefault(id) is { } duty ? Ignored && (duty.Routes.Count > 0 || duty.Floors.Count > 0) ? null : tracker.DutyExtra(duty) : null;

    /// <summary>R-826: a text after the sources of a line, null for none.</summary>
    public Func<uint, string?>? Note { get; init; }

    /// <summary>What <see cref="Note"/> and <see cref="Holds"/> depend on besides the tab, null for nothing.</summary>
    public Func<int>? NoteVersion { get; init; }

    /// <summary>R-1364, R-1430: how much of what a line holds is obtained.</summary>
    public Func<uint, RowStatus?>? Holds { get; init; }

    /// <summary>R-1451.</summary>
    public Func<uint, bool>? Gone { get; init; }

    /// <summary>R-575.</summary>
    public bool InDutyFinder(uint id) => Duties.GetValueOrDefault(id) is not { } duty || Core.Collectibles.Duties.InDutyFinder(duty);

    /// <summary>R-612: the line that shows a quest.</summary>
    public Func<uint, RawCollectible?>? QuestLine { get; init; }

    /// <summary>R-611: the quest that opens a duty, null when unknown.</summary>
    public RawCollectible? UnlockQuestOf(uint id) => Duties.GetValueOrDefault(id) is { UnlockedBy: not 0 } duty ? QuestLine?.Invoke(duty.UnlockedBy) : null;

    /// <summary>R-699: where a line is on the map, null when unknown.</summary>
    public Func<uint, QuestPlace?> PlaceOf { get; init; } = _ => null;

    /// <summary>R-699: a line of the tab may lead somewhere, a quest or the map.</summary>
    public bool Leads(uint id) => UnlockQuestOf(id) is not null || PlaceOf(id) is not null;

    /// <summary>R-612, R-613, R-699: what the end button shows, null for nothing.</summary>
    public Text? QuestLabelOf(uint id) => UnlockQuestOf(id) is null ? PlaceOf(id) is null ? null : Text.InfoMap : Duties[id].Prior ? Text.MenuPriorQuest : Text.MenuUnlockQuest;

    /// <summary>R-612: removes the source filters when they hide all of these lines.</summary>
    public void RevealSources(IReadOnlySet<uint> lines)
    {
        var filter = new Zenith.Core.Search.CategoryFilter(IncludedCategories, ExcludedCategories);
        var named = View.Entries.Where(e => lines.Contains(e.Item.Id)).ToList();
        if (named.Count == 0 || named.Exists(e => filter.Matches(e.Sources)))
        {
            return;
        }

        settings.IncludeCategories.Clear();
        settings.ExcludeCategories.Clear();
        Changed();
    }

    /// <summary>R-564: what the section's progress counts; null for everything.</summary>
    public Func<uint, bool>? Counted { get; init; }

    /// <summary>R-582: what the list leaves out; null for nothing.</summary>
    public Func<uint, bool>? Listed { get; init; }

    public (int Owned, int Total) Count(CollectibleView shown)
    {
        if (Counted is not { } counted)
        {
            return (shown.Owned, shown.Total);
        }

        var entries = shown.Entries.Where(e => !e.Excluded && e.Followed && counted(e.Item.Id)).ToList();
        return (entries.Count(e => e.Owned), entries.Count);
    }

    /// <summary>R-961: what these lines are; for relics, the stages the filters keep, not the lines.</summary>
    /// <param name="kept">The filtered items, before the relics become lines.</param>
    public IReadOnlySet<uint> ItemsOf(IReadOnlySet<uint> lines, IReadOnlySet<uint> kept)
        => Split && relicsShown ? Lines.Where(l => lines.Contains(l.Stages[0])).SelectMany(l => l.Stages).Where(kept.Contains).ToHashSet() : lines;

    /// <summary>R-652: whether the game remembers an item's state; null for always.</summary>
    public Func<uint, bool>? Tracked { get; init; }

    /// <summary>R-654: the grouping that repeats the type column.</summary>
    public string TypeColumn { get; init; } = FacetBuilder.TypeFacet;

    /// <summary>R-641: the type column; null for none.</summary>
    public Func<uint, string?>? TypeOf { get; init; }

    /// <summary>R-644: the first set of a piece.</summary>
    public IReadOnlyDictionary<uint, uint> Sets { get; init; } = new Dictionary<uint, uint>();

    /// <summary>R-644: where the wish for an item is kept.</summary>
    public string WishSection(uint id) => Sets.ContainsKey(id) ? Sections.OutfitPiece : Sections.Of(KindOf(id));

    /// <summary>R-1571: the tab a line comes from, this one but for the duties shown together.</summary>
    public CollectibleKind KindOf(uint id)
        => Core.Collectibles.Duties.Repeats(Kind) && Duties.GetValueOrDefault(id) is { } duty ? Core.Collectibles.Duties.KindOf(duty) ?? Kind : Kind;

    /// <summary>R-512: the tab has two categories, regular items and relics.</summary>
    public bool Split => Lines.Count > 0;

    private bool relicsShown; // R-512, not saved
    private HashSet<uint>? relicIds;
    private (CollectibleView Whole, CollectibleView Simple, CollectibleView Relics)? parts;

    public bool RelicsShown
    {
        get => relicsShown;
        set
        {
            if (relicsShown != value)
            {
                relicsShown = value;
                FilterVersion++;
            }
        }
    }

    public bool IsRelic(uint id) => (relicIds ??= Lines.SelectMany(l => l.Stages).ToHashSet()).Contains(id);

    private (CollectibleView Whole, CollectibleView Simple, CollectibleView Relics) Parts
    {
        get
        {
            var whole = View;
            if (parts is not { } known || !ReferenceEquals(known.Whole, whole))
            {
                known = (whole, CollectibleViewBuilder.Restrict(whole, id => !IsRelic(id)), CollectibleViewBuilder.Restrict(whole, IsRelic));
                parts = known;
            }

            return known;
        }
    }

    /// <summary>R-512: the category shown; the whole section when it has none.</summary>
    public CollectibleView ShownView => !Split ? View : relicsShown ? Parts.Relics : Parts.Simple;

    /// <summary>R-512: the largest number of sources a category offers (room in the filters window).</summary>
    public int CategoryRoom => !Split ? View.Categories.Count : Math.Max(Parts.Simple.Categories.Count, Parts.Relics.Categories.Count);

    /// <summary>R-600: groups of sources, on one scrolling column; null for a plain list.</summary>
    public IReadOnlyDictionary<string, SourcePlace>? SourcePlaces { get; init; }

    /// <summary>R-512, R-593: a source filter that the shown category does not offer has no effect.</summary>
    private IReadOnlySet<string> Offered(HashSet<string> chosen)
        => (Split || Kind == CollectibleKind.Quest) && chosen.Count > 0 ? chosen.Intersect(ShownView.Categories, StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase) : chosen;

    private readonly Dictionary<string, string> chosenFacets = new(StringComparer.Ordinal); // R-474, not saved

    public IReadOnlyDictionary<string, string> ChosenFacets => chosenFacets;

    public bool FacetsActive => Facets.Active(FacetList, chosenFacets);

    /// <summary>R-474: null for "all".</summary>
    public void ChooseFacet(string facet, string? key)
    {
        if (key is null)
        {
            chosenFacets.Remove(facet);
        }
        else
        {
            chosenFacets[facet] = key;
        }

        FilterVersion++;
    }

    public CollectibleTab(
        CollectibleKind kind, IReadOnlyList<Collectible> catalog, SourceMetadata metadata, IReadOnlyDictionary<uint, string> patches,
        CollectibleTracker tracker, UiContext ui, OwnershipTracker holdings, Func<uint, string> itemName)
    {
        Kind = kind;
        this.catalog = catalog;
        this.metadata = metadata;
        this.patches = patches;
        this.tracker = tracker;
        this.ui = ui;
        this.holdings = holdings;
        this.itemName = itemName;
        settings = ui.Config.For(kind);
        restorable = catalog.Any(c => c.RecipeList.Count > 0);
    }

    public CollectibleKind Kind { get; }

    public string Section => Sections.Of(Kind);

    public string Title => Labels.Of(Kind);

    /// <summary>The whole section, refreshed if ownership changed (for the recap and the wishlist).</summary>
    public CollectibleView View
    {
        get
        {
            Refresh();
            return view!;
        }
    }

    private Dictionary<uint, int?>? expansions;

    /// <summary>R-202: expansion of a collectible from its patch (patches never change, so cached).</summary>
    public int? ExpansionOf(Collectible item)
    {
        expansions ??= catalog.ToDictionary(c => c.Id, c => Expansions.FromPatch(PatchTable.For(patches, c.Id, c.Variants)));
        return expansions.GetValueOrDefault(item.Id);
    }

    /// <summary>R-911: the expansion and the patch of a line, and what the game says of its item.</summary>
    public int? ExpansionOf(uint id)
    {
        expansions ??= catalog.ToDictionary(c => c.Id, c => Expansions.FromPatch(PatchTable.For(patches, c.Id, c.Variants)));
        return expansions.TryGetValue(id, out var known) ? known : patches.TryGetValue(id, out var patch) ? Expansions.FromPatch(patch) : null; // R-1800: a quest without a line
    }

    private Dictionary<uint, string?>? patchOf;

    public string? PatchOf(uint id) => (patchOf ??= catalog.ToDictionary(c => c.Id, c => PatchTable.For(patches, c.Id, c.Variants))).GetValueOrDefault(id);

    public Func<uint, ItemProperties?> PropertiesOf { get; init; } = _ => null;

    /// <summary>R-980.</summary>
    public IReadOnlyList<ItemStat> Stats { get; init; } = [];

    public Func<uint, IReadOnlyList<StatValue>> StatsOf { get; init; } = _ => [];

    private CollectibleView? obtainedFor;
    private HashSet<uint> obtained = [];
    private HashSet<uint> unfollowed = [];

    /// <summary>R-241: owned, with ownership known.</summary>
    public bool IsObtained(uint id)
    {
        ReadStates();
        return obtained.Contains(id);
    }

    /// <summary>R-1127: false when a rule of the settings leaves it out.</summary>
    public bool FollowsItem(uint id)
    {
        ReadStates();
        return !unfollowed.Contains(id);
    }

    private void ReadStates()
    {
        var current = View;
        if (!ReferenceEquals(current, obtainedFor))
        {
            obtained = current.Known ? current.Entries.Where(e => e.Owned).Select(e => e.Item.Id).ToHashSet() : [];
            unfollowed = current.Entries.Where(e => !e.Followed).Select(e => e.Item.Id).ToHashSet();
            obtainedFor = current;
        }
    }

    /// <summary>R-190: every collectible of the section.</summary>
    public IEnumerable<ProgressItem> ProgressItems()
        => View.Entries.Where(e => !e.Excluded && e.Followed && Counted?.Invoke(e.Item.Id) != false).Select(e => new ProgressItem(Section, e.Item.Id, e.Owned, ExpansionOf(e.Item), InTotal(e.Item.Id)));

    /// <summary>Spec R-212: wished collectibles, with their state and sources.</summary>
    public int DrawWished(IReadOnlySet<uint> ids)
    {
        var current = View;
        var entries = current.Entries.Where(e => ids.Contains(e.Item.Id)).ToList();
        if (entries.Count > 0)
        {
            DrawTable(entries, "wish", current.Known);
        }

        return entries.Count;
    }

    public void Draw()
    {
        Refresh();
        var current = view!;
        var badges = new List<Badge>();
        if (!current.Known)
        {
            badges.Add(new Badge(FontAwesomeIcon.UserSlash, Labels.Grey, L.T(Text.NoCharacterCollectibles)));
        }

        if (ListLoaded == false && current.Known)
        {
            badges.Add(new Badge(FontAwesomeIcon.ExclamationTriangle, Labels.Yellow, L.T(ListWarning))); // R-252, R-293
        }

        if (UiContext.ExcludedBadge(current.Excluded) is { } excluded)
        {
            badges.Add(excluded);
        }

        var fraction = current.Total == 0 ? 0f : (float)current.Owned / current.Total;
        Toolbar.Header(fraction, current.Known ? L.F(Text.CollectibleSummary, current.Owned, current.Total) : L.F(Text.CollectibleTotal, current.Total), badges);
        DrawToolbar(current);
        ImGui.Separator();
        if (!ImGui.BeginChild($"##list{Kind}", Vector2.Zero, false))
        {
            ImGui.EndChild();
            return;
        }

        if (visible.Count == 0)
        {
            if (Toolbar.EmptyState(FiltersActive))
            {
                ResetFilters();
            }
        }
        else if (ui.Grouped(settings.GroupByExpansion))
        {
            foreach (var group in groups)
            {
                var owned = group.Items.Count(e => e.Owned);
                var header = $"{ui.ExpansionName(group.Expansion)}  —  {L.F(Text.Progress, owned, group.Items.Count)}###{Kind}exp{group.Expansion}";
                if (ImGui.CollapsingHeader(header, ImGuiTreeNodeFlags.DefaultOpen))
                {
                    DrawTable(group.Items, $"{group.Expansion}", current.Known);
                }
            }
        }
        else
        {
            DrawTable(visible, "all", current.Known);
        }

        ImGui.EndChild();
    }

    private (int Version, bool On)? follows;

    /// <summary>R-920.</summary>
    public bool Follows
    {
        get
        {
            if (follows is not { } known || known.Version != ui.TrackingVersion)
            {
                follows = known = (ui.TrackingVersion, ui.Follows(Section));
            }

            return known.On;
        }
    }

    /// <summary>R-921: something to follow, that the player does not want to.</summary>
    private bool Ignored => !Follows && Fates.HasState(Kind);

    /// <summary>R-2403.</summary>
    public bool Watches => ui.Watches(Section);

    private CollectibleView? held;
    private (int Version, int Holdings, ContentExclusion Exclusion, (TrackingRule Rules, bool Spares, int? Reached, int? Finished, IReadOnlySet<uint>? Jobs)? Rules)? heldFor;

    /// <summary>R-2403: with what is owned, even when the main switch is off and <see cref="View"/> says nothing of it. Never displayed.</summary>
    public CollectibleView Held
    {
        get
        {
            if (!Ignored || !Watches)
            {
                (held, heldFor) = (null, null);
                return View;
            }

            var now = (tracker.Version, restorable ? holdings.Version : 0, ui.Exclusion, Global?.Key);
            if (held is null || heldFor != now)
            {
                held = Make(false, now.Exclusion);
                heldFor = now;
            }

            return held;
        }
    }

    /// <summary>R-2403.</summary>
    public bool HasNow(uint id) => Held is { Known: true } current && current.Entries.Any(e => e.Owned && e.Item.Id == id);

    private CollectibleView Make(bool ignored, ContentExclusion exclusion)
    {
        // Held items are only known once a character is loaded (R-153).
        var kept = restorable && !ignored && holdings.Character is not null ? holdings.Snapshot : null;
        return CollectibleViewBuilder.Build(catalog, ignored ? null : tracker.UnlockTest(Kind), metadata, kept, exclusion, ignored ? null : tracker.AvailableTest(Kind), Tracked,
            id => Global?.NatureOf(Kind, id, ItemOf(id)), ignored ? null : Global?.Of(Kind, ItemOf, ExpansionOf));
    }

    private bool viewIgnored;
    private (TrackingRule Rules, bool Spares, int? Reached, int? Finished, IReadOnlySet<uint>? Jobs)? viewRules;

    /// <summary>F109, F110.</summary>
    public GlobalRules? Global { get; init; }

    private void Refresh()
    {
        var exclusion = ui.Exclusion;
        var rules = Global?.Key;
        if (view is null || rules != viewRules || viewVersion != tracker.Version || (restorable && holdingsVersion != holdings.Version) || exclusion != lastExclusion || viewIgnored != Ignored)
        {
            viewIgnored = Ignored;
            viewRules = rules;
            lastExclusion = exclusion;
            view = Make(viewIgnored, exclusion);
            viewVersion = tracker.Version;
            holdingsVersion = holdings.Version;
            filterDirty = true;
        }

        if (filterDirty)
        {
            visible = CollectibleQueryEngine.Apply(view.Entries, SavedQuery(search), view.Known);
            groups = Expansions.Group(visible, e => ExpansionOf(e.Item));
            filterDirty = false;
        }
    }

    /// <summary>The section's filters with a given search text (also used by the native UI, R-273).</summary>
    public CollectibleQuery Query(string text)
        => SavedQuery(text) with { IncludeCategories = IncludedCategories, ExcludeCategories = ExcludedCategories };

    private CollectibleQuery SavedQuery(string text)
        => new(text, relicsShown && Split ? OwnershipFilter.All : Ownership, settings.IncludeCategories, settings.ExcludeCategories, settings.Sort, settings.Descending) { Others = ui.NamesFor(text) };

    /// <summary>R-541 to R-543: the states the shown category offers.</summary>
    public IReadOnlyList<OwnershipFilter> StateChoices => StateFilters.For(Kind, restorable, Split && relicsShown);

    public string StateLabel(OwnershipFilter filter) => L.T(StateFilters.Label(filter, Kind, Split && relicsShown));

    /// <summary>Ownership filter, shared with the native UI (R-270); "all" when the saved one is not offered (R-543).</summary>
    public OwnershipFilter Ownership
    {
        get => Ignored ? OwnershipFilter.All : StateFilters.Normalize(settings.Ownership, StateChoices); // R-921
        set
        {
            if (settings.Ownership != value)
            {
                settings.Ownership = value;
                Changed();
            }
        }
    }

    /// <summary>R-279: the section has a faded copy column (F16).</summary>
    public bool Restorable => restorable;

    /// <summary>R-252, R-293: whether the game loaded this section's list (achievements, titles); null for other sections.</summary>
    public bool? ListLoaded => Kind switch
    {
        CollectibleKind.Achievement => tracker.AchievementListLoaded,
        CollectibleKind.Title => tracker.TitleListLoaded,
        CollectibleKind.PortraitFrame => tracker.FramesRead, // R-374
        _ => null,
    };

    /// <summary>The warning shown while <see cref="ListLoaded"/> is false.</summary>
    public Text ListWarning => Kind switch
    {
        CollectibleKind.Title => Text.TitlesNotLoaded,
        CollectibleKind.PortraitFrame => Text.FramesNotLoaded,
        _ => Text.AchievementsNotLoaded,
    };

    /// <summary>R-279: faded copies held for a roll, one line per recipe item (same text as the ImGui tooltip).</summary>
    public string RestorationDetail(CollectibleEntry entry)
    {
        var restoration = entry.RestorationOrNone;
        var lines = new List<string>();
        foreach (var recipe in entry.Item.RecipeList)
        {
            lines.Add(L.T(Text.Recipe));
            foreach (var id in recipe)
            {
                var where = restoration.Held.Where(h => h.ItemId == id).Select(h => Labels.Of(h.Location)).ToList();
                lines.Add($"  {itemName(id)} — {(where.Count > 0 ? string.Join(", ", where) : L.T(Text.NotHeld))}");
            }
        }

        return string.Join("\n", lines);
    }

    /// <summary>Sort and direction, shared with the native UI (R-278).</summary>
    public CollectibleSort Sort
    {
        get => settings.Sort;
        set
        {
            if (settings.Sort != value)
            {
                settings.Sort = value;
                Changed();
            }
        }
    }

    /// <summary>R-953: the column that sorts instead of <see cref="Sort"/>, null for none.</summary>
    public string? SortColumn
    {
        get => settings.SortColumn;
        set
        {
            if (settings.SortColumn != value)
            {
                settings.SortColumn = value;
                Changed();
            }
        }
    }

    public bool Descending
    {
        get => settings.Descending;
        set
        {
            if (settings.Descending != value)
            {
                settings.Descending = value;
                Changed();
            }
        }
    }

    public string SortLabel(CollectibleSort sort) => Labels.Of(sort, Kind);

    public IReadOnlySet<string> IncludedCategories => Offered(settings.IncludeCategories);

    public IReadOnlySet<string> ExcludedCategories => Offered(settings.ExcludeCategories);

    /// <summary>R-723: sources excluded at first.</summary>
    private IReadOnlySet<string> DefaultExclusion => MiscItems.ExclusionOf(Kind);

    /// <summary>R-723.</summary>
    public int ExclusionChanges => FilterChoices.Changed(ExcludedCategories, DefaultExclusion);

    /// <summary>R-278: one of the two boxes of a category (F23), exclusive as in the ImGui window.</summary>
    public void SetCategory(string category, bool include, bool on)
    {
        if (include)
        {
            CategorySelection.SetIncluded(settings.IncludeCategories, settings.ExcludeCategories, category, on);
        }
        else
        {
            CategorySelection.SetExcluded(settings.IncludeCategories, settings.ExcludeCategories, category, on);
        }

        Changed();
    }

    /// <summary>Incremented whenever a filter changes (the category sets are mutated in place).</summary>
    public int FilterVersion { get; private set; }

    private void Changed()
    {
        FilterVersion++;
        filterDirty = true;
        ui.Save();
    }

    private bool FiltersActive
        => search.Length > 0 || settings.Ownership != OwnershipFilter.All || settings.IncludeCategories.Count > 0 || ExclusionChanges > 0;

    public void ResetFilters()
    {
        chosenFacets.Clear();
        search = string.Empty;
        settings.Ownership = OwnershipFilter.All;
        settings.IncludeCategories.Clear();
        settings.ExcludeCategories.Clear();
        settings.ExcludeCategories.UnionWith(DefaultExclusion);
        Changed();
    }

    /// <summary>One line: search, status, sources, sort and direction, grouping, reset, count.</summary>
    private void DrawToolbar(CollectibleView current)
    {
        bool Shown(OwnershipFilter f) => f is not (OwnershipFilter.Available or OwnershipFilter.Locked or OwnershipFilter.Untracked) && (restorable || f != OwnershipFilter.Restorable);
        string SortLabel(CollectibleSort s) => Labels.Of(s, Kind);
        var stateWidth = Toolbar.ComboWidth(Toolbar.Previews<OwnershipFilter>(Text.FilterState, Labels.Of, Shown));
        var sourcesWidth = Toolbar.ComboWidth([Toolbar.SourcesPreview(99)]);
        var sortWidth = Toolbar.ComboWidth(Toolbar.Previews<CollectibleSort>(Text.SortBy, SortLabel));
        var count = L.F(Text.Progress, visible.Count, current.Entries.Count(e => !e.Excluded));
        var reserved = stateWidth + sourcesWidth + sortWidth + (3 * Toolbar.IconWidth) + Toolbar.CountWidth(count);

        if (Toolbar.Search($"##search{Kind}", L.T(Text.Search), ref search, Toolbar.SearchWidth(reserved, 7)))
        {
            filterDirty = true;
        }

        ImGui.SameLine();
        var ownership = settings.Ownership;
        if (Toolbar.Combo($"##own{Kind}", stateWidth, Text.FilterState, ref ownership, Labels.Of, Shown))
        {
            settings.Ownership = ownership;
            Changed();
        }

        ImGui.SameLine();
        if (Toolbar.Sources($"##cat{Kind}", sourcesWidth, current.Categories, settings.IncludeCategories, settings.ExcludeCategories))
        {
            Changed();
        }

        ImGui.SameLine();
        var sort = settings.Sort;
        if (Toolbar.Combo($"##sort{Kind}", sortWidth, Text.SortBy, ref sort, SortLabel))
        {
            settings.Sort = sort;
            Changed();
        }

        ImGui.SameLine();
        if (Toolbar.Icon($"##dir{Kind}", settings.Descending ? FontAwesomeIcon.SortAmountDown : FontAwesomeIcon.SortAmountUp, L.T(settings.Descending ? Text.SortDescending : Text.SortAscending)))
        {
            settings.Descending = !settings.Descending;
            Changed();
        }

        ImGui.SameLine();
        var grouped = settings.GroupByExpansion;
        if (ui.GroupToggle($"{Kind}", ref grouped))
        {
            settings.GroupByExpansion = grouped;
            Changed();
        }

        ImGui.SameLine();
        if (Toolbar.Icon($"##reset{Kind}", FontAwesomeIcon.Undo, L.T(Text.ResetFilters), disabled: !FiltersActive))
        {
            ResetFilters();
        }

        Toolbar.Count(count);
    }

    private void DrawTable(IReadOnlyList<CollectibleEntry> entries, string id, bool known)
    {
        var number = Labels.HasNumber(Kind);
        var points = Kind == CollectibleKind.Achievement;
        var columns = 5 + (number ? 1 : 0) + (points ? 1 : 0) + (restorable ? 1 : 0);
        if (!ImGui.BeginTable($"##table{Kind}{id}", columns, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
        {
            return;
        }

        ImGui.TableSetupColumn("##wish", ImGuiTableColumnFlags.WidthFixed, 24);
        ImGui.TableSetupColumn("##icon", ImGuiTableColumnFlags.WidthFixed, 28);
        if (number)
        {
            ImGui.TableSetupColumn(L.T(Text.ColumnNumber), ImGuiTableColumnFlags.WidthFixed, 70);
        }

        ImGui.TableSetupColumn(L.T(Text.ColumnName), ImGuiTableColumnFlags.WidthStretch, 2);
        if (points)
        {
            ImGui.TableSetupColumn(L.T(Text.ColumnPoints), ImGuiTableColumnFlags.WidthFixed, 60);
        }

        ImGui.TableSetupColumn(L.T(Text.ColumnStatus), ImGuiTableColumnFlags.WidthFixed, 80);
        if (restorable)
        {
            ImGui.TableSetupColumn(L.T(Text.ColumnFadedCopy), ImGuiTableColumnFlags.WidthStretch, 2);
        }

        ImGui.TableSetupColumn(L.T(Text.ColumnSources), ImGuiTableColumnFlags.WidthStretch, 3);
        ImGui.TableHeadersRow();

        foreach (var entry in entries)
        {
            var item = entry.Item;
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            Widgets.WishStar(ui, Section, item.Id, known && entry.Owned);
            ImGui.TableNextColumn();
            Widgets.Icon(ui.Textures, item.Icon, 24);
            if (number)
            {
                ImGui.TableNextColumn();
                ImGui.TextUnformatted($"{item.Order}  {new string('★', item.Rarity)}");
            }

            ImGui.TableNextColumn();
            ImGui.TextUnformatted(NameOf(item));
            if (!string.IsNullOrWhiteSpace(item.Description) && ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(item.Description);
            }

            if (points)
            {
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(item.Rarity.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            ImGui.TableNextColumn();
            DrawStatus(entry.Owned, known);
            if (entry.Excluded)
            {
                ImGui.SameLine();
                ImGui.TextColored(Labels.Grey, $"({L.T(Text.ExcludedTag)})");
            }
            if (restorable)
            {
                ImGui.TableNextColumn();
                DrawRestoration(entry);
            }

            ImGui.TableNextColumn();
            DrawSources(entry.Sources);
        }

        ImGui.EndTable();
    }

    public static void DrawStatus(bool owned, bool known)
    {
        if (known)
        {
            ImGui.TextColored(owned ? Labels.Green : Labels.Red, owned ? L.T(Text.Owned) : L.T(Text.Missing));
        }
        else
        {
            ImGui.TextColored(Labels.Grey, "?");
        }
    }

    public static void DrawSources(IReadOnlyList<SetSource> sources)
        => ImGui.TextWrapped(sources.Count == 0 ? L.T(Text.UnknownSource) : string.Join("; ", sources.Select(Labels.Describe)));

    /// <summary>Spec F16: faded copies held for this roll, and whether a whole recipe is held.</summary>
    private void DrawRestoration(CollectibleEntry entry)
    {
        // R-152: owned rolls have no restoration, so nothing is shown for them.
        var restoration = entry.RestorationOrNone;
        if (restoration.State == RestorationState.None)
        {
            return;
        }

        var color = restoration.State == RestorationState.Complete ? Labels.Green : Labels.Yellow;
        ImGui.TextColored(color, Labels.Of(restoration.State));
        if (ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            foreach (var recipe in entry.Item.RecipeList)
            {
                ImGui.TextUnformatted(L.T(Text.Recipe));
                foreach (var id in recipe)
                {
                    var where = restoration.Held.Where(h => h.ItemId == id).Select(h => Labels.Of(h.Location)).ToList();
                    ImGui.TextColored(where.Count > 0 ? Labels.Green : Labels.Red, $"  {itemName(id)} — {(where.Count > 0 ? string.Join(", ", where) : L.T(Text.NotHeld))}");
                }
            }

            ImGui.EndTooltip();
        }
    }
}

using Zenith.Core.Localization;
using System.Numerics;
using Zenith.Core.Outfits;
using Zenith.Core.Sources;
using Zenith.Game;
using Zenith.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Zenith.Core.Overview;

namespace Zenith.Ui;

/// <summary>Outfit section: list of sets (left) and the selected set's pieces (right). Display only.</summary>
internal sealed class OutfitView
{
    private readonly GameDataCatalog catalog;
    private readonly SourceMetadata metadata;
    private readonly IReadOnlyDictionary<uint, string> patches;
    private readonly OwnershipTracker tracker;
    private readonly Configuration config;
    private readonly UiContext ui;

    private CollectionView? view;
    private IReadOnlyList<SetEntry> visible = [];
    private int viewVersion = -1;
    private ProgressOptions? viewOptions;
    private ContentExclusion? viewExclusion;
    private (TrackingRule Rules, bool Spares, int? Reached, int? Finished, IReadOnlySet<uint>? Jobs)? viewRules;

    /// <summary>F110.</summary>
    public GlobalRules? Global { get; init; }
    private bool filterDirty = true;
    private string search = string.Empty;
    private uint selectedSetId;

    private IReadOnlyList<ExpansionGroup<SetEntry>> groups = [];

    public OutfitView(GameDataCatalog catalog, SourceMetadata metadata, IReadOnlyDictionary<uint, string> patches, OwnershipTracker tracker, UiContext ui)
    {
        this.catalog = catalog;
        this.metadata = metadata;
        this.patches = patches;
        this.tracker = tracker;
        this.ui = ui;
        config = ui.Config;
    }

    public static string Title => L.T(Text.TabOutfits);

    /// <summary>Whole outfit view, refreshed when ownership or options change (for the recap and the wishlist).</summary>
    public CollectionView View
    {
        get
        {
            RefreshView();
            return view!;
        }
    }

    public bool Known => tracker.Character is not null;

    /// <summary>R-920.</summary>
    public bool Follows => ui.Follows(Sections.Outfit);

    /// <summary>R-2403.</summary>
    public bool Watches => ui.Watches(Sections.Outfit);

    public int TrackingVersion => ui.TrackingVersion;

    /// <summary>F39: everything the character holds.</summary>
    public OwnershipSnapshot Holdings => tracker.Snapshot;

    /// <summary>R-202: a set's expansion from its own patch.</summary>
    public string? PatchOf(uint setId) => PatchTable.For(patches, setId, []);

    public int? ExpansionOf(uint setId) => Expansions.FromPatch(PatchTable.For(patches, setId, []));

    /// <summary>R-1121: a set listed and followed.</summary>
    public bool Counts(uint setId)
        => (Follows || !Watches ? View : Make(CurrentOptions(), ui.Exclusion, Global) /* R-2403: rare, once for each completed set */).Entries.FirstOrDefault(e => e.Set.SetId == setId) is { Excluded: false, Followed: true };

    private CollectionView Make(ProgressOptions options, ContentExclusion exclusion, GlobalRules? rules)
        => CollectionViewBuilder.Build(catalog.Sets, catalog.Resolver, tracker.Snapshot, options, metadata, exclusion, rules?.Key is null ? null : rules.OfOutfits(ExpansionOf));

    private CollectionView? obtainedFor;
    private HashSet<uint> obtained = [];

    /// <summary>R-241: a complete set, with ownership known.</summary>
    public bool IsObtained(uint setId)
    {
        var current = View;
        if (!ReferenceEquals(current, obtainedFor))
        {
            obtained = Known ? current.Entries.Where(e => e.Progress.Completion == CompletionState.Complete).Select(e => e.Set.SetId).ToHashSet() : [];
            obtainedFor = current;
        }

        return obtained.Contains(setId);
    }

    /// <summary>R-190: sets that count, owned when complete.</summary>
    public IEnumerable<ProgressItem> ProgressItems()
        => View.Entries
            .Where(e => e.Progress.Completion != CompletionState.NotApplicable && !e.Excluded && e.Followed)
            .Select(e => new ProgressItem(Sections.Outfit, e.Set.SetId, e.Progress.Completion == CompletionState.Complete, ExpansionOf(e.Set.SetId)));

    public void Draw()
    {
        RefreshView();
        if (view is null)
        {
            return;
        }

        DrawSummary(view);
        DrawToolbar(view);
        ImGui.Separator();

        var available = ImGui.GetContentRegionAvail();
        var listWidth = MathF.Max(320 * ImGuiHelpers.GlobalScale, available.X * 0.45f);
        if (ImGui.BeginChild("##sets", new Vector2(listWidth, 0), true))
        {
            if (visible.Count == 0)
            {
                if (Toolbar.EmptyState(FiltersActive))
                {
                    ResetFilters();
                }
            }
            else if (ui.Grouped(config.GroupOutfitsByExpansion))
            {
                foreach (var group in groups)
                {
                    var complete = group.Items.Count(e => e.Progress.Completion == CompletionState.Complete);
                    if (ImGui.CollapsingHeader($"{ui.ExpansionName(group.Expansion)}  —  {L.F(Text.Progress, complete, group.Items.Count)}###outfitexp{group.Expansion}", ImGuiTreeNodeFlags.DefaultOpen))
                    {
                        DrawSetList(group.Items, $"{group.Expansion}");
                    }
                }
            }
            else
            {
                DrawSetList(visible, "all");
            }
        }

        ImGui.EndChild();
        ImGui.SameLine();
        if (ImGui.BeginChild("##details", Vector2.Zero, true))
        {
            DrawDetails();
        }

        ImGui.EndChild();
    }

    private ProgressOptions CurrentOptions() => new(config.Armoire, config.OppositeGender, tracker.Character);

    private SetQuery CurrentQuery() => Query(search);

    // ---- Shared with the native window (spec F28, R-283 to R-287) ----

    /// <summary>The section's filters with a given search text.</summary>
    public SetQuery Query(string text)
        => new(text, Follows ? config.States : null, config.GenderFilter, config.IncludeCategories, config.ExcludeCategories, Sort, config.Descending) { Others = ui.NamesFor(text) };

    public Core.Outfits.Gender? Character => tracker.Character;

    /// <summary>Icon of an item or of a set (sets are items too).</summary>
    /// <summary>R-531, R-535.</summary>
    public IReadOnlyList<Facet> FacetList => field ??=
    [
        .. catalog.OutfitFacets,
        .. OutfitFacets.More(
            [.. catalog.Sets.Select(s => (s.SetId, (IReadOnlyList<string>)[.. metadata.For(s.SetId).Select(m => m.Category).Distinct(StringComparer.Ordinal)], GenderRules.Classify(s)))], Whole, L.Category, L.Language),
    ];

    /// <summary>R-1661.</summary>
    private Dictionary<uint, ItemProperties> Whole => field ??= catalog.Sets
        .Select(s => (s.SetId, Item: OutfitFacets.Whole(s.Pieces.Where(p => catalog.Properties.ContainsKey(p.ItemId)).Select(p => catalog.Properties[p.ItemId]))))
        .Where(s => s.Item is not null).ToDictionary(s => s.SetId, s => s.Item!.Value);

    /// <summary>R-1664.</summary>
    public ItemProperties? PropertiesOf(uint item) => catalog.Properties.TryGetValue(item, out var known) ? known : null;

    /// <summary>R-1660: every column but the name, the pieces and the state.</summary>
    public IReadOnlyList<ListCell> Cells
    {
        get
        {
            if (field is null)
            {
                ItemProperties? WholeOf(uint id) => Whole.TryGetValue(id, out var known) ? known : null;
                var own = OutfitCells.Own(catalog.OutfitClasses.GetValueOrDefault, WholeOf);
                var facts = new OptionalFacts(FacetList, id => ExpansionOf(id) is { } known ? ui.ExpansionName(known) : null, PatchOf, WholeOf, System.Globalization.CultureInfo.CurrentCulture);
                field = [.. own, .. ColumnChoices.Optional(true, false, own, facts, [.. catalog.Sets.Select(s => s.SetId)])];
            }

            return field;
        }
    }

    /// <summary>What the cells of an outfit are made from.</summary>
    public RowFacts FactsOf(uint setId) => new(metadata.For(setId), null, L.Category, Labels.OfSource) { Id = setId };

    /// <summary>R-1663: null when the name, the pieces or the state sort.</summary>
    public string? SortColumn
    {
        get => config.OutfitSortColumn;
        set
        {
            if (config.OutfitSortColumn != value)
            {
                config.OutfitSortColumn = value;
                Changed();
            }
        }
    }

    private readonly Dictionary<string, string> chosenFacets = new(StringComparer.Ordinal); // R-1662, not saved

    public IReadOnlyDictionary<string, string> ChosenFacets => chosenFacets;

    public bool FacetsActive => Facets.Active(FacetList, chosenFacets);

    /// <summary>R-1662: null for "all".</summary>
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

    public uint IconOf(uint itemId) => catalog.Icons.GetValueOrDefault(itemId);

    /// <summary>R-284: ownership sources not read yet, named, or null.</summary>
    public string? UnreadSources
        => tracker.Character is not null && tracker.Snapshot.UnknownSources.Count > 0
            ? string.Join(", ", tracker.Snapshot.UnknownSources.Order().Select(Labels.Of))
            : null;

    /// <summary>Incremented whenever a filter changes (the sets are mutated in place).</summary>
    public int FilterVersion { get; private set; }

    public GenderFilter Gender
    {
        get => config.GenderFilter;
        set
        {
            if (config.GenderFilter != value)
            {
                config.GenderFilter = value;
                Changed();
            }
        }
    }

    public SetSortOrder Sort
    {
        get => HeadingSorts.Effective(config.Sort, Follows); // R-1014
        set
        {
            if (config.Sort != value)
            {
                config.Sort = value;
                Changed();
            }
        }
    }

    public bool Descending
    {
        get => config.Descending;
        set
        {
            if (config.Descending != value)
            {
                config.Descending = value;
                Changed();
            }
        }
    }

    /// <summary>R-287: completion states shown (none = all, R-72).</summary>
    public bool ShowsState(CompletionState state) => config.States.Contains(state);

    public void SetState(CompletionState state, bool on)
    {
        if (on ? config.States.Add(state) : config.States.Remove(state))
        {
            Changed();
        }
    }

    public IReadOnlySet<string> IncludedCategories => config.IncludeCategories;

    public IReadOnlySet<string> ExcludedCategories => config.ExcludeCategories;

    public void SetCategory(string category, bool include, bool on)
    {
        if (include)
        {
            CategorySelection.SetIncluded(config.IncludeCategories, config.ExcludeCategories, category, on);
        }
        else
        {
            CategorySelection.SetExcluded(config.IncludeCategories, config.ExcludeCategories, category, on);
        }

        Changed();
    }

    /// <summary>Recomputes progress only when ownership or options change, and filtering only when the query changes.</summary>
    private void RefreshView()
    {
        var options = CurrentOptions();
        var exclusion = ui.Exclusion;
        var rules = Follows ? Global?.Key : null;
        if (view is null || rules != viewRules || viewVersion != tracker.Version || viewOptions != options || viewExclusion != exclusion)
        {
            viewExclusion = exclusion;
            viewRules = rules;
            view = Make(options, exclusion, rules is null ? null : Global);
            viewVersion = tracker.Version;
            viewOptions = options;
            filterDirty = true;
        }

        if (filterDirty)
        {
            visible = SetQueryEngine.Apply(view.Entries, CurrentQuery(), tracker.Character);
            groups = Expansions.Group(visible, e => ExpansionOf(e.Set.SetId));
            filterDirty = false;
        }
    }

    private void Changed()
    {
        FilterVersion++;
        filterDirty = true;
        ui.Save();
    }

    private void DrawSummary(CollectionView current)
    {
        var s = current.Summary;
        var badges = new List<Badge>();
        if (tracker.Character is null)
        {
            badges.Add(new Badge(FontAwesomeIcon.UserSlash, Labels.Grey, L.T(Text.NoCharacterOutfits)));
        }
        else if (tracker.Snapshot.UnknownSources.Count > 0)
        {
            var missing = string.Join(", ", tracker.Snapshot.UnknownSources.Order().Select(Labels.Of));
            badges.Add(new Badge(FontAwesomeIcon.ExclamationTriangle, Labels.Yellow, L.F(Text.NotYetRead, missing)));
        }

        if (UiContext.ExcludedBadge(current.Excluded) is { } excluded)
        {
            badges.Add(excluded);
        }

        var fraction = s.Sets == 0 ? 0f : (float)s.CompleteSets / s.Sets;
        Toolbar.Header(fraction, L.F(Text.OutfitSummary, s.CompleteSets, s.Sets, s.AcquiredPieces, s.Pieces), badges);
    }

    private bool FiltersActive
        => search.Length > 0 || config.States.Count > 0 || config.GenderFilter != GenderFilter.Any
           || config.IncludeCategories.Count > 0 || config.ExcludeCategories.Count > 0;

    public void ResetFilters()
    {
        search = string.Empty;
        config.States.Clear();
        config.GenderFilter = GenderFilter.Any;
        config.IncludeCategories.Clear();
        config.ExcludeCategories.Clear();
        chosenFacets.Clear();
        Changed();
    }

    /// <summary>Same layout as the other sections, plus the gender filter.</summary>
    private void DrawToolbar(CollectionView current)
    {
        var stateWidth = Toolbar.ComboWidth(Toolbar.MultiPreviews<CompletionState>(Text.FilterState, Labels.Of));
        var genderWidth = Toolbar.ComboWidth(Toolbar.Previews<GenderFilter>(null, Labels.Of));
        var sourcesWidth = Toolbar.ComboWidth([Toolbar.SourcesPreview(99)]);
        var sortWidth = Toolbar.ComboWidth(Toolbar.Previews<SetSortOrder>(Text.SortBy, Labels.Of));
        var count = L.F(Text.Progress, visible.Count, current.Entries.Count(e => !e.Excluded));
        var reserved = stateWidth + genderWidth + sourcesWidth + sortWidth + (3 * Toolbar.IconWidth) + Toolbar.CountWidth(count);

        if (Toolbar.Search("##search", L.T(Text.SearchOutfits), ref search, Toolbar.SearchWidth(reserved, 8)))
        {
            filterDirty = true;
        }

        ImGui.SameLine();
        if (Toolbar.MultiCombo("##states", stateWidth, Text.FilterState, config.States, Labels.Of))
        {
            Changed();
        }

        ImGui.SameLine();
        var gender = config.GenderFilter;
        if (Toolbar.Combo("##gender", genderWidth, null, ref gender, Labels.Of))
        {
            config.GenderFilter = gender;
            Changed();
        }

        ImGui.SameLine();
        if (Toolbar.Sources("##categories", sourcesWidth, current.Categories, config.IncludeCategories, config.ExcludeCategories))
        {
            Changed();
        }

        ImGui.SameLine();
        var sort = config.Sort;
        if (Toolbar.Combo("##sort", sortWidth, Text.SortBy, ref sort, Labels.Of))
        {
            config.Sort = sort;
            Changed();
        }

        ImGui.SameLine();
        if (Toolbar.Icon("##dirOutfits", config.Descending ? FontAwesomeIcon.SortAmountDown : FontAwesomeIcon.SortAmountUp, L.T(config.Descending ? Text.SortDescending : Text.SortAscending)))
        {
            config.Descending = !config.Descending;
            Changed();
        }

        ImGui.SameLine();
        var grouped = config.GroupOutfitsByExpansion;
        if (ui.GroupToggle("outfits", ref grouped))
        {
            config.GroupOutfitsByExpansion = grouped;
            Changed();
        }

        ImGui.SameLine();
        if (Toolbar.Icon("##resetOutfits", FontAwesomeIcon.Undo, L.T(Text.ResetFilters), disabled: !FiltersActive))
        {
            ResetFilters();
        }

        Toolbar.Count(count);
    }

    private void DrawSetList(IReadOnlyList<SetEntry> entries, string id)
    {
        if (!ImGui.BeginTable($"##setTable{id}", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
        {
            return;
        }

        ImGui.TableSetupColumn("##wish", ImGuiTableColumnFlags.WidthFixed, 24);
        ImGui.TableSetupColumn(L.T(Text.ColumnSet), ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn(L.T(Text.ColumnPieces), ImGuiTableColumnFlags.WidthFixed, 80 * ImGuiHelpers.GlobalScale);
        ImGui.TableSetupColumn(L.T(Text.ColumnStatus), ImGuiTableColumnFlags.WidthFixed, 110);
        ImGui.TableHeadersRow();

        foreach (var entry in entries)
        {
            var p = entry.Progress;
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            SetWishStar(entry);
            ImGui.TableNextColumn();
            if (ImGui.Selectable($"{entry.Set.Name}##{entry.Set.SetId}", entry.Set.SetId == selectedSetId, ImGuiSelectableFlags.SpanAllColumns))
            {
                selectedSetId = entry.Set.SetId;
            }

            ImGui.TableNextColumn();
            ImGui.TextUnformatted($"{p.Acquired}/{p.Total}");
            if (Known && p.ToStore > 0)
            {
                ImGui.SameLine();
                Widgets.InlineIcon(FontAwesomeIcon.Inbox, Labels.Yellow, L.F(Text.ToStoreTooltip, p.ToStore)); // R-36
            }
            ImGui.TableNextColumn();
            ImGui.TextColored(Labels.ColorOf(p.Completion), Labels.Of(p.Completion));
        }

        ImGui.EndTable();
    }

    /// <summary>R-303: the set's star (un)wishes its missing pieces; no star without missing piece.</summary>
    private void SetWishStar(SetEntry entry)
    {
        if (ui.CurrentWishlist is null)
        {
            return;
        }

        var state = PieceWishes.SetState(entry, id => ui.IsWished(Sections.OutfitPiece, id));
        if (state != WishState.None && Widgets.Star($"wishset{entry.Set.SetId}", state == WishState.On))
        {
            ui.ToggleSetWish(entry);
        }
    }

    /// <summary>Spec R-305: wished pieces, with their set, state and sources.</summary>
    public int DrawWishedPieces(IReadOnlySet<uint> ids)
    {
        var rows = PieceWishes.Rows(View, ids, Known, IconOf, Labels.Describe, L.Language, id => ui.IsWished(Sections.OutfitPiece, id));
        if (rows.Count == 0 || !ImGui.BeginTable("##wishPieces", 6, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
        {
            return rows.Count;
        }

        ImGui.TableSetupColumn("##wish", ImGuiTableColumnFlags.WidthFixed, 24);
        ImGui.TableSetupColumn("##icon", ImGuiTableColumnFlags.WidthFixed, 28);
        ImGui.TableSetupColumn(L.T(Text.ColumnPiece), ImGuiTableColumnFlags.WidthStretch, 2);
        ImGui.TableSetupColumn(L.T(Text.ColumnSet), ImGuiTableColumnFlags.WidthStretch, 2);
        ImGui.TableSetupColumn(L.T(Text.ColumnStatus), ImGuiTableColumnFlags.WidthFixed, 90);
        ImGui.TableSetupColumn(L.T(Text.ColumnSources), ImGuiTableColumnFlags.WidthStretch, 3);
        ImGui.TableHeadersRow();
        foreach (var row in rows)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            Widgets.WishStar(ui, Sections.OutfitPiece, row.Id, row.Status == RowStatus.Owned);
            ImGui.TableNextColumn();
            DrawIcon(row.Id, 24);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(row.Name);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(row.SectionLabel ?? string.Empty);
            ImGui.TableNextColumn();
            var (label, color) = row.Status switch
            {
                RowStatus.Owned => (L.T(Text.Owned), Labels.Green),
                RowStatus.Missing => (L.T(Text.Missing), Labels.Red),
                _ => ("?", Labels.Grey),
            };
            ImGui.TextColored(color, label);
            ImGui.TableNextColumn();
            CollectibleTab.DrawSources(row.SourceList);
        }

        ImGui.EndTable();
        return rows.Count;
    }

    private void DrawDetails()
    {
        var entry = view?.Entries.FirstOrDefault(e => e.Set.SetId == selectedSetId);
        if (entry is null)
        {
            ImGui.TextColored(Labels.Grey, L.T(Text.SelectSet));
            return;
        }

        var p = entry.Progress;
        DrawIcon(entry.Set.SetId, 40);
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.TextUnformatted(entry.Set.Name);
        ImGui.TextColored(Labels.ColorOf(p.Completion), L.F(Text.SetDetail, Labels.Of(p.Completion), p.Acquired, p.Total));
        if (Known && p.ToStore > 0)
        {
            ImGui.SameLine();
            ImGui.TextColored(Labels.Yellow, "· " + L.F(Text.ToStoreCount, p.ToStore));
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(L.F(Text.ToStoreTooltip, p.ToStore));
            }
        }
        ImGui.EndGroup();

        foreach (var source in entry.Sources)
        {
            ImGui.BulletText(Labels.Describe(source));
        }

        if (entry.Sources.Count == 0)
        {
            ImGui.TextColored(Labels.Grey, L.T(Text.UnknownSource));
        }

        ImGui.Separator();
        if (!ImGui.BeginTable("##pieces", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
        {
            return;
        }

        ImGui.TableSetupColumn(L.T(Text.ColumnPiece), ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn(L.T(Text.ColumnSlot), ImGuiTableColumnFlags.WidthFixed, 130);
        ImGui.TableSetupColumn(L.T(Text.ColumnStatus), ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableHeadersRow();

        foreach (var piece in p.Pieces)
        {
            var excluded = piece.Counting != PieceCounting.Counted;
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            if (ui.CurrentWishlist is not null
                && PieceWishes.PieceState(piece, id => ui.IsWished(Sections.OutfitPiece, id)) != WishState.None) // R-303
            {
                Widgets.WishStar(ui, Sections.OutfitPiece, piece.Piece.ItemId, piece.State != PieceState.Missing);
                ImGui.SameLine();
            }

            DrawIcon(piece.Piece.ItemId, 24);
            ImGui.SameLine();
            if (excluded)
            {
                ImGui.TextColored(Labels.Grey, piece.Piece.Name);
            }
            else
            {
                ImGui.TextUnformatted(piece.Piece.Name);
            }

            ImGui.TableNextColumn();
            ImGui.TextUnformatted(Labels.Of(piece.Piece.Slot));
            ImGui.TableNextColumn();
            var state = Labels.Of(piece.State);
            ImGui.TextColored(excluded ? Labels.Grey : Labels.ColorOf(piece.State), excluded ? $"{state} — {Labels.Of(piece.Counting)}" : state);
        }

        ImGui.EndTable();
    }

    private void DrawIcon(uint itemId, float size)
        => Widgets.Icon(ui.Textures, catalog.Icons.GetValueOrDefault(itemId), size);
}

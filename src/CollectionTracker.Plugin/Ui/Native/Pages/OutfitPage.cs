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
/// Spec R-283 to R-287, R-310 to R-312: outfit sets. Toolbar (search, filters, reset), banner, then the list of
/// sets (left) and the selected set with its pieces (right).
/// </summary>
internal sealed class OutfitPage(NativeSources sources, Action<string, Func<SectionOptions>> openOptions, PreviewLinks preview, Action<WishLink> open) : NativePage
{
    private const float SearchWidth = 320f;
    private const float DetailHeader = (2 * Line) + 4f;

    private static readonly CompletionState[] States = Enum.GetValues<CompletionState>();

    private string search = string.Empty;
    private ExpansionChoice expansion = ExpansionChoice.Any;
    private IReadOnlyList<ExpansionChoice> expansionChoices = [ExpansionChoice.Any];
    private uint selected;
    private string grouping = Groupings.None; // R-531, not saved

    private TextInputNode? searchInput;
    private CircleButtonNode? filtersButton;
    private CircleButtonNode? resetButton; // R-973
    private ProgressBanner? banner;
    private ListNode<SetRow, SetRowNode>? sets;
    private FooterLine? footer; // R-971
    private IconImageNode? detailIcon;
    private ItemZoneNode? detailZone;
    private MenuTarget? detailTarget;
    private TextNode? detailName;
    private IdNode? detailId; // R-1423
    private TextNode? detailHeader;
    private TextNode? detailCount;
    private InfoListNode? detailSources; // R-990
    private uint shownSources; // the outfit
    private TabBarNode? detailBar; // R-1032
    private bool sourcesShown; // R-1032, not saved
    private readonly LocalSort pieceSort = new(); // R-1020
    private ColumnHeadings? pieceHeadings;
    private ColumnHeadings? setHeadings;
    private TextNode? detailStore;
    private TextNode? placeholder;
    private ListNode<PieceRow, PieceRowNode>? pieces;
    private ResNode? body;
    private WarningPanel? warning;
    private CollectionView? shownView;
    private (string Search, int Filters, ExpansionChoice Expansion, int Wishes, uint Selected, Gender? Character, string? Unread, string Grouping, int Spoilers, int PieceSort, int Names)? shownFilters;

    private OutfitView Outfits => sources.Outfits;

    private bool Followed => Outfits.Follows; // R-921

    /// <summary>R-1210.</summary>
    private bool Coloured => !sources.Ui.Config.QuestStateText;

    /// <summary>R-924.</summary>
    private SectionOptions MakeSettings() => SectionOptions.Plain(OutfitView.Title, []) with
    {
        FiltersOnly = false,
        Caption = L.T(Text.NativeSettings),
        Tracking = [sources.Ui.TrackingToggle(Sections.Outfit, L.T(Text.TrackingHere))],
    };

    /// <summary>R-1012: the column that sorts, if there is one.</summary>
    private HeadingSort Sorting => new(OutfitColumns.Sets.FirstOrDefault(c => HeadingSorts.OutfitSort(c, true) == Outfits.Sort)?.Id ?? string.Empty, Outfits.Descending);

    private void ShowSetHeadings() => setHeadings?.Show(TwoLines.Columns(OutfitColumns.For(OutfitColumns.Sets, Followed && !Coloured), setHeadings.LineWidth), Sorting);

    /// <summary>R-1011.</summary>
    private void SortBy(ListColumn column)
    {
        var next = HeadingSorts.Next(Sorting, column.Id, string.Empty);
        Outfits.Sort = next.Column.Length == 0 ? SetSortOrder.SetId : HeadingSorts.OutfitSort(column, Followed) ?? SetSortOrder.SetId;
        Outfits.Descending = next.Descending;
    }

    /// <summary>R-840: a piece in its tab, with its page.</summary>
    private void ShowPiece(uint item) => ShowPage(new InfoTarget(InfoKind.Item, item));

    /// <summary>R-992.</summary>
    private void ShowQuest(uint id)
    {
        if (sources.Tabs.First(t => t.Kind == CollectibleKind.Quest).QuestLine?.Invoke(id) is { } quest)
        {
            QuestLinks.Show(sources, quest, open, preview);
        }
    }

    private void ShowPage(InfoTarget page)
    {
        if (sources.TabOf(page) is { } link)
        {
            open(link);
        }

        preview.Details(page);
    }

    protected override void Build(ResNode root, Vector2 size)
    {
        searchInput = new TextInputNode
        {
            Size = new Vector2(SearchWidth, Bar),
            PlaceholderString = L.T(Text.Search), // R-310: the longer outfit text did not fit
            OnInputReceived = text => search = text.ExtractText(),
        };
        searchInput.AttachNode(root);
        if (search.Length > 0)
        {
            searchInput.SetValueSilent(search);
        }

        var x = SearchWidth + Gap;
        filtersButton = NativeToolbar.FiltersButton(root, x, () => openOptions(CollectionAddon.FiltersOf(Sections.Outfit, Followed), () => MakeOptions() with { Reset = ResetFilters })); // R-382
        x += Bar + Gap;
        if (!sources.Ui.Config.TrackingOff)
        {
            NativeToolbar.SettingsButton(root, x, () => openOptions(CollectionAddon.SettingsOf(Sections.Outfit, true), MakeSettings)); // R-924
            x += Bar + Gap;
        }

        resetButton = NativeToolbar.ResetButton(root, x, ResetFilters); // R-973
        banner = new ProgressBanner(root, new Vector2(0f, Bar + 2f), size.X, x + Bar + Gap, Followed && !sources.Ui.Config.HideTabBars); // R-365, R-379, R-431, R-432

        NativeSeparator.Below(root, banner.Bottom, size.X); // R-377
        var top = banner.Bottom + 8f;
        var height = size.Y - top;
        body = new ResNode { Size = size }; // R-390: everything below the header, hidden behind a reading warning
        body.AttachNode(root);
        warning = new WarningPanel(root, new Vector2(0f, top), new Vector2(size.X, height)); // R-393: nothing to open from here
        var listWidth = MathF.Floor(size.X * 0.44f);
        setHeadings = new ColumnHeadings(body, new Vector2(0f, top), listWidth) { OnSort = SortBy, Sorts = c => HeadingSorts.OutfitSort(c, Followed) is not null }; // R-903, R-1011
        ShowSetHeadings();
        var bottom = size.Y - FooterLine.Height; // R-972
        footer = new FooterLine(body, new Vector2(0f, bottom), size.X);
        sets = new ListNode<SetRow, SetRowNode>
        {
            Position = new Vector2(0f, top + ColumnHeadings.Height),
            Size = new Vector2(listWidth, bottom - top - ColumnHeadings.Height),
            AllowReselection = true,
            AutoResetScroll = false, // R-316: only when the filters change
            OnOptionSelected = row => selected = row.IsHeader || row.Masked ? selected : row.SetId, // R-286, R-933
            NodeReferenceData = (Action<SetRow, bool>)((row, on) =>
            {
                if (OutfitRows.Selected(Outfits.View, row.SetId) is { } entry)
                {
                    sources.Ui.ToggleSetWish(entry); // R-303
                }
            }),
        };
        sets.AttachNode(body);

        NativeSeparator.Vertical(body, listWidth + Gap, top, bottom - top); // R-370
        var dx = listWidth + (2 * Gap);
        var dw = size.X - dx;
        detailIcon = new IconImageNode { Position = new Vector2(dx, top), Size = new Vector2(40f, 40f), FitTexture = true };
        detailIcon.AttachNode(body);
        detailName = AddText(body, new Vector2(dx + 48f, top), new Vector2(dw - 48f, Line));
        detailName.FontSize = 14;
        detailId = new IdNode();
        detailId.AttachNode(body);
        detailHeader = AddText(body, new Vector2(dx + 48f, top + Line), new Vector2((dw - 48f) * 0.3f, Line)); // R-900: state, pieces, to store
        detailCount = AddText(body, new Vector2(dx + 48f + ((dw - 48f) * 0.3f), top + Line), new Vector2((dw - 48f) * 0.35f, Line));
        detailStore = AddText(body, new Vector2(dx + 48f + ((dw - 48f) * 0.65f), top + Line), new Vector2((dw - 48f) * 0.35f, Line), color: Labels.Yellow);
        placeholder = AddText(body, new Vector2(dx, top), new Vector2(dw, Line), L.T(Text.SelectSet), Labels.Grey);
        detailZone = new ItemZoneNode { Position = new Vector2(dx, top), Size = new Vector2(dw, 40f), Target = () => detailTarget }; // R-330
        detailZone.AttachNode(body);
        detailSources = new InfoListNode(new QuestInfoActions(open, sources.ShowOnMap, ShowQuest) { Inside = ShowPage }) // R-990, R-992
        {
            Position = new Vector2(dx, top + DetailHeader + Bar + Gap),
            Size = new Vector2(dw, bottom - top - DetailHeader - Bar - Gap),
            IsVisible = false,
        };
        detailSources.AttachNode(body);
        var piecesTop = top + DetailHeader + Bar + Gap;
        pieceHeadings = pieceSort.Headings(body, new Vector2(dx, piecesTop), dw); // R-903
        piecesTop += ColumnHeadings.Height;
        pieces = new ListNode<PieceRow, PieceRowNode>
        {
            Position = new Vector2(dx, piecesTop),
            Size = new Vector2(dw, bottom - piecesTop),
            EnableSelection = false,
            ShowPlaceholderString = false,
            NodeReferenceData = new PieceActions(
                (row, _) => sources.Ui.ToggleWish(Sections.OutfitPiece, row.ItemId, row.State != PieceState.Missing), // R-303
                row => ShowPiece(row.ItemId)),
        };
        pieces.AttachNode(body);
        var onSources = sourcesShown; // a bar may choose its first button
        detailBar = new TabBarNode { Position = new Vector2(dx, top + DetailHeader), Size = new Vector2(dw, Bar), IsVisible = false };
        detailBar.AttachNode(body);
        detailBar.AddTab(L.T(Text.PagePieces), () => ShowPart(false));
        detailBar.AddTab(L.T(Text.PageSources), () => ShowPart(true));
        detailBar.SelectTab(L.T(onSources ? Text.PageSources : Text.PagePieces));
        ShowPart(onSources);
    }

    /// <summary>R-1032: the pieces or the sources of the outfit, when there is one.</summary>
    private void ShowPart(bool ofSources)
    {
        sourcesShown = ofSources;
        var any = detailBar?.IsVisible == true;
        if (detailSources is not null && pieceHeadings is not null && pieces is not null)
        {
            detailSources.IsVisible = any && ofSources;
            pieceHeadings.IsVisible = any && !ofSources;
            pieces.IsVisible = any && !ofSources;
            if (detailSources.IsVisible)
            {
                detailSources.Reveal(); // R-1424
            }
        }
    }

    protected override void ReleaseNodes()
    {
        searchInput = null;
        filtersButton = null;
        resetButton = null;
        banner = null;
        sets = null;
        footer = null;
        detailIcon = null;
        detailZone = null;
        detailName = null;
        detailId = null;
        detailHeader = null;
        detailStore = null;
        detailCount = null;
        detailBar = null;
        detailSources = null;
        shownSources = 0;
        pieceHeadings = null;
        setHeadings = null;
        placeholder = null;
        pieces = null;
        body = null;
        warning = null;
        shownView = null;
        shownFilters = null;
    }

    /// <summary>R-311, R-312: status (instead of gender) and expansion.</summary>
    private SectionOptions MakeOptions() => SectionOptions.Of(Outfits,
    [
        .. Followed ? (Choice[])[new Choice(L.T(Text.FilterState), () => [.. StateChoices.Options(States, CurrentState()).Select(StateLabel)],
            () => NativeToolbar.IndexOf(StateChoices.Options(States, CurrentState()), CurrentState()), SetStateChoice)] : [], // R-921
        new Choice(L.T(Text.NativeExpansion), () => [.. expansionChoices.Select(c => c.All ? L.T(Text.AllExpansions) : sources.ExpansionName(c.Expansion))],
            () => NativeToolbar.IndexOf(expansionChoices, expansion), i => expansion = expansionChoices[i]),
        new Choice(L.T(Text.NativeGrouping), () => [.. GroupingChoices.Select(g => Groupings.Name(g, false, Outfits.FacetList, L.Language))],
            () => NativeToolbar.IndexOf(GroupingChoices, CurrentGrouping), i => grouping = GroupingChoices[i]), // R-531
    ]);

    private IReadOnlyList<string> GroupingChoices => Groupings.For(Outfits.FacetList, false, Followed);

    private string CurrentGrouping => GroupingChoices.Contains(grouping) ? grouping : Groupings.None;

    /// <summary>R-531 to R-533.</summary>
    private IReadOnlyList<SetRow> Grouped(IReadOnlyList<SetRow> rows) => CurrentGrouping switch
    {
        Groupings.State => Groupings.SetsByState(rows, Labels.Of),
        Groupings.Expansion => Groupings.SetsByExpansion(rows, Outfits.ExpansionOf, sources.ExpansionName),
        _ => Outfits.FacetList.FirstOrDefault(f => f.Id == CurrentGrouping) is { } facet ? Groupings.Sets(rows, facet, L.Language) : rows,
    };

    /// <summary>No state in the saved set means every state is shown.</summary>
    private StateChoice CurrentState()
    {
        var none = States.All(s => !Outfits.ShowsState(s));
        return StateChoices.Of(States, s => none || Outfits.ShowsState(s));
    }

    private static string StateLabel(StateChoice choice)
        => choice.All ? L.T(Text.NativeAllStates)
            : choice.State is { } state ? Labels.Of(state)
            : L.T(Text.NativeCustom);

    private void SetStateChoice(int index)
    {
        var options = StateChoices.Options(States, CurrentState());
        if (index < 0 || index >= options.Count || StateChoices.Apply(States, options[index]) is not { } shown)
        {
            return; // "custom": nothing changes
        }

        var all = options[index].All;
        foreach (var state in States)
        {
            Outfits.SetState(state, !all && shown(state));
        }
    }

    /// <summary>R-307: selects a set, filtered out or not.</summary>
    public void Select(uint setId) => selected = setId;

    private void ResetFilters()
    {
        Outfits.ResetFilters();
        search = string.Empty;
        searchInput?.SetValueSilent(string.Empty);
        expansion = ExpansionChoice.Any;
    }

    public override void Refresh()
    {
        if (filtersButton is null || banner is null || sets is null || pieces is null)
        {
            return;
        }

        NativeLists.Guard(sets); // R-316
        detailSources?.Tick();
        if (numbered != sources.ShowsIds())
        {
            NameIt();
        }

        banner.Sync(); // R-388
        footer?.Sync(); // R-963
        var view = Outfits.View;
        if (!ReferenceEquals(view, shownView))
        {
            expansionChoices = OutfitRows.ExpansionChoices(view, Outfits.ExpansionOf);
            expansion = DisplayRows.Normalize(expansion, expansionChoices); // R-277
        }

        var character = Outfits.Character;
        var unread = sources.Ui.SimulateUnread && character is not null
            ? string.Join(", ", Enum.GetValues<OwnershipSource>().Select(Labels.Of)) // R-375
            : Outfits.UnreadSources;
        var filters = (search, Outfits.FilterVersion, expansion, sources.Ui.WishlistVersion, selected, character, unread, grouping, sources.Spoilers.Version, (pieceSort.Version * 2) + (Coloured ? 1 : 0), sources.Ui.NamesFor(search).Version);
        if (ReferenceEquals(view, shownView) && filters == shownFilters)
        {
            return;
        }

        ShowSetHeadings();
        var filtersChanged = shownFilters is not { } old
                             || (old.Search, old.Filters, old.Expansion, old.Grouping) != (search, Outfits.FilterVersion, expansion, grouping);
        var known = character is not null;
        var wishlist = sources.Ui.CurrentWishlist;
        var options = new SetRowOptions(Outfits.ExpansionOf, expansion, wishlist is null ? null : id => sources.Ui.IsWished(Sections.OutfitPiece, id), selected);
        var ungrouped = OutfitRows.Sets(view, Outfits.Query(search), character, Outfits.IconOf, options);
        var setRows = Grouped(ungrouped);
        setRows = !Outfits.Descending && Outfits.Sort is SetSortOrder.SetId or SetSortOrder.Name ? setRows : RowOrder.Sections(setRows, r => r.IsHeader, ungrouped, r => r.SetId); // R-1024
        if (sources.Spoilers.Version != 0) // R-934
        {
            var secret = view.Entries.Where(e => sources.Spoilers.Hides(e, Outfits.ExpansionOf(e.Set.SetId))).Select(e => e.Set.SetId).ToHashSet();
            setRows = Spoilers.Apply(setRows, secret.Contains, sources.Spoilers.Remove || search.Length > 0);
        }

        NativeLists.Show(sets, [.. setRows.Select(r => (Followed ? r : OutfitRows.Unfollowed(r)) with { Coloured = Coloured })], filtersChanged);

        var notices = Followed ? OutfitRows.Notices(view, known, unread, L.Language) : []; // R-284, R-921
        WarningPanel.Apply(warning, body, DisplayRows.Warnings(notices)); // R-390
        var s = view.Summary;
        var filtering = FilterChoices.Active(!Followed || CurrentState() == StateChoice.Every, expansion, Outfits.IncludedCategories.Count, Outfits.ExcludedCategories.Count)
                        || Outfits.Gender != GenderFilter.Any;
        var narrowed = filtering || TextSearch.Clean(search).Length > 0;
        NativeToolbar.Enable(resetButton, narrowed); // R-973
        var share = Followed && narrowed
            ? OutfitRows.Share(view, known, setRows.Where(r => !r.IsHeader).Select(r => r.SetId).ToHashSet(), CultureInfo.CurrentCulture) : null; // R-960
        banner.Show(Followed ? OutfitRows.Progress(view, known, CultureInfo.CurrentCulture) with { Filter = share } : new BannerProgress(0f, s.Sets.ToString("N0", CultureInfo.CurrentCulture)), DisplayRows.HeaderNotices(notices),
            known && Followed ? L.F(Text.OutfitSummary, s.CompleteSets, s.Sets, s.AcquiredPieces, s.Pieces) : string.Empty); // R-283, R-310, R-365: pieces in the tooltip
        footer?.Show(DisplayRows.Footer(share ?? (narrowed ? DisplayRows.Listed(setRows.Count(r => !r.IsHeader), CultureInfo.CurrentCulture) : null), view.Effects, L.Language)); // R-961, R-971, R-1114
        filtersButton.Icon = filtering ? CircleButtonIcon.ActiveFilter : CircleButtonIcon.Filter;

        ShowDetail(OutfitRows.Selected(view, selected) is { } chosen && !sources.Spoilers.Hides(chosen, Outfits.ExpansionOf(chosen.Set.SetId)) ? chosen : null, known);
        shownView = view;
        shownFilters = filters;
    }

    private (string Name, uint Set) named;
    private bool numbered;

    /// <summary>R-1381.</summary>
    private void NameIt()
    {
        numbered = sources.ShowsIds();
        detailName?.String = named.Name;
        detailId?.Show(detailName, InfoIds.Told(named.Set), numbered);
    }

    /// <summary>R-286.</summary>
    private void ShowDetail(SetEntry? entry, bool known)
    {
        if (detailIcon is null || detailName is null || detailHeader is null || detailCount is null || detailSources is null || pieceHeadings is null || detailStore is null || placeholder is null || pieces is null || detailBar is null)
        {
            return;
        }

        var shown = entry is not null;
        detailIcon.IsVisible = shown;
        detailName.IsVisible = shown;
        detailHeader.IsVisible = shown && Followed; // R-921
        detailStore.IsVisible = shown && Followed;
        detailCount.IsVisible = shown && Followed;
        detailBar.IsVisible = shown;
        ShowPart(sourcesShown);
        placeholder.IsVisible = !shown;
        detailTarget = entry is null ? null : new MenuTarget(entry.Set.SetId, entry.Set.Name);
        if (detailZone is not null)
        {
            detailZone.IsVisible = shown;
            detailZone.SetTooltip(entry?.Set.SetId ?? 0, string.Empty); // R-302, R-330
        }

        if (entry is null)
        {
            detailId?.Show(null, string.Empty, false);
            pieces.Options = [];
            return;
        }

        var detail = OutfitRows.Detail(entry, known, Outfits.IconOf, Labels.Of, Labels.Describe, L.Language);
        detailIcon.IconId = detail.Icon;
        named = (detail.Name, entry.Set.SetId);
        NameIt();
        detailHeader.String = entry.Followed ? Labels.Of(entry.Progress.Completion) : L.T(Text.CraftUntracked); // R-900, R-1121
        detailCount.String = L.F(Text.PiecesObtained, OutfitRows.PieceCount(entry.Progress));
        detailHeader.TextColor = entry.Followed ? Labels.ColorOf(entry.Progress.Completion) : Labels.Grey;
        detailStore.String = detail.ToStore ?? string.Empty;
        detailStore.TextTooltip = detail.ToStore is null ? string.Empty : L.F(Text.ToStoreTooltip, entry.Progress.ToStore);
        detailSources.Show(sources.OutfitSources(entry), shownSources != entry.Set.SetId);
        shownSources = entry.Set.SetId;
        var columns = OutfitColumns.For(OutfitColumns.Pieces, Followed);
        pieceHeadings.Show(TwoLines.Columns(columns, pieceHeadings.LineWidth), pieceSort.Now); // R-1020
        var pieceRows = OutfitRows.Pieces(entry, Outfits.IconOf, sources.Ui.CurrentWishlist is null ? null : id => sources.Ui.IsWished(Sections.OutfitPiece, id));
        pieces.Options = [.. RowOrder.Pieces(pieceRows, columns, pieceSort.Now).Select(r => r with { Followed = Followed })];
    }
}

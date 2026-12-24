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
/// Spec R-283 to R-287, R-310 to R-312, F156: outfit sets. Toolbar (search, filters, reset), banner, then the list;
/// a click opens the sheet of an outfit.
/// </summary>
internal sealed class OutfitPage(NativeSources sources, Action<string, Func<SectionOptions>> openOptions, PreviewLinks preview) : NativePage
{
    private const float SearchWidth = 320f;

    private static readonly CompletionState[] States = Enum.GetValues<CompletionState>();

    private string search = string.Empty;
    private ExpansionChoice expansion = ExpansionChoice.Any;
    private IReadOnlyList<ExpansionChoice> expansionChoices = [ExpansionChoice.Any];
    private uint selected;
    private bool opens; // R-1464: at the next update, once the change of tab has closed the side windows
    private string grouping = Groupings.None; // R-531, not saved

    private TextInputNode? searchInput;
    private CircleButtonNode? filtersButton;
    private CircleButtonNode? resetButton; // R-973
    private ProgressBanner? banner;
    private ListNode<SetRow, SetRowNode>? sets;
    private FooterLine? footer; // R-971
    private ColumnHeadings? setHeadings;
    private ResNode? body;
    private WarningPanel? warning;
    private CollectionView? shownView;
    private (string Search, int Filters, ExpansionChoice Expansion, int Wishes, uint Selected, Gender? Character, string? Unread, string Grouping, int Spoilers, bool Coloured, int Names)? shownFilters;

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
        setHeadings = new ColumnHeadings(body, new Vector2(0f, top), size.X) { OnSort = SortBy, Sorts = c => HeadingSorts.OutfitSort(c, Followed) is not null }; // R-903, R-1011
        ShowSetHeadings();
        var bottom = size.Y - FooterLine.Height; // R-972
        footer = new FooterLine(body, new Vector2(0f, bottom), size.X);
        sets = new ListNode<SetRow, SetRowNode>
        {
            Position = new Vector2(0f, top + ColumnHeadings.Height),
            Size = new Vector2(size.X, bottom - top - ColumnHeadings.Height),
            AllowReselection = true,
            AutoResetScroll = false, // R-316: only when the filters change
            OnOptionSelected = row =>
            {
                if (row is { IsHeader: false, Masked: false }) // R-933
                {
                    selected = row.SetId;
                    preview.Details(new InfoTarget(InfoKind.Outfit, row.SetId)); // R-1460
                }
            },
            NodeReferenceData = (Action<SetRow, bool>)((row, on) =>
            {
                if (OutfitRows.Selected(Outfits.View, row.SetId) is { } entry)
                {
                    sources.Ui.ToggleSetWish(entry); // R-303
                }
            }),
        };
        sets.AttachNode(body);
    }

    protected override void ReleaseNodes()
    {
        searchInput = null;
        filtersButton = null;
        resetButton = null;
        banner = null;
        sets = null;
        footer = null;
        setHeadings = null;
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

    /// <summary>R-307: selects a set, filtered out or not. <paramref name="sheet"/>: R-1464, with its sheet.</summary>
    public void Select(uint setId, bool sheet) => (selected, opens) = (setId, sheet && setId != 0);

    private void ResetFilters()
    {
        Outfits.ResetFilters();
        search = string.Empty;
        searchInput?.SetValueSilent(string.Empty);
        expansion = ExpansionChoice.Any;
    }

    public override void Refresh()
    {
        if (filtersButton is null || banner is null || sets is null)
        {
            return;
        }

        NativeLists.Guard(sets); // R-316
        if (opens)
        {
            opens = false;
            preview.Details(new InfoTarget(InfoKind.Outfit, selected));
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
        var filters = (search, Outfits.FilterVersion, expansion, sources.Ui.WishlistVersion, selected, character, unread, grouping, sources.Spoilers.Version, Coloured, sources.Ui.NamesFor(search).Version);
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
        shownView = view;
        shownFilters = filters;
    }
}

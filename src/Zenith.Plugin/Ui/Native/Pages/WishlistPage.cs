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
/// Spec R-282, R-305, R-307, F107: wished outfit pieces, then wished collectibles of every section, each line with a
/// button opening it where it lives. Columns, groups and filters as in a section.
/// </summary>
internal sealed class WishlistPage(NativeSources sources, Action<string, Func<SectionOptions>> openOptions, Action<WishLink> open, PreviewLinks preview) : NativePage
{
    private const float SearchWidth = 240f;
    private const float ButtonWidth = 130f;

    private static readonly Text[] Filtered = [Text.ColumnTab, Text.ColumnSource, Text.NativeExpansion]; // R-1092

    private readonly IReadOnlyList<WishColumn> all = WishColumns.All(CultureInfo.CurrentCulture);
    private readonly Dictionary<string, string> filters = new(StringComparer.Ordinal); // R-1092, not saved
    private IReadOnlyList<WishLine> wishes = [];
    private IReadOnlyList<WishColumn> offered = [];
    private string grouping = Groupings.None; // R-1091, not saved
    private string search = string.Empty;
    private int choices; // changes with the filters, the grouping and the columns
    private TextInputNode? searchInput;
    private CircleButtonNode? filtersButton;
    private CircleButtonNode? settingsButton;
    private CircleButtonNode? resetButton;
    private FooterLine? footer;
    private bool confirming; // R-440
    private TextNode? message;
    private TextButtonNode? clearButton;
    private TextButtonNode? budgetButton; // R-2500
    private ListNode<ItemRow, ItemRowNode>? budget; // R-2508
    private ColumnHeadings? budgetHeadings;
    private RowLayout? budgetLayout;
    private Budget? told; // what the budget shows
    private float messageX;
    private bool counting; // R-2500: the budget is shown in the place of the list
    private readonly HashSet<string> openedCurrencies = new(StringComparer.Ordinal); // R-2504, not saved
    private (int Stock, int Unlocks, bool Ready)? counted;
    private TextButtonNode? confirmButton;
    private TextButtonNode? cancelButton;
    private ListNode<ItemRow, ItemRowNode>? list;
    private ColumnHeadings? headings; // R-903
    private RowLayout? layout;
    private (int Version, HashSet<string>? List, int Views, string Search, int Choices, bool Confirming, int Folds, int Tracking, int Sort, int Names, bool Counting)? shown;
    private readonly LocalSort sort = new(); // R-1020
    private readonly HashSet<string> closedGroups = new(StringComparer.Ordinal); // R-610, not saved
    private int folds;

    private void Fold(ItemRow header)
    {
        GroupFolds.Switch(closedGroups, header);
        folds++;
    }

    private CollectibleTab? TabOf(ItemRow row) => sources.Tabs.FirstOrDefault(t => t.Section == row.Section);

    private CollectibleKind? KindOf(ItemRow row) => TabOf(row)?.Kind;

    private Dictionary<string, bool>? SavedColumns => sources.Ui.Config.Columns.GetValueOrDefault(MainWindow.WishlistId);

    private WishColumn? GroupedBy => offered.FirstOrDefault(c => c.Column.Id == grouping);

    /// <summary>R-1092: "all", then the values the wishes have now.</summary>
    private Choice FilterBy(Text heading)
    {
        var column = all.First(c => c.Column.Heading == heading);
        var id = column.Column.Id;
        return new Choice(
            column.Column.Title(L.Language),
            () => [L.T(Text.FacetAll), .. WishColumns.Values(column, wishes)],
            () => filters.TryGetValue(id, out var key) ? NativeToolbar.IndexOf(WishColumns.Values(column, wishes), key) + 1 : 0,
            i =>
            {
                var values = WishColumns.Values(column, wishes);
                if (i > 0 && i <= values.Count)
                {
                    filters[id] = values[i - 1];
                }
                else
                {
                    filters.Remove(id);
                }

                choices++;
            });
    }

    /// <summary>R-1091, R-1092.</summary>
    private SectionOptions MakeOptions() => SectionOptions.Plain(WishlistView.Title,
    [
        .. Filtered.Select(FilterBy),
        new Choice(
            L.T(Text.NativeGrouping),
            () => [L.T(Text.GroupByNothing), .. offered.Select(c => c.Column.Title(L.Language))],
            () => GroupedBy is { } by ? NativeToolbar.IndexOf(offered, by) + 1 : 0,
            i =>
            {
                grouping = i > 0 && i <= offered.Count ? offered[i - 1].Column.Id : Groupings.None;
                choices++;
            }),
    ]) with { Reset = Reset };

    /// <summary>R-1090: a window per set of offered columns; a digit first (<see cref="CollectionAddon.SettingsOf"/>).</summary>
    private void ShowSettings()
    {
        var columns = offered;
        var set = columns.Aggregate(0UL, (bits, c) => bits | (1UL << NativeToolbar.IndexOf(all, c)));
        openOptions(string.Create(CultureInfo.InvariantCulture, $"0{MainWindow.WishlistId}{set:x}"), () => SectionOptions.Plain(WishlistView.Title, []) with
        {
            FiltersOnly = false, // R-913
            Caption = L.T(Text.NativeSettings),
            Columns = [.. columns.Select(c => new Toggle(c.Column.Title(L.Language), () => ColumnChoices.Shown(c.Column, SavedColumns), on => SetColumns(saved => ColumnChoices.Set(saved, c.Column, on))))],
            DefaultColumns = () => SetColumns(saved => saved.Clear()),
        });
    }

    private void SetColumns(Action<Dictionary<string, bool>> change)
    {
        var saved = SavedColumns ?? [];
        change(saved);
        if (saved.Count == 0)
        {
            sources.Ui.Config.Columns.Remove(MainWindow.WishlistId);
        }
        else
        {
            sources.Ui.Config.Columns[MainWindow.WishlistId] = saved;
        }

        choices++;
    }

    private void Reset()
    {
        search = string.Empty;
        searchInput?.SetValueSilent(string.Empty);
        filters.Clear();
        choices++;
    }

    protected override void Build(ResNode root, Vector2 size)
    {
        searchInput = new TextInputNode
        {
            Size = new Vector2(SearchWidth, Bar),
            PlaceholderString = L.T(Text.Search),
            OnInputReceived = text => search = text.ExtractText(),
        };
        searchInput.AttachNode(root);
        if (search.Length > 0)
        {
            searchInput.SetValueSilent(search);
        }

        var x = SearchWidth + Gap;
        filtersButton = NativeToolbar.FiltersButton(root, x, () => openOptions(CollectionAddon.FiltersOf(MainWindow.WishlistId, true), MakeOptions));
        x += Bar + Gap;
        settingsButton = NativeToolbar.SettingsButton(root, x, ShowSettings);
        x += Bar + Gap;
        resetButton = NativeToolbar.ResetButton(root, x, Reset);
        x += Bar + Gap;
        var buttonsX = size.X - ButtonWidth;
        messageX = x;
        message = AddText(root, new Vector2(x, 0f), new Vector2(Math.Max(40f, buttonsX - ButtonWidth - (2 * Gap) - x), Bar), color: Inks.Grey);
        clearButton = Button(root, buttonsX, L.T(Text.WishlistClear), () => confirming = true); // R-440: asks first
        budgetButton = Button(root, buttonsX - ButtonWidth - Gap, L.T(Text.BudgetOpen), () => counting = !counting);
        cancelButton = Button(root, buttonsX, L.T(Text.NativeCancel), () => confirming = false);
        confirmButton = Button(root, buttonsX - ButtonWidth - Gap, L.T(Text.NativeConfirm), () =>
        {
            confirming = false;
            sources.Ui.ClearWishlist();
        });
        NativeSeparator.Below(root, Bar + 2f, size.X); // R-377
        var y = Bar + Gap + 4f;
        headings = sort.Headings(root, new Vector2(0f, y), size.X);
        y += ColumnHeadings.Height;
        layout = new RowLayout(false, false, false, false,
                (row, on) => sources.Ui.ToggleWish(row.Section ?? string.Empty, row.Id, row.Status == RowStatus.Owned),
                Open: row =>
                {
                    if (WishLink.Of(row, sources.Outfits.View) is { } link)
                    {
                        open(link); // R-307
                    }
                })
            {
                Status = false, // R-433: a wish is always missing
                PreviewIcon = row => KindOf(row) is { } kind ? PreviewLinks.IconOf(kind, row) : 0, // R-356, R-364
                ShowPreview = preview.Show,
                HoverPreview = preview.Hover, // R-363
                Chain = row => KindOf(row) == CollectibleKind.Quest ? () => preview.Chain(row.Id) : null, // R-565
                KindActions = row => TabOf(row) is { } tab ? ItemMenus.KindActions(tab.Kind, row.Status, tab.InDutyFinder(row.Id), tab.Leads(row.Id)) : [], // R-360, R-575
                UnlockQuest = row => TabOf(row)?.UnlockQuestOf(row.Id) is { } quest ? () => QuestLinks.Show(sources, quest, open, preview) // R-612
                    : TabOf(row)?.PlaceOf(row.Id) is { } place ? () => sources.ShowOnMap(place) : null, // R-699
                QuestLabel = row => TabOf(row)?.QuestLabelOf(row.Id), // R-613
                Toggle = Fold, // R-610
                Ornament = row => KindOf(row) == CollectibleKind.FashionAccessory && ItemMenus.CanEquip(row.Status, sources.OrnamentOwned(row.Id)) ? row.Id : 0, // R-337, R-353
                Action = row => KindOf(row) == CollectibleKind.BlueMagic ? sources.SpellAction(row.Id) : 0, // R-355
            };
        var bottom = size.Y - FooterLine.Height;
        footer = new FooterLine(root, new Vector2(0f, bottom), size.X);
        list = new ListNode<ItemRow, ItemRowNode>
        {
            Position = new Vector2(0f, y),
            Size = new Vector2(size.X, bottom - y),
            EnableSelection = false,
            ShowPlaceholderString = false,
            AutoResetScroll = false, // R-316
            NodeReferenceData = layout,
        };
        list.AttachNode(root);
        budgetHeadings = new ColumnHeadings(root, new Vector2(0f, y - ColumnHeadings.Height), size.X) { IsVisible = false };
        budgetLayout = new RowLayout(false, false, false, false, (_, _) => { }, Open: OpenPriced)
        {
            Wish = false,
            Coloured = true, // R-2502
            NameHeading = Text.ColumnCurrency,
            Cells = Budget.Columns,
            Toggle = FoldCurrency,
        };
        budget = new ListNode<ItemRow, ItemRowNode>
        {
            Position = new Vector2(0f, y),
            Size = new Vector2(size.X, bottom - y),
            EnableSelection = false,
            ShowPlaceholderString = false,
            AutoResetScroll = false, // R-316
            NodeReferenceData = budgetLayout,
            IsVisible = false,
        };
        budget.AttachNode(root);
    }

    /// <summary>R-2504: shown at the next update, not inside the event.</summary>
    private void FoldCurrency(ItemRow currency)
    {
        GroupFolds.Switch(openedCurrencies, currency);
        folds++;
    }

    /// <summary>R-2504: the page of a wish, or of a currency.</summary>
    private void OpenPriced(ItemRow row)
    {
        if (told?.WishOf(row) is not { } wish)
        {
            preview.Details(new InfoTarget(InfoKind.Item, row.Id));
        }
        else if (wish.Quest != 0)
        {
            preview.Chain(wish.Quest);
        }
        else if (wish.Page is { } page)
        {
            preview.Details(page);
        }
    }

    private BudgetWish Priced(WishLine wish)
    {
        var (row, tab) = (wish.Row, TabOf(wish.Row));
        var item = row.Section == Sections.OutfitPiece ? row.Id : tab?.ItemOf(row.Id) ?? 0;
        var quest = tab?.Kind == CollectibleKind.Quest;
        return new BudgetWish(item, row.Name, row.Icon != 0 ? row.Icon : item == 0 ? 0 : sources.ItemIcon(item))
        {
            Quest = quest ? row.Id : 0,
            Page = quest ? null : tab is null ? new InfoTarget(InfoKind.Item, item) : SectionPage.PageOf(tab, row.Id),
        };
    }

    /// <summary>R-2500: in the place of the list.</summary>
    /// <param name="again">It was not shown before.</param>
    private void ShowBudget(bool again)
    {
        if (message is null || budget is null || budgetHeadings is null || budgetLayout is null)
        {
            return;
        }

        told = sources.Advice?.BudgetOf(wishes.Where(w => w.Row.Status != RowStatus.Owned).Select(Priced));
        var rows = told?.Rows(openedCurrencies, c => (sources.ItemName(c), sources.ItemIcon(c)), L.Language) ?? [];
        (message.String, message.TextColor) = (L.T(told is null ? Text.GlobalSearchReading : told.Lines.Count == 0 ? Text.BudgetNothing : Text.BudgetHelp), Inks.Grey);
        message.TextTooltip = message.String;
        budgetHeadings.Show(budgetLayout.Columns(budgetHeadings.LineWidth));
        budgetHeadings.IsVisible = rows.Count > 0;
        NativeLists.Show(budget, [.. rows], again);
    }

    private static TextButtonNode Button(ResNode root, float x, string label, Action click)
    {
        var button = new TextButtonNode { Position = new Vector2(x, 0f), Size = new Vector2(ButtonWidth, Bar), String = label, OnClick = click, IsVisible = false };
        button.AttachNode(root);
        return button;
    }

    protected override void OnHidden() => (confirming, counting) = (false, false); // R-440: leaving the page cancels

    protected override void ReleaseNodes()
    {
        message = null;
        searchInput = null;
        filtersButton = null;
        settingsButton = null;
        resetButton = null;
        footer = null;
        clearButton = null;
        budgetButton = null;
        budget = null;
        budgetHeadings = null;
        budgetLayout = null;
        told = null;
        counted = null;
        confirmButton = null;
        cancelButton = null;
        list = null;
        headings = null;
        layout = null;
        shown = null;
        confirming = false;
    }

    /// <summary>R-1090: every wish with what its columns tell.</summary>
    private List<WishLine> WishesOf(HashSet<string> wishlist)
    {
        var bySection = wishlist
            .Select(Wishlist.Parse)
            .OfType<(string Section, uint Id)>()
            .GroupBy(e => e.Section, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlySet<uint>)g.Select(e => e.Id).ToHashSet(), StringComparer.Ordinal);
        WishLine Line(ItemRow row, string tab, int? expansion, string? patch, string? extra = null) => new(row, tab)
        {
            Expansion = expansion,
            ExpansionName = expansion is null ? null : sources.ExpansionName(expansion),
            Patch = patch,
            Item = row.ItemId == 0 ? null : sources.PropertiesOf(row.ItemId),
            Categories = [.. row.SourceList.Select(s => Labels.Category(s.Category))],
            Details = [.. row.SourceList.Select(Labels.OfSource), .. extra is null ? (string[])[] : [extra]],
        };
        var found = new List<WishLine>();
        var outfits = sources.Outfits;
        if (bySection.TryGetValue(Sections.OutfitPiece, out var ids))
        {
            var sets = outfits.View.Entries.SelectMany(e => e.Set.Pieces.Select(p => (p.ItemId, e.Set.SetId))).DistinctBy(p => p.ItemId).ToDictionary(p => p.ItemId, p => p.SetId);
            found.AddRange(PieceWishes.Rows(outfits.View, ids, outfits.Known, outfits.IconOf, Labels.Describe, L.Language, id => sources.Ui.IsWished(Sections.OutfitPiece, id))
                .Select(r => Line(r, OutfitView.Title, sets.TryGetValue(r.Id, out var set) ? outfits.ExpansionOf(set) : null, set == 0 ? null : outfits.PatchOf(set)) with { Outfit = r.SectionLabel }));
        }

        foreach (var tab in sources.Tabs.Where(t => bySection.ContainsKey(t.Section)))
        {
            found.AddRange(DisplayRows.WishedItems(tab.View, bySection[tab.Section], tab.Section, tab.Title, Labels.Describe, L.Language,
                    new ItemRowOptions(IsWished: id => sources.Ui.IsWished(tab.Section, id), ItemOf: tab.ItemOf, NameOf: tab.NameOf))
                .Select(r => DisplayRows.ShowsIcon(tab.Kind) || tab.Kind == CollectibleKind.PortraitFrame ? r : r with { Icon = 0 }) // R-301; frames keep their image for R-332
                .Select(r => Line(r, tab.Title, tab.ExpansionOf(r.Id), tab.PatchOf(r.Id), tab.Extra(r.Id)?.Detail)));
        }

        return found;
    }

    public override void Refresh()
    {
        if (message is null || budget is null || list is null || headings is null || layout is null)
        {
            return;
        }

        NativeLists.Guard(list); // R-316
        NativeLists.Guard(budget);
        footer?.Sync(); // R-963
        var wishlist = sources.Ui.CurrentWishlist;
        var views = sources.Tabs.Aggregate(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(sources.Outfits.View), (hash, tab) => HashCode.Combine(hash, System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(tab.View)));
        if (wishlist is not { Count: > 0 })
        {
            (confirming, counting) = (false, false); // R-440: nothing to remove
        }

        var key = (sources.Ui.WishlistVersion, wishlist, views, search, choices, confirming, folds, sources.Ui.TrackingVersion, sort.Version, sources.Ui.NamesFor(search).Version, counting);
        (int, int, bool)? priced = counting ? (sources.StockVersion(), sources.UnlockVersion(), sources.Advice?.KnowsSellers == true) : null; // R-2506
        if (shown == key && counted == priced)
        {
            return;
        }

        counted = priced;

        var previous = shown;
        shown = key;
        if (previous is not { } old || (old.Version, old.List, old.Views, old.Tracking) != (key.WishlistVersion, wishlist, views, key.TrackingVersion))
        {
            wishes = wishlist is null ? [] : WishesOf(wishlist);
            offered = WishColumns.Offered(all, wishes);
        }

        foreach (var gone in filters.Where(f => !WishColumns.Values(all.First(c => c.Column.Id == f.Key), wishes).Contains(f.Value, StringComparer.Ordinal)).ToList())
        {
            filters.Remove(gone.Key); // the last wish with this value was removed
        }

        var kept = WishColumns.Filter(wishes, offered, filters, search, sources.Ui.NamesFor(search));
        var by = GroupedBy;
        IReadOnlyList<WishColumn> columns = [.. offered.Where(c => c != by && ColumnChoices.Shown(c.Column, SavedColumns))]; // R-903
        var narrowed = filters.Count > 0 || TextSearch.Clean(search).Length > 0;
        (message.String, message.TextColor) = confirming
            ? (L.F(Text.WishlistClearConfirm, wishlist?.Count ?? 0), Inks.Yellow) // R-440
            : (DisplayRows.WishlistMessage(wishlist is not null, wishes.Count, 0, L.Language) ?? L.T(kept.Count == 0 ? Text.WishlistMatches : Text.WishlistHelp), Inks.Grey);
        message.TextTooltip = message.String;
        NativeToolbar.Enable(resetButton, narrowed); // R-973
        filtersButton?.Icon = filters.Count > 0 ? CircleButtonIcon.ActiveFilter : CircleButtonIcon.Filter;
        footer?.Show(DisplayRows.Footer(
            narrowed ? new FilterShare(0f, 0f, string.Create(CultureInfo.CurrentCulture, $"{kept.Count:N0} / {wishes.Count:N0}")) : null, GlobalEffects.None, L.Language)); // R-1092
        if (clearButton is not null && confirmButton is not null && cancelButton is not null)
        {
            clearButton.IsVisible = !confirming && !counting && wishlist is { Count: > 0 };
            confirmButton.IsVisible = confirming;
            cancelButton.IsVisible = confirming;
        }

        if (budgetButton is not null)
        {
            budgetButton.IsVisible = !confirming && wishlist is { Count: > 0 };
            budgetButton.String = L.T(counting ? Text.BudgetList : Text.BudgetOpen);
        }

        ShowParts();
        if (counting)
        {
            footer?.Show(DisplayRows.Footer(null, GlobalEffects.None, L.Language));
            ShowBudget(previous?.Counting != true);
            return;
        }

        layout = layout with { Cells = [.. columns.Select((c, i) => c.Column with { Cell = i })] };
        list.NodeReferenceData = layout;
        headings.Show(layout.Columns(headings.LineWidth), sort.Now);
        headings.IsVisible = kept.Count > 0;
        var filtersChanged = previous is { } before && (before.Search, before.Choices) != (search, choices);
        NativeLists.Show(list, [.. GroupFolds.Fold(WishColumns.Rows(kept, columns, by, sort.Now, L.Language), closedGroups, TextSearch.Clean(search).Length > 0)], filtersChanged); // R-316, R-610
    }

    /// <summary>R-2500: the filters and the columns are those of the list.</summary>
    private void ShowParts()
    {
        foreach (var node in (NodeBase?[])[searchInput, filtersButton, settingsButton, resetButton, list])
        {
            node?.IsVisible = !counting;
        }

        budget?.IsVisible = counting;
        (counting ? headings : budgetHeadings)?.IsVisible = false; // the other one when it has lines
        if (message is not null)
        {
            var x = counting ? 0f : messageX; // the tools of the list leave their room
            message.Size = new Vector2(message.X + message.Width - x, Bar);
            message.X = x;
        }
    }
}

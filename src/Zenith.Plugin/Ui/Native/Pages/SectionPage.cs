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
/// Spec R-273, R-276 to R-281, R-310: one collectible section. Toolbar (search, filters, reset), banner (count and
/// notices), then the list. The filters live in the section's filters window (R-311).
/// </summary>
internal sealed class SectionPage(CollectibleTab tab, NativeSources sources, Action<string, Func<SectionOptions>> openOptions, PreviewLinks preview, Action<WishLink> open, Action? toCards = null) : NativePage
{
    private const float SearchWidth = 320f;

    private RowLayout Layout => field ??= new RowLayout(
        Labels.HasNumber(tab.Kind),
        tab.Kind == CollectibleKind.Achievement,
        tab.Restorable,
        tab.TypeOf is not null, // R-641
        (row, on) => sources.Ui.ToggleWish(tab.WishSection(row.Id), row.Id, row.Status == RowStatus.Owned),
        DisplayRows.ShowsIcon(tab.Kind)) // R-301, R-295
    {
        Wish = hasState, // R-873
        OpenNow = tab.Kind == CollectibleKind.Vista ? row => sources.Vistas.Awaits(row.Id) is not null ? HoursState.Closed /* R-2490 */ : Vistas.StateOf(row.SourceList, DateTimeOffset.UtcNow, sources.Ui.Config.ScheduleNotice, sources.Ui.Seen()) : null, // R-1000, R-2131
        SectionHidden = ColumnChoices.HidesType(tab.Kind),
        SectionHeading = tab.Kind switch { CollectibleKind.Craft => Text.ColumnClass, CollectibleKind.Armour => Text.ColumnSlot, _ => Text.FacetType },
        PreviewIcon = PreviewLinks.Has(tab.Kind) ? row => PreviewLinks.IconOf(tab.Kind, row) : null, // R-356, R-364
        ShowPreview = preview.Show,
        HoverPreview = preview.Show, // R-1312: opened by the hover
        Chain = tab.Kind == CollectibleKind.Quest ? row => () => preview.Chain(row.Id) // R-565
            : InfoOf(tab.Kind) is not null ? row => () => preview.Details(PageOf(tab, row.Id)!) : null, // R-680, R-693
        KindActions = row => ItemMenus.KindActions(tab.Kind, row.Status, tab.InDutyFinder(row.Id), (!row.Expandable && tab.Sets.ContainsKey(row.Id)) || tab.Leads(row.Id) || RecipeOf(row) is not null), // R-360, R-575, R-644
        UnlockQuest = row => !row.Expandable && tab.Sets.TryGetValue(row.Id, out var set) ? () => open(new WishLink(Sections.Outfit, set, null)) // R-644
            : tab.UnlockQuestOf(row.Id) is { } quest ? () => QuestLinks.Show(sources, quest, open, preview) // R-612
            : RecipeOf(row) is { } recipe ? () => ShowRecipe(recipe) // R-792
            : tab.PlaceOf(row.Id) is { } place ? () => sources.ShowOnMap(place) : null, // R-699
        QuestLabel = tab.Kind == CollectibleKind.Barding ? row => RecipeOf(row) is null ? null : Text.RecipeShow // R-792
            : tab.Kind == CollectibleKind.Armour ? row => !row.Expandable && tab.Sets.ContainsKey(row.Id) ? Text.MenuShowSet : null // R-644, R-664
            : Duties.IsDuty(tab.Kind) || tab.Kind is CollectibleKind.Fate or CollectibleKind.Fish or CollectibleKind.Vista or CollectibleKind.Leve or CollectibleKind.BlueMagic or CollectibleKind.Beast or CollectibleKind.TripleTriadCard or CollectibleKind.Monster or CollectibleKind.Npc || Standings.IsRanked(tab.Kind) || Areas.Kinds.Contains(tab.Kind) ? row => tab.QuestLabelOf(row.Id) : null, // R-612, R-613, R-699
        Ornament = tab.Kind == CollectibleKind.FashionAccessory ? row => ItemMenus.CanEquip(row.Status, sources.OrnamentOwned(row.Id)) ? row.Id : 0 : null, // R-337, R-353
        Action = tab.Kind == CollectibleKind.BlueMagic ? row => sources.SpellAction(row.Id) : null, // R-355
        NumberWidth = DisplayRows.EstimateWidth(DisplayRows.WidestNumber(tab.Kind)), // R-371
        Toggle = row => // R-568, R-670
        {
            if (row.IsHeader)
            {
                GroupFolds.Switch(openGroups, row); // R-568
            }
            else
            {
                ShowStages(row.Id); // R-670
                return;
            }

            foldVersion++;
        },
    };

    /// <summary>R-792.</summary>
    private InfoTarget? RecipeOf(ItemRow row) => tab.Kind == CollectibleKind.Barding && !row.IsHeader ? sources.RecipeFor(tab.ItemOf(row.Id)) : null;

    /// <summary>R-792: the recipe in its tab, with its page.</summary>
    private void ShowRecipe(InfoTarget recipe)
    {
        if (sources.TabOf(recipe) is { } link)
        {
            open(link);
        }

        preview.Details(recipe);
    }

    /// <summary>R-680, R-693: the page of a line, null for nothing.</summary>
    internal static InfoTarget? PageOf(CollectibleTab tab, uint id)
        => InfoOf(tab.Kind) is { } info ? new InfoTarget(info, info == InfoKind.Fish ? tab.ItemOf(id) : id, tab.KindOf(id) /* R-1571 */) : null;

    /// <summary>R-680, R-694 to R-697: what a click on a line shows; null for nothing.</summary>
    private static InfoKind? InfoOf(CollectibleKind kind) => kind switch
    {
        CollectibleKind.Voyage => InfoKind.Voyage, // R-1331
        CollectibleKind.AetherCurrent => InfoKind.AetherCurrent, // R-1406
        CollectibleKind.HuntingLog => InfoKind.HuntingLog, // R-1417
        CollectibleKind.Job => InfoKind.Job, // R-1564
        _ when Standings.IsRanked(kind) => InfoKind.Standing, // R-1543
        CollectibleKind.Event => InfoKind.Event, // R-1333
        CollectibleKind.Fate => InfoKind.Fate,
        CollectibleKind.Craft => InfoKind.Recipe,
        CollectibleKind.Leve => InfoKind.Leve, // R-700
        CollectibleKind.Fish => InfoKind.Fish, // R-730
        CollectibleKind.Monster => InfoKind.Monster, // R-763
        CollectibleKind.Npc => InfoKind.Merchant, // R-1102
        _ when Areas.Kinds.Contains(kind) => InfoKind.Area, // R-1182
        CollectibleKind.BlueMagic or CollectibleKind.Beast or CollectibleKind.Achievement or CollectibleKind.Title or CollectibleKind.Vista or CollectibleKind.Orchestrion or CollectibleKind.Emote
            or CollectibleKind.Hairstyle or CollectibleKind.Facewear or CollectibleKind.FashionAccessory or CollectibleKind.Barding or CollectibleKind.Minion or CollectibleKind.PortraitFrame or CollectibleKind.Mount or CollectibleKind.TripleTriadCard => InfoKind.Sources, // R-706, R-1300
        CollectibleKind.Weapon or CollectibleKind.Tool or CollectibleKind.Armour => InfoKind.Item,
        _ when MiscItems.Kinds.Contains(kind) => InfoKind.Item, // R-694, R-722
        _ => Duties.IsDuty(kind) ? InfoKind.Duty : null,
    };

    private readonly bool hasState = Fates.HasState(tab.Kind); // R-697
    private int shownMinute = -1;

    private bool followed => tab.Follows; // R-921

    private uint pendingStages; // R-513: shown at the next update, once the change of tab has closed the side windows

    /// <summary>R-670: the stages of the line that has this one.</summary>
    private void ShowStages(uint stage)
    {
        if (tab.Lines.FirstOrDefault(l => l.Stages.Contains(stage)) is { Stages.Count: > 1 } line) // R-672
        {
            preview.Stages(tab, line);
        }
    }

    private readonly HashSet<string> openGroups = new(StringComparer.Ordinal); // R-568, not saved
    private int foldVersion;
    private int shownFolds;
    private int shownSpoilers; // F92

    /// <summary>R-371: <see cref="Layout"/> with the number column measured once on the widest possible number.</summary>
    private RowLayout? measured;

    /// <summary>R-648: the layout without the columns the grouping repeats; the same object while nothing changes.</summary>
    private (RowLayout Whole, string Grouping, bool Relics, int Columns, bool Coloured, RowLayout Shown)? arranged;

    private IReadOnlyList<ListCell>? allCells; // R-900, R-911
    private IReadOnlyList<ListCell>? chosenCells; // R-914
    private int columnsVersion;

    private Dictionary<string, bool>? SavedColumns => sources.Ui.Config.Columns.GetValueOrDefault(tab.Section);

    /// <summary>R-911: every column but those of <see cref="RowLayout"/>.</summary>
    private IReadOnlyList<ListCell> AllCells
    {
        get
        {
            if (allCells is null)
            {
                var own = RowCells.Of(tab.Kind);
                var facts = new OptionalFacts(tab.FacetList, id => tab.ExpansionOf(id) is { } known ? sources.ExpansionName(known) : null, tab.PatchOf, tab.PropertiesOf, CultureInfo.CurrentCulture) { Stats = tab.Stats, StatsOf = tab.StatsOf }; // R-980
                allCells = [.. own, .. ColumnChoices.Optional(tab.Kind, own, facts, [.. tab.View.Entries.Select(e => e.Item.Id)], tab.TypeOf is null ? null : tab.TypeColumn)];
            }

            return allCells;
        }
    }

    private IReadOnlyList<ListCell>? sortCells;

    /// <summary>R-950: the columns that can sort now.</summary>
    private IReadOnlyList<ListCell> SortCells
        => tab.RelicsShown ? []
            : sortCells is { } known && sortFollowed == followed ? known
            : sortCells = RowSorts.Choices(AllCells, new SortColumns(tab.ExpansionOf, tab.TypeOf, Layout.SectionHeading, Layout.Points, Layout.Restoration), (sortFollowed = followed) && hasState);

    private bool sortFollowed;

    /// <summary>R-953: null when the saved column is not offered.</summary>
    private ListCell? SortCell => tab.SortColumn is { } id ? SortCells.FirstOrDefault(c => c.Column.Id == id) : null;

    private static readonly CollectibleSort[] BaseSorts = Enum.GetValues<CollectibleSort>();

    /// <summary>R-950: the common sorts, then the columns.</summary>
    private Choice SortChoice() => new(
        L.T(Text.SortBy),
        () => [.. BaseSorts.Select(tab.SortLabel), .. SortCells.Select(c => c.Column.Title(L.Language))],
        () => SortCell is { } by ? BaseSorts.Length + NativeToolbar.IndexOf(SortCells, by) : Math.Max(0, Array.IndexOf(BaseSorts, tab.Sort)),
        i =>
        {
            if (i < BaseSorts.Length)
            {
                tab.SortColumn = null;
                tab.Sort = BaseSorts[i];
            }
            else if (i - BaseSorts.Length < SortCells.Count)
            {
                tab.SortColumn = SortCells[i - BaseSorts.Length].Column.Id;
            }
        });

    private readonly LocalSort relicSort = new(); // R-1020

    /// <summary>R-1012: the numbers are the order of the game.</summary>
    private HeadingSort Sorting => tab.RelicsShown ? relicSort.Now : new(SortCell?.Column.Id ?? (tab.Sort switch { CollectibleSort.Order => nameof(Text.ColumnNumber), CollectibleSort.Name => nameof(Text.ColumnName), _ => nameof(CollectibleSort.Id) }), tab.Descending);

    /// <summary>R-1014.</summary>
    private bool Sorts(ListColumn column) => tab.RelicsShown || column.Kind is ListColumnKind.Name or ListColumnKind.Number || SortCells.Any(c => c.Column.Id == column.Id);

    /// <summary>R-1011.</summary>
    private void SortBy(ListColumn column)
    {
        if (tab.RelicsShown)
        {
            relicSort.Click(column);
            foldVersion++;
            return;
        }

        var next = HeadingSorts.Next(Sorting, column.Id, nameof(Text.ColumnNumber));
        tab.SortColumn = next.Column is nameof(Text.ColumnNumber) or nameof(Text.ColumnName) ? null : next.Column;
        tab.Sort = next.Column switch { nameof(Text.ColumnNumber) => CollectibleSort.Order, nameof(Text.ColumnName) => CollectibleSort.Name, _ => tab.Sort };
        tab.Descending = next.Descending;
    }

    private bool ColouredStates => hasState && !sources.Ui.Config.QuestStateText; // R-1172, R-1210

    private bool Shows(Text heading) => ColumnChoices.Shown(new ListColumn(ListColumnKind.Cell, heading, 0f), SavedColumns);

    /// <summary>R-910: the common columns, the tab's own, those of its relics.</summary>
    private IReadOnlyList<Toggle> ColumnToggles()
    {
        return
        [
            .. (Layout with { Status = hasState && !ColouredStates }).Wanted.Where(c => c.Kind != ListColumnKind.Name).Select(c => Of(c, L.T(c.Heading))),
            .. AllCells.Where(c => c.Column.Stat is null).Select(c => Of(c.Column, L.T(c.Column.Heading))),
            .. tab.Split ? RowCells.Relics(tab.Lines).Select(c => Of(c, L.F(Text.ColumnsRelic, L.T(c.Heading)))) : [],
        ];
        Toggle Of(ListColumn column, string label) => ColumnToggle(column, label);
    }

    private Toggle ColumnToggle(ListColumn column, string label)
        => new(label, () => ColumnChoices.Shown(column, SavedColumns), on => SetColumns(saved => ColumnChoices.Set(saved, column, on)));

    /// <summary>R-981.</summary>
    private IReadOnlyList<Toggle> StatToggles() => [.. AllCells.Where(c => c.Column.Stat is not null).Select(c => ColumnToggle(c.Column, c.Column.Title(L.Language)))];

    /// <summary>R-912, R-914: the list keeps its position.</summary>
    private void SetColumns(Action<Dictionary<string, bool>> change)
    {
        var saved = SavedColumns ?? [];
        change(saved);
        if (saved.Count == 0)
        {
            sources.Ui.Config.Columns.Remove(tab.Section);
        }
        else
        {
            sources.Ui.Config.Columns[tab.Section] = saved;
        }

        chosenCells = null;
        columnsVersion++;
        foldVersion++;
    }

    private ColumnHeadings? headings; // R-903

    private IReadOnlyList<ListCell> ChosenCells => chosenCells ??= ColumnChoices.Chosen(SavedColumns is null && !ColumnChoices.Preset(tab.Kind) ? RowCells.Of(tab.Kind) : AllCells, SavedColumns);

    private RowLayout Arranged()
    {
        var whole = measured ?? Layout;
        var chosen = CurrentGrouping;
        if (arranged is not { } known || !ReferenceEquals(known.Whole, whole) || known.Grouping != chosen || known.Relics != tab.RelicsShown || known.Columns != columnsVersion || known.Coloured != ColouredStates)
        {
            var columns = Groupings.Columns(chosen, tab.RelicsShown, tab.TypeColumn);
            known = (whole, chosen, tab.RelicsShown, columnsVersion, ColouredStates, whole with
            {
                Coloured = ColouredStates && followed, // R-1172
                Number = whole.Number && Shows(Text.ColumnNumber), // R-910
                Points = whole.Points && Shows(Text.ColumnPoints),
                Restoration = whole.Restoration && followed && ColumnChoices.Shown(RowLayout.FadedCopy, SavedColumns),
                Section = whole.Section && columns.Type && ColumnChoices.Shown(whole.SectionColumn, SavedColumns),
                Status = whole.Status && columns.State && followed && !ColouredStates && Shows(Text.ColumnStatus),
                Cells = tab.RelicsShown ? [.. RowCells.Relics(tab.Lines).Where(c => (c.Group is null || c.Group != chosen) && ColumnChoices.Shown(c, SavedColumns))]
                    : [.. RowCells.Columns(ChosenCells).Where(c => (c.Group is null || c.Group != chosen) && (followed || c.Heading != Text.ColumnProgress))], // R-903
            });
            arranged = known;
        }

        return known.Shown;
    }

    /// <summary>R-373: the preview of the first shown line, null when the tab has no preview.</summary>
    public (uint Icon, string Name)? PreviewStart { get; private set; }

    private static readonly byte[] AllLevels = [1, 2, 3, 4, 5];

    private string grouping = Groupings.None; // R-531, R-844, not saved

    private IReadOnlyList<string> GroupingChoices => Groupings.For(tab.FacetList, tab.RelicsShown, followed);

    private string CurrentGrouping => GroupingChoices.Contains(grouping) ? grouping : Groupings.None;
    private IReadOnlySet<byte> levels = new HashSet<byte>(); // R-342, not saved
    private int localVersion;

    private string search = string.Empty;
    private IReadOnlySet<uint> only = new HashSet<uint>(); // R-1040: the element a link leads to, empty for an ordinary search

    private void Search(string text)
    {
        if (text != search)
        {
            search = text;
            Unpin();
        }
    }

    private void Unpin()
    {
        if (only.Count > 0)
        {
            only = new HashSet<uint>();
            localVersion++;
        }
    }

    private ExpansionChoice expansion = ExpansionChoice.Any;
    private IReadOnlyList<ExpansionChoice> expansionChoices = [ExpansionChoice.Any];

    private TextInputNode? searchInput;
    private CircleButtonNode? filtersButton;
    private CircleButtonNode? resetButton; // R-973
    private ProgressBanner? banner;
    private ListNode<ItemRow, ItemRowNode>? list;
    private FooterLine? footer; // R-970
    private WarningPanel? warning;
    private CollectibleView? shownView;
    private (string Search, int Filters, OwnershipFilter Ownership, ExpansionChoice Expansion, int Wishes, bool? Loaded, bool Coloured, int Notes)? shownFilters;

    private TabBarNode? categories; // R-512
    private IReadOnlyList<uint> onPage = []; // R-1790

    private string CategoryLabel(bool relics)
        => L.T(relics ? Text.WeaponRelics : tab.Kind switch { CollectibleKind.Tool => Text.ToolSimple, CollectibleKind.Armour => Text.ArmourSimple, _ => Text.WeaponSimple });

    protected override void Build(ResNode root, Vector2 size)
    {
        searchInput = new TextInputNode
        {
            Size = new Vector2(SearchWidth, Bar),
            PlaceholderString = L.T(Text.Search),
            OnInputReceived = text => Search(text.ExtractText()),
        };
        searchInput.AttachNode(root);
        if (search.Length > 0)
        {
            searchInput.SetValueSilent(search);
        }

        var x = SearchWidth + Gap;
        filtersButton = NativeToolbar.FiltersButton(root, x, () => openOptions(CollectionAddon.FiltersOf(tab.Section, followed), () => MakeOptions() with { Reset = ResetFilters })); // R-382
        x += Bar + Gap;
        NativeToolbar.SettingsButton(root, x, () => openOptions(CollectionAddon.SettingsOf(tab.Section, !sources.Ui.Config.TrackingOff), MakeSettings)); // R-910
        x += Bar + Gap;
        resetButton = NativeToolbar.ResetButton(root, x, ResetFilters); // R-973

        if (toCards is not null) // R-1727
        {
            x += Bar + Gap;
            var cards = new CircleButtonNode { Position = new Vector2(x, 0f), Size = new Vector2(Bar, Bar), Icon = CircleButtonIcon.PinPaper, TextTooltip = L.T(Text.ViewCards), OnClick = toCards };
            cards.AttachNode(root);
        }

        if (sources.Missing.Handles(tab.Kind)) // F189
        {
            x += Bar + Gap;
            WishMenu.Button(root, new Vector2(x, 0f), Bar, sources, () => sources.Missing.Of(tab.Kind, onPage));
        }

        banner = new ProgressBanner(root, new Vector2(0f, Bar + 2f), size.X, x + Bar + Gap, followed && !sources.Ui.Config.HideTabBars); // R-365, R-379, R-431, R-432, R-697

        NativeSeparator.Below(root, banner.Bottom, size.X); // R-377
        var y = banner.Bottom + 8f;
        if (tab.Split) // R-512: the two categories, in the content area, right above the list
        {
            categories = new TabBarNode { Position = new Vector2(0f, y), Size = new Vector2(size.X, Bar) };
            categories.AttachNode(root);
            categories.AddTab(CategoryLabel(false), () => tab.RelicsShown = false);
            categories.AddTab(CategoryLabel(true), () => tab.RelicsShown = true);
            categories.SelectTab(CategoryLabel(tab.RelicsShown));
            y += Bar + Gap;
        }

        headings = new ColumnHeadings(root, new Vector2(0f, y), size.X) { OnSort = SortBy, Sorts = Sorts }; // R-1011
        y += ColumnHeadings.Height;
        var bottom = size.Y - FooterLine.Height; // R-972
        footer = new FooterLine(root, new Vector2(0f, bottom), size.X);
        list = new ListNode<ItemRow, ItemRowNode>
        {
            Position = new Vector2(0f, y),
            Size = new Vector2(size.X, bottom - y),
            EnableSelection = false,
            AutoResetScroll = false, // R-316: only when the filters change
            NodeReferenceData = Layout,
        };
        list.AttachNode(root);
        warning = new WarningPanel(root, list.Position, list.Size, tab.Kind switch // R-393
        {
            CollectibleKind.Achievement => (L.T(Text.NativeOpenAchievements), ItemMenu.GameWindows.OpenAchievements),
            CollectibleKind.Title => (L.T(Text.NativeOpenTitles), ItemMenu.GameWindows.OpenTitles),
            CollectibleKind.PortraitFrame => (L.T(Text.NativeOpenPortraits), ItemMenu.GameWindows.OpenPortraitEditor),
            _ => null,
        });
    }

    protected override void ReleaseNodes()
    {
        categories = null;
        searchInput = null;
        filtersButton = null;
        resetButton = null;
        banner = null;
        list = null;
        footer = null;
        warning = null;
        headings = null;
        measured = null;
        arranged = null;
        shownView = null;
        shownFilters = null;
    }

    /// <summary>R-311: state and expansion, then what every collectible section has.</summary>
    private SectionOptions MakeOptions() => SectionOptions.Of(tab,
    [
        .. followed ? (Choice[])[new Choice(L.T(Text.FilterState), () => [.. tab.StateChoices.Select(tab.StateLabel)], // R-541, R-542
            () => NativeToolbar.IndexOf(tab.StateChoices, tab.Ownership), i => tab.Ownership = tab.StateChoices[i])] : [], // R-697
        new Choice(L.T(Text.NativeExpansion), () => [.. expansionChoices.Select(ExpansionLabel)],
            () => NativeToolbar.IndexOf(expansionChoices, expansion), i => expansion = expansionChoices[i]),
        .. tab.FacetList.Where(f => !f.GroupOnly && !f.YesNo).Select(FacetChoice), // R-474
        new Choice(L.T(Text.NativeGrouping), () => [.. GroupingChoices.Select(g => Groupings.Name(g, tab.RelicsShown, tab.FacetList, L.Language))],
            () => NativeToolbar.IndexOf(GroupingChoices, CurrentGrouping), i =>
            {
                grouping = GroupingChoices[i]; // R-531
                localVersion++;
            }),
    ],
    SortChoice(),
    tab.Kind == CollectibleKind.TripleTriadCard
        ? [.. AllLevels.Select(level => new Toggle(new string('★', level), () => LevelChoices.Shown(levels, level), on =>
        {
            levels = LevelChoices.Toggle(levels, level, on, AllLevels); // R-342
            localVersion++;
        }))]
        : [],
    L.T(Text.NativeLevels)) with
    {
        Properties = [.. tab.FacetList.Where(f => f.YesNo).Select(f => new PropertyChoice(
            L.T(f.Label), () => ItemFilters.ChoiceOf(tab.ChosenFacets.GetValueOrDefault(f.Id)), c => tab.ChooseFacet(f.Id, ItemFilters.KeyOf(c))))], // R-885
    };

    /// <summary>R-910: the columns, in a window of their own.</summary>
    private SectionOptions MakeSettings() => SectionOptions.Plain(tab.Title, []) with
    {
        FiltersOnly = false, // R-913: by categories
        Caption = L.T(Text.NativeSettings),
        Columns = ColumnToggles(),
        Stats = StatToggles(),
        Tracking = hasState && !sources.Ui.Config.TrackingOff ? [sources.Ui.TrackingToggle(tab.Section, L.T(Text.TrackingHere))] : [], // R-924
        DefaultColumns = () => SetColumns(saved => saved.Clear()),
    };

    private string ExpansionLabel(ExpansionChoice choice) => choice.All ? L.T(Text.AllExpansions) : sources.ExpansionName(choice.Expansion);

    /// <summary>R-474: "all", then the options of the facet.</summary>
    private Choice FacetChoice(Facet facet)
    {
        IReadOnlyList<string> labels = [L.T(Text.FacetAll), .. facet.Options.Select(o => o.Label)];
        return new Choice(
            L.T(facet.Label),
            () => labels,
            () => tab.ChosenFacets.TryGetValue(facet.Id, out var key) ? facet.Options.ToList().FindIndex(o => o.Key == key) + 1 : 0,
            i => tab.ChooseFacet(facet.Id, i <= 0 ? null : facet.Options[i - 1].Key));
    }

    /// <summary>R-307, R-1040: shows one item, whatever its state and expansion.</summary>
    public void Open(WishLink link)
    {
        search = link.Search ?? string.Empty;
        searchInput?.SetValueSilent(search);
        tab.Ownership = OwnershipFilter.All;
        only = link.Among(tab.View.Entries.Select(e => (e.Item.Id, tab.NameOf(e.Item))));
        localVersion++;
        tab.RevealSources(only); // R-612
        expansion = ExpansionChoice.Any;
        foreach (var facet in tab.FacetList)
        {
            tab.ChooseFacet(facet.Id, null);
        }

        // R-513: the item's category, then the stages of a relic.
        pendingStages = 0;
        if (tab.Split && tab.View.Entries.FirstOrDefault(e => only.Contains(e.Item.Id)) is { } entry)
        {
            tab.RelicsShown = tab.IsRelic(entry.Item.Id);
            categories?.SelectTab(CategoryLabel(tab.RelicsShown));
            pendingStages = tab.RelicsShown && !link.KeepsDetails ? entry.Item.Id : 0;
        }
    }

    /// <summary>R-278: search, status, sources (shared) and expansion (native) back to their defaults.</summary>
    private void ResetFilters()
    {
        tab.ResetFilters();
        Unpin();
        search = string.Empty;
        searchInput?.SetValueSilent(string.Empty);
        expansion = ExpansionChoice.Any;
        levels = new HashSet<byte>();
        localVersion++;
    }

    public override void Refresh()
    {
        if (filtersButton is null || banner is null || list is null)
        {
            return;
        }

        NativeLists.Guard(list); // R-316
        banner.Sync(); // R-388
        footer?.Sync(); // R-963
        if (tab.Kind == CollectibleKind.Vista && EorzeaClock.Minute(DateTimeOffset.UtcNow) is var minute && minute != shownMinute) // R-1001
        {
            shownMinute = minute;
            foreach (var line in list.OptionNodes)
            {
                line.TintHours();
            }
        }

        if (pendingStages != 0)
        {
            ShowStages(pendingStages);
            pendingStages = 0;
        }

        var view = tab.ShownView; // R-512
        if (!ReferenceEquals(view, shownView))
        {
            expansionChoices = DisplayRows.ExpansionChoices(view, tab.ExpansionOf);
            expansion = DisplayRows.Normalize(expansion, expansionChoices); // R-277
        }

        var listLoaded = sources.Ui.SimulateUnread && tab.ListLoaded is not null ? false : tab.ListLoaded; // R-375
        var filters = (search, tab.FilterVersion + (localVersion << 16), tab.Ownership, expansion, sources.Ui.WishlistVersion, listLoaded, ColouredStates, HashCode.Combine(tab.NoteVersion?.Invoke() ?? 0, sources.Ui.NamesFor(search).Version)); // R-1364, R-1367: what a line tells of the other tabs
        if (ReferenceEquals(view, shownView) && filters == shownFilters && foldVersion == shownFolds && shownSpoilers == sources.Spoilers.Version)
        {
            return;
        }

        shownFolds = foldVersion;
        shownSpoilers = sources.Spoilers.Version;
        var filtersChanged = shownFilters is not { } old
                             || (old.Search, old.Filters, old.Ownership, old.Expansion) != (search, filters.Item2, tab.Ownership, expansion);
        var wishlist = sources.Ui.CurrentWishlist;
        var options = new ItemRowOptions(
            tab.ExpansionOf, expansion, Layout.Number, Layout.Points, Layout.Restoration,
            wishlist is null || !hasState ? null : id => sources.Ui.IsWished(tab.WishSection(id), id), // R-280, R-644, R-697, R-921
            tab.RestorationDetail,
            tab.ItemOf, // R-302
            tab.NameOf, // R-295
            levels, // R-342
            tab.FacetsActive || tab.Listed is not null || only.Count > 0
                ? id => (only.Count == 0 || only.Contains(id)) && tab.Listed?.Invoke(id) != false && (!tab.FacetsActive || Facets.Matches(tab.FacetList, tab.ChosenFacets, id)) // R-582
                : null) { Extra = tab.Extra, Holds = tab.Holds, Gone = tab.Gone, TypeOf = tab.TypeOf, Cells = tab.RelicsShown ? [] : ChosenCells, CategoryName = Labels.Category, LabelOf = Labels.OfSource, SortBy = SortCell, SortDescending = tab.Descending }; // R-950, R-474, F53, R-641, R-900
        var rows = DisplayRows.Items(view, tab.Query(only.Count > 0 ? string.Empty : search), Labels.Describe, L.Language, options);
        var kept = rows; // R-961
        if (tab.RelicsShown)
        {
            var stageExpansions = view.Entries.ToDictionary(e => e.Item.Id, e => tab.ExpansionOf(e.Item)); // R-550
            rows = RelicRows.Build(view, tab.Lines, rows, Labels.Category, L.Language, CurrentGrouping, tab.Ownership,
                id => stageExpansions.GetValueOrDefault(id), sources.ExpansionName); // R-505, R-534
            rows = followed ? rows : Tracking.WithoutCounts(rows); // R-921
        }
        else
        {
            var ungrouped = rows;
            rows = Grouped(rows, view);
            rows = Sorting is { Descending: false, Column: nameof(Text.ColumnNumber) or nameof(CollectibleSort.Id) } ? rows : RowOrder.Sections(rows, r => r.IsHeader, ungrouped, r => r.Id); // R-1024
        }

        rows = sources.Spoilers.Lines(tab, rows, search.Length > 0, tab.RelicsShown); // R-933
        var listed = rows; // before the folds
        onPage = [.. listed.Where(r => !r.IsHeader && !r.Masked).Select(r => r.Id).Distinct()];

        if (tab.Kind == CollectibleKind.Quest)
        {
            var whole = DisplayRows.Items(view, new CollectibleQuery(), Labels.Describe, L.Language, new ItemRowOptions(Facets: tab.Listed));
            var states = GroupFolds.States(Grouped(whole, view), tab.Counted); // R-584
            rows = GroupFolds.Apply(rows, openGroups, search.Length > 0, view.Known && tab.Ownership == OwnershipFilter.All, tab.Counted, states); // R-568
        }

        if (Layout.Number && measured is null)
        {
            var width = MathF.Max(Layout.NumberWidth, banner.Measure(DisplayRows.WidestNumber(tab.Kind)) + 6f); // R-371
            measured = Layout with { NumberWidth = width };
        }

        var arrangement = Arranged(); // R-648
        list.NodeReferenceData = arrangement;
        headings?.Show(arrangement.Columns(headings.LineWidth), Sorting); // R-902, R-1012
        rows = tab.RelicsShown ? RowOrder.Items(rows, arrangement.Wanted, relicSort.Now) : rows; // R-1020

        PreviewStart = PreviewLinks.Has(tab.Kind) && rows.FirstOrDefault(r => !r.IsHeader && !r.Masked) is { } first
            ? (PreviewLinks.IconOf(tab.Kind, first), first.Name)
            : null; // R-373

        NativeLists.Show(list, [.. rows], filtersChanged);

        var count = tab.Count(view); // R-564
        var notices = followed ? DisplayRows.Notices(view, listLoaded, L.Language, tab.ListWarning) : []; // R-281, R-921
        var warnings = DisplayRows.Warnings(notices);
        WarningPanel.Apply(warning, list, warnings); // R-390
        if (headings is not null)
        {
            headings.IsVisible = warnings.Count == 0; // R-903
        }

        var filtering = FilterChoices.Active(tab.Ownership == OwnershipFilter.All, expansion, tab.IncludedCategories.Count, tab.ExclusionChanges) || levels.Count > 0 || tab.FacetsActive;
        static HashSet<uint> IdsOf(IReadOnlyList<ItemRow> lines) => lines.Where(r => !r.IsHeader).Select(r => r.Id).ToHashSet();
        var narrowed = filtering || TextSearch.Clean(search).Length > 0;
        NativeToolbar.Enable(resetButton, narrowed); // R-973
        var share = followed && narrowed ? DisplayRows.Share(view, tab.Counted, tab.ItemsOf(IdsOf(listed), IdsOf(kept)), CultureInfo.CurrentCulture) : null; // R-960
        banner.Show(
            followed && (count.Total > 0 || view.Total == 0) /* R-1783 */ ? DisplayRows.Progress(count.Owned, count.Total, view.Known, CultureInfo.CurrentCulture) with { Filter = share }
                : new BannerProgress(0f, rows.Where(r => !r.IsHeader).DistinctBy(r => r.Id).Count().ToString("N0", CultureInfo.CurrentCulture)), // R-697
            DisplayRows.HeaderNotices(notices)); // R-276, R-310, R-365, R-390
        footer?.Show(DisplayRows.Footer(share ?? (narrowed ? DisplayRows.Listed(IdsOf(kept).Count, CultureInfo.CurrentCulture) : null), view.Effects, L.Language)); // R-961, R-970, R-1114
        filtersButton.Icon = filtering ? CircleButtonIcon.ActiveFilter : CircleButtonIcon.Filter;
        shownView = view;
        shownFilters = filters;
    }

    private IReadOnlyList<ItemRow> Grouped(IReadOnlyList<ItemRow> rows, CollectibleView view)
    {
        if (CurrentGrouping == Groupings.State)
        {
            return Groupings.RowsByState(rows, L.Language); // R-533
        }

        if (tab.FacetList.FirstOrDefault(f => f.Id == CurrentGrouping) is { } facet)
        {
            return Groupings.Rows(rows, facet, L.Language); // R-532
        }

        if (CurrentGrouping == Groupings.Expansion)
        {
            var expansionOf = view.Entries.ToDictionary(e => e.Item.Id, e => tab.ExpansionOf(e.Item));
            return DisplayRows.GroupByExpansion(rows, r => expansionOf.GetValueOrDefault(r.Id), sources.ExpansionName); // R-341
        }

        return rows;
    }
}

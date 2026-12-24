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

/// <summary>Spec F39, R-405, R-406, R-410: what to do with the items held in the inventory, saddlebags and retainers.</summary>
internal sealed class AdvicePage(NativeSources sources, Action<string, Func<SectionOptions>> openOptions, Action<WishLink> open) : NativePage
{
    private const float SearchWidth = 320f;

    private static readonly AdviceKind[] Kinds = Enum.GetValues<AdviceKind>();
    private static readonly AdviceSource[] Places = Enum.GetValues<AdviceSource>();

    private string search = string.Empty;
    private AdviceFilter filter = AdviceFilter.None; // R-442, not saved
    private TextInputNode? searchInput;
    private TextNode? notices;
    private ListNode<ItemRow, ItemRowNode>? list;
    private ColumnHeadings? headings; // R-903
    private readonly LocalSort sort = new(); // R-1020
    private RowLayout? layout;
    private (IReadOnlyList<Advice> Advice, string? Unread, string Search, AdviceFilter Filter, int Folds, int Sort, int Names)? shown;
    private readonly HashSet<string> closedGroups = new(StringComparer.Ordinal); // R-610, not saved
    private int folds;

    private void Fold(ItemRow header)
    {
        GroupFolds.Switch(closedGroups, header);
        folds++;
    }

    private IReadOnlyList<AdviceCategory> Categories() => AdviceFilter.Categories(sources.Advice?.Current ?? [], filter.Category);

    private static string CategoryLabel(AdviceCategory category) => category.Kind is { } kind ? Labels.Of(kind) : L.T(Text.AdviceOutfitPieces);

    private static string PlaceLabel(AdviceSource source)
    {
        var label = L.T(AdviceRows.Label(source));
        return label.Length == 0 ? label : char.ToUpper(label[0], CultureInfo.CurrentCulture) + label[1..];
    }

    /// <summary>R-442: recommendation, category, location, progress.</summary>
    private SectionOptions MakeOptions() => SectionOptions.Plain(L.T(Text.TabAdvice),
    [
        new Choice(L.T(Text.AdviceFilterKind), () => [L.T(Text.AdviceAll), .. Kinds.Select(k => L.T(AdviceRows.Title(k)))],
            () => filter.Kind is { } kind ? 1 + Array.IndexOf(Kinds, kind) : 0, i => filter = filter with { Kind = i <= 0 ? null : Kinds[i - 1] }),
        new Choice(L.T(Text.AdviceFilterCategory), () => [L.T(Text.AdviceAll), .. Categories().Select(CategoryLabel)],
            () => filter.Category is { } category ? 1 + NativeToolbar.IndexOf(Categories(), category) : 0,
            i =>
            {
                var categories = Categories();
                filter = filter with { Category = i <= 0 || i > categories.Count ? null : categories[i - 1] };
            }),
        new Choice(L.T(Text.AdviceFilterLocation), () => [L.T(Text.AdviceAllLocations), .. Places.Select(PlaceLabel)],
            () => filter.Location is { } place ? 1 + Array.IndexOf(Places, place) : 0, i => filter = filter with { Location = i <= 0 ? null : Places[i - 1] }),
        new Choice(L.T(Text.AdviceFilterProgress), () => [L.T(Text.AdviceAll), L.T(Text.AdviceAdvancesOnly)],
            () => filter.AdvancesOnly ? 1 : 0, i => filter = filter with { AdvancesOnly = i == 1 }),
    ]) with { Reset = Reset };

    /// <summary>R-551: what is examined (R-407 to R-409).</summary>
    private SectionOptions MakeSettings()
    {
        var config = sources.Ui.Config;
        return SectionOptions.Plain(L.T(Text.TabAdvice), []) with
        {
            TogglesTitle = L.T(Text.AdviceSources),
            Toggles =
            [
                .. Places.Select(place => new Toggle(PlaceLabel(place), () => config.Examines(place), on => config.SetExamined(place, on))),
                new Toggle(L.T(Text.AdviceRetainerGear), () => !config.AdviceSkipRetainerGear, on => config.AdviceSkipRetainerGear = !on), // R-409, R-445
                new Toggle(L.T(Text.AdviceGearsetItems), () => !config.AdviceSkipGearsets, on => config.AdviceSkipGearsets = !on), // R-408, R-445
            ],
        };
    }

    private void Reset()
    {
        search = string.Empty;
        searchInput?.SetValueSilent(string.Empty);
        filter = AdviceFilter.None;
    }

    private CircleButtonNode? resetButton; // R-973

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
        NativeToolbar.FiltersButton(root, x, () => openOptions(CollectionAddon.AdviceId, MakeOptions)); // R-442
        x += Bar + Gap;
        NativeToolbar.SettingsButton(root, x, () => openOptions(CollectionAddon.AdviceSettingsId, MakeSettings)); // R-551
        x += Bar + Gap;
        resetButton = NativeToolbar.ResetButton(root, x, Reset); // R-973
        x += Bar + Gap;
        notices = AddText(root, new Vector2(x, 0f), new Vector2(Math.Max(40f, size.X - x), Bar), color: Labels.Grey); // R-411: one line
        NativeSeparator.Below(root, Bar + 2f, size.X); // R-377
        var y = Bar + Gap + 4f;
        layout = new RowLayout(false, false, false, false, (_, _) => { }) { Status = false, Toggle = Fold, Cells = RowCells.Advice, Chain = row => row.Quest == 0 ? null : () => open(new WishLink(nameof(CollectibleKind.Quest), 0, row.Name) { Item = row.Quest }) };
        headings = sort.Headings(root, new Vector2(0f, y), size.X);
        y += ColumnHeadings.Height;
        list = new ListNode<ItemRow, ItemRowNode>
        {
            Position = new Vector2(0f, y),
            Size = new Vector2(size.X, size.Y - y),
            EnableSelection = false,
            ShowPlaceholderString = false,
            AutoResetScroll = false, // R-316
            NodeReferenceData = layout,
        };
        list.AttachNode(root);
    }

    protected override void ReleaseNodes()
    {
        searchInput = null;
        resetButton = null;
        notices = null;
        list = null;
        headings = null;
        shown = null;
    }

    public override void Refresh()
    {
        if (notices is null || list is null || headings is null || layout is null || sources.Advice is not { } advice)
        {
            return;
        }

        NativeLists.Guard(list); // R-316
        NativeToolbar.Enable(resetButton, filter != AdviceFilter.None || TextSearch.Clean(search).Length > 0); // R-973
        var current = advice.Current;
        var unread = string.Join(", ", advice.Included.Select(Advisor.OwnershipOf).OfType<OwnershipSource>() // R-406: only examined sources
            .Where(advice.Unread.Contains).Order().Select(Labels.Of));
        var key = (current, string.IsNullOrEmpty(unread) ? null : unread, search, filter, folds, sort.Version, sources.Ui.NamesFor(search).Version);
        if (shown is { } before && ReferenceEquals(before.Advice, current) && before.Unread == key.Item2 && before.Search == search && before.Filter == filter && before.Folds == folds && before.Sort == sort.Version && before.Names == key.Item7)
        {
            return;
        }

        var searchChanged = shown is { } previous && (previous.Search != search || previous.Filter != filter);
        shown = key;
        string KindTitle(CollectibleKind kind) => Labels.Of(kind);
        var rows = AdviceRows.Rows(current, sources.ItemName, sources.ItemIcon, KindTitle, L.Language, search, filter, sources.Ui.NamesFor(search));
        (notices.String, notices.TextColor) = !advice.Known ? (L.T(Text.WishlistNoCharacter), Labels.Grey)
            : key.Item2 is { } names ? (L.F(Text.AdviceNotRead, names), Labels.Yellow) // R-406
            : current.Count == 0 ? (L.T(Text.AdviceEmpty), Labels.Grey)
            : rows.Count == 0 && filter != AdviceFilter.None ? (L.T(Text.AdviceNoMatch), Labels.Grey) // R-444
            : (string.Empty, Labels.Grey);
        notices.TextTooltip = notices.String;
        headings.Show(layout.Columns(headings.LineWidth), sort.Now);
        headings.IsVisible = rows.Count > 0;
        NativeLists.Show(list, [.. GroupFolds.Fold(RowOrder.Items(rows, layout.Wanted, sort.Now), closedGroups, search.Trim().Length > 0)], searchChanged); // R-610
    }
}

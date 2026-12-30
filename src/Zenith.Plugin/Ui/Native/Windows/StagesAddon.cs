using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Layout;

namespace Zenith.Ui.Native;

/// <summary>Spec R-670, R-671: every stage of a relic weapon, tool or armour piece, in a window of its own.</summary>
internal sealed unsafe class StagesAddon(NativeSources sources, Action<WishLink> open, Action<InfoTarget> details, Navigation navigation) : NativeAddon
{
    private const float Chrome = 72f; // the window's border and title

    private ListNode<ItemRow, ItemRowNode>? list;
    private RowLayout? layout;
    private ColumnHeadings? headings; // R-903
    private BackButton? back; // R-1141
    private (CollectibleTab Tab, RelicLine Line)? target;
    private (CollectibleTab Tab, RelicLine Line, CollectibleView View, int Wishes, int Tracking, int Spoilers, int Sort)? shown;
    private readonly LocalSort sort = new(); // R-1020

    /// <summary>Room for the title and the longest relic.</summary>
    public static Vector2 SizeFor(IReadOnlyList<CollectibleTab> tabs)
        => new(560f, ((tabs.SelectMany(t => t.Lines).Select(l => l.Stages.Count).DefaultIfEmpty(1).Max() + 1) * ItemRowNode.ItemHeight) + ColumnHeadings.Height + Chrome);

    /// <summary>Where to put the window at its next update (screen position), once.</summary>
    public Vector2? Dock { get; set; }

    public void Show(CollectibleTab tab, RelicLine line)
    {
        if (target?.Tab != tab)
        {
            layout = null;
        }

        target = (tab, line);
    }

    public Vector2? Place => IsOpen ? RootNode.ScreenPosition : null; // R-1692

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        back = BackButton.In(this, WindowNode, Size.X, navigation);
        var top = new ResNode { Position = ContentStartPosition, Size = new Vector2(ContentSize.X, ColumnHeadings.Height) };
        top.AttachNode(this);
        headings = sort.Headings(top, Vector2.Zero, ContentSize.X);
        list = new ListNode<ItemRow, ItemRowNode>
        {
            Position = ContentStartPosition + new Vector2(0f, ColumnHeadings.Height),
            Size = ContentSize - new Vector2(0f, ColumnHeadings.Height),
            EnableSelection = false,
            ShowPlaceholderString = false,
            AutoResetScroll = false,
        };
        list.AttachNode(this);
        shown = null;
        Refresh();
    }

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        if (Dock is { } dock)
        {
            Dock = null;
            SetWindowPosition(dock);
        }

        Refresh();
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        SheetHover.Forget();
        base.OnFinalize(addon);
        list = null;
        back = null;
        headings = null;
        shown = null;
    }

    private RowLayout LayoutOf(CollectibleTab tab) => new(
        false, false, false, false,
        (row, on) => sources.Ui.ToggleWish(tab.WishSection(row.Id), row.Id, row.Status == RowStatus.Owned))
    {
        Status = tab.Follows, // R-921
        Cells = RowCells.Stage, // R-900
        Chain = row => tab.ItemOf(row.Id) is not 0 and var item ? () => details(new InfoTarget(InfoKind.Item, item, tab.Kind)) : null, // R-1082
        KindActions = row => ItemMenus.KindActions(tab.Kind, row.Status, true, tab.Sets.ContainsKey(row.Id)), // R-644
        UnlockQuest = row => tab.Sets.TryGetValue(row.Id, out var set) ? () => open(new WishLink(Sections.Outfit, set, null)) : null,
        QuestLabel = tab.Kind == CollectibleKind.Armour ? row => tab.Sets.ContainsKey(row.Id) ? Text.MenuShowSet : null : null,
    };

    /// <summary>Only when the relic, what the character has or the wishes changed.</summary>
    private void Refresh()
    {
        if (list is null || target is not { } now)
        {
            return;
        }

        NativeLists.Guard(list); // R-316
        back?.Refresh();
        var (tab, line) = now;
        var key = (tab, line, tab.View, sources.Ui.WishlistVersion, sources.Ui.TrackingVersion, sources.Spoilers.Version, sort.Version);
        if (shown == key)
        {
            return;
        }

        var another = shown?.Line != line;
        if (shown?.Tracking != key.TrackingVersion)
        {
            layout = null;
        }

        shown = key;
        list.NodeReferenceData = layout ??= LayoutOf(tab);
        headings?.Show(layout.Columns(headings.LineWidth), sort.Now);
        var view = CollectibleViewBuilder.Restrict(tab.View, line.Stages.Contains);
        var rows = DisplayRows.Items(view, CollectibleQuery.Neutral, Labels.Describe, L.Language, new ItemRowOptions(
            IsWished: sources.Ui.CurrentWishlist is null ? null : id => sources.Ui.IsWished(tab.WishSection(id), id),
            ItemOf: tab.ItemOf,
            NameOf: tab.NameOf));
        var stages = RelicRows.Stages(view, line, rows, Labels.Category(line.Series), L.Language);
        var lines = sources.Spoilers.Lines(tab, tab.Follows ? stages : Tracking.WithoutCounts(stages), false);
        NativeLists.Show(list, [.. RowOrder.Items(lines, layout.Wanted, sort.Now)], another);
    }
}

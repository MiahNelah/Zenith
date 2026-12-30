using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Search;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace Zenith.Ui.Native;

/// <summary>Spec F241: what is found in every tab, by name then by origin. The search itself runs on another thread.</summary>
internal sealed class SearchPage(NativeSources sources, Action<WishLink> open, PreviewLinks preview) : NativePage
{
    private const long Pause = 150; // after the last key

    private readonly HashSet<string> opened = new(StringComparer.Ordinal); // R-2314
    private string text = string.Empty;
    private long typedAt;
    private int folds;
    private TextNode? message;
    private ColumnHeadings? headings;
    private ListNode<ItemRow, ItemRowNode>? list;
    private RowLayout? layout;

    private (string Text, int Views, int Names, bool Origins, int Tabs)? asked;
    private Task<IReadOnlyList<SearchGroup>>? running;
    private CancellationTokenSource? stop;
    private IReadOnlyList<SearchGroup>? found; // null before the first answer
    private bool another; // the answer is to another text
    private int answers;
    private (int Answers, int Folds, int Wishes, int Spoilers, int Order, int Unlocks)? shown;

    public string Text
    {
        get => text;
        set
        {
            if (value == text)
            {
                return;
            }

            text = value;
            typedAt = Environment.TickCount64;
            opened.Clear();
            folds++;
        }
    }

    private CollectibleTab? TabOf(string? section) => sources.Tabs.FirstOrDefault(t => t.Section == section);

    protected override void Build(ResNode root, Vector2 size)
    {
        message = AddText(root, Vector2.Zero, new Vector2(size.X, Bar), color: Inks.Grey);
        NativeSeparator.Below(root, Bar + 2f, size.X);
        var y = Bar + Gap + 4f;
        headings = new LocalSort().Headings(root, new Vector2(0f, y), size.X);
        y += ColumnHeadings.Height;
        layout = new RowLayout(false, false, false, false,
            (row, on) => sources.Ui.ToggleWish(TabOf(row.Section)?.WishSection(row.Id) ?? string.Empty, row.Id, row.Status == RowStatus.Owned))
        {
            Cells = [new ListColumn(ListColumnKind.Cell, Core.Localization.Text.ColumnSources, 150f, 5f) { Cell = 0 }],
            PreviewIcon = row => TabOf(row.Section) is { } tab ? PreviewLinks.IconOf(tab.Kind, row) : 0,
            ShowPreview = preview.Show,
            HoverPreview = preview.Hover,
            Chain = PageOf,
            KindActions = row => TabOf(row.Section) is { } tab ? ItemMenus.KindActions(tab.Kind, row.Status, tab.InDutyFinder(row.Id), true) : [],
            UnlockQuest = row => row.Expandable || WishLink.Of(row, sources.Outfits.View) is not { } link ? null : () => open(link),
            QuestLabel = row => row.IsHeader || row.Expandable ? null : Core.Localization.Text.OpenInTab,
            Ornament = row => TabOf(row.Section)?.Kind == CollectibleKind.FashionAccessory && ItemMenus.CanEquip(row.Status, sources.OrnamentOwned(row.Id)) ? row.Id : 0,
            Action = row => TabOf(row.Section)?.Kind == CollectibleKind.BlueMagic ? sources.SpellAction(row.Id) : 0,
            Toggle = row =>
            {
                if (row.FoldKey is { } key && !opened.Remove(key))
                {
                    opened.Add(key);
                }

                folds++;
            },
        };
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
        headings.Show(layout.Columns(headings.LineWidth), default);
    }

    /// <summary>A click on a line: what its tab would show, else the line in its tab.</summary>
    private Action? PageOf(ItemRow row)
        => row.IsHeader || row.Expandable ? null
            : row.Section == Sections.Outfit ? () => preview.Details(new InfoTarget(InfoKind.Outfit, row.Id))
            : TabOf(row.Section) is not { } tab ? null
            : tab.Kind == CollectibleKind.Quest ? () => preview.Chain(row.Id)
            : SectionPage.PageOf(tab, row.Id) is { } page ? () => preview.Details(page)
            : WishLink.Of(row, sources.Outfits.View) is { } link ? () => open(link) : null;

    protected override void ReleaseNodes()
    {
        (message, headings, list, layout) = (null, null, null, null);
        shown = null;
        stop?.Cancel();
        (running, stop, asked) = (null, null, null);
    }

    public override void Refresh()
    {
        if (message is null || headings is null || list is null || layout is null)
        {
            return;
        }

        NativeLists.Guard(list); // R-316
        Ask();
        Answer();
        var now = (answers, folds, sources.Ui.WishlistVersion, sources.Spoilers.Version, sources.Ui.TabOrderVersion, sources.UnlockVersion());
        if (shown == now)
        {
            return;
        }

        shown = now;
        var rows = GlobalSearch.IsEnough(text) ? Rows() : [];
        headings.IsVisible = rows.Count > 0;
        message.String = !GlobalSearch.IsEnough(text) ? L.T(Core.Localization.Text.GlobalSearchShort)
            : found is null ? L.T(Core.Localization.Text.GlobalSearchRunning)
            : string.Join("  ·  ", ((string?[])[rows.Count == 0 ? L.T(Core.Localization.Text.NoResults) : L.T(Core.Localization.Text.GlobalSearchHelp), asked is { Origins: false } ? L.T(Core.Localization.Text.GlobalSearchReading) : null]).OfType<string>());
        NativeLists.Show(list, rows, another);
        another = false;
    }

    private void Ask()
    {
        if (!GlobalSearch.IsEnough(text) || Environment.TickCount64 - typedAt < Pause)
        {
            return;
        }

        sources.Origins?.Start();
        var names = sources.Ui.NamesFor(text);
        var origins = sources.Origins?.Current;
        var views = sources.Tabs.Aggregate(RuntimeHelpers.GetHashCode(sources.Outfits.View), (hash, tab) => HashCode.Combine(hash, RuntimeHelpers.GetHashCode(tab.View)));
        var wanted = (text, views, names.Version, origins is not null, sources.Ui.SearchVersion);
        if (asked == wanted)
        {
            return;
        }

        another |= asked?.Text != text;
        asked = wanted;
        stop?.Cancel();
        stop = new CancellationTokenSource();
        var token = stop.Token;
        var searched = text;
        List<SearchTab> tabs = [.. sources.Tabs.Where(t => sources.Ui.Searches(t.Section)).Select(OfTab)]; // R-2322
        if (sources.Ui.Searches(Sections.Outfit))
        {
            tabs.Insert(0, new SearchTab(Sections.Outfit, null, OfOutfits()));
        }

        running = Task.Run(() => GlobalSearch.Find(tabs, searched, names, origins, token), token);
    }

    private IEnumerable<SearchLine> OfOutfits()
    {
        var entries = sources.Outfits.View.Entries; // now, not when it is read
        return entries.Where(e => !e.Excluded).Select(e => new SearchLine(e.Set.SetId, e.Set.Name, e.Set.SetId, e.Sources));
    }

    private static SearchTab OfTab(CollectibleTab tab)
    {
        var entries = tab.View.Entries;
        var repeats = Duties.Repeats(tab.Kind); // only the duties that no other tab has
        return new SearchTab(tab.Section, tab.Kind, entries.Where(e => !e.Excluded && (!repeats || tab.KindOf(e.Item.Id) == tab.Kind))
            .Select(e => new SearchLine(e.Item.Id, e.Item.Name, tab.ItemOf(e.Item.Id), e.Sources)));
    }

    private void Answer()
    {
        if (running is not { IsCompleted: true } done)
        {
            return;
        }

        running = null;
        if (done.IsCompletedSuccessfully)
        {
            found = done.Result;
            answers++;
        }
        else if (done.Exception is { } failure)
        {
            sources.Log?.Warning(failure, "The search failed.");
            found = [];
            answers++;
        }
    }

    private List<ItemRow> Rows()
    {
        var config = sources.Ui.Config;
        bool Hidden(string section) => !TabVisibility.Shows(config.HiddenTabs, section);
        var order = sources.Ui.Ordered([Sections.Outfit, .. sources.Tabs.Select(t => t.Section)]);
        var terms = new Dictionary<SearchVia, bool>();
        var groups = GlobalSearch.Arrange(found ?? [], order, Hidden)
            .Select(g => (Group: g, Hits: g.Hits.Select(h => (Hit: h, Via: ViaOf(g, h, terms))).Where(h => h.Via is not null && !Masked(g.Section, h.Hit.Id)).Take(GlobalSearch.Most + 1).ToList()))
            .Where(g => g.Hits.Count > 0).ToList();
        var rows = new List<ItemRow>();
        foreach (var (group, hits) in groups)
        {
            var more = hits.Count > GlobalSearch.Most;
            var total = Math.Min(hits.Count, GlobalSearch.Most);
            var count = total.ToString(CultureInfo.CurrentCulture) + (more ? "+" : string.Empty);
            var title = TabFamilies.PathOf(group.Section, s => s == Sections.Outfit ? OutfitView.Title : TabOf(s)?.Title ?? s); // R-2323
            title = group.Related ? L.F(Core.Localization.Text.GlobalSearchFrom, title) : title;
            title = Hidden(group.Section) ? L.F(Core.Localization.Text.GlobalSearchHidden, title) : title;
            rows.Add(new ItemRow(0, 0, $"{title} ({count})", RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true, FoldKey = group.Key });
            var isOpen = opened.Contains(group.Key);
            var few = GlobalSearch.Shown(total, isOpen, groups.Count == 1);
            rows.AddRange(LinesOf(group, [.. hits.Take(few).Select(h => (h.Hit.Id, h.Via!))]));
            if (few < total || (isOpen && total > GlobalSearch.Shown(total, false, groups.Count == 1)))
            {
                rows.Add(new ItemRow(0, 0, isOpen ? L.T(Core.Localization.Text.GlobalSearchLess) : L.F(Core.Localization.Text.GlobalSearchAll, count), RowStatus.Unknown, string.Empty, string.Empty)
                {
                    Expandable = true, FoldKey = group.Key, StatusText = string.Empty, Cells = [string.Empty],
                });
            }
        }

        return rows;
    }

    /// <summary>R-2316.</summary>
    private bool Masked(string section, uint id)
        => section == Sections.Outfit
            ? sources.Outfits.View.Entries.FirstOrDefault(e => e.Set.SetId == id) is not { } set || sources.Spoilers.Hides(set, sources.Outfits.ExpansionOf(id))
            : TabOf(section) is not { } tab || tab.Listed?.Invoke(id) == false /* here: it reads the character */ || sources.Spoilers.Hides(tab, id);

    /// <summary>R-2313, R-2316: what the line comes from, empty when its name was found; null when all of it is still hidden.</summary>
    private string? ViaOf(SearchGroup group, SearchHit hit, Dictionary<SearchVia, bool> known)
    {
        if (!group.Related)
        {
            return string.Empty;
        }

        var told = hit.Via.Where(Told).Select(v => v.Text).Distinct(StringComparer.Ordinal).ToList();
        return told.Count == 0 ? null : string.Join("; ", told);

        bool Told(SearchVia via)
        {
            if (!known.TryGetValue(via, out var told))
            {
                var way = new Origin(via.Term?.Kind ?? OriginKind.Store, via.Text) { Inside = via.Term?.Page, Quest = via.Term?.Quest ?? 0 };
                known[via] = told = sources.Spoilers.Ways([way])[0].Text == via.Text;
            }

            return told;
        }
    }

    private IEnumerable<ItemRow> LinesOf(SearchGroup group, IReadOnlyList<(uint Id, string Via)> lines)
    {
        var ids = lines.Select(l => l.Id).ToHashSet();
        if (group.Section == Sections.Outfit)
        {
            var sets = sources.Outfits.View.Entries.Where(e => ids.Contains(e.Set.SetId)).ToDictionary(e => e.Set.SetId);
            return lines.Select(l => sets[l.Id]).Zip(lines, (e, l) =>
            {
                var state = !sources.Outfits.Known || !e.Followed ? RowStatus.Unknown : e.Progress.Completion == Core.Outfits.CompletionState.Complete ? RowStatus.Owned : RowStatus.Missing;
                return new ItemRow(l.Id, sources.Outfits.IconOf(l.Id), e.Set.Name, state, string.Empty, string.Empty)
                {
                    Section = Sections.Outfit, ItemId = l.Id, StatusText = state == RowStatus.Unknown ? string.Empty : null,
                    Cells = [l.Via.Length > 0 ? l.Via : string.Join("; ", e.Sources.Select(Labels.Describe))],
                };
            });
        }

        var tab = TabOf(group.Section)!;
        var hasState = Fates.HasState(tab.Kind) && tab.Follows;
        var wishes = Fates.HasState(tab.Kind) && sources.Ui.CurrentWishlist is not null;
        var made = DisplayRows.WishedItems(tab.View, ids, tab.Section, tab.Title, Labels.Describe, L.Language,
                new ItemRowOptions(IsWished: wishes ? id => sources.Ui.IsWished(tab.WishSection(id), id) : null, ItemOf: tab.ItemOf, NameOf: tab.NameOf) { Extra = tab.Extra, Gone = tab.Gone })
            .ToDictionary(r => r.Id);
        return sources.Spoilers.Lines(tab, [.. lines.Select(l => made[l.Id] with
        {
            Icon = DisplayRows.ShowsIcon(tab.Kind) || tab.Kind == CollectibleKind.PortraitFrame ? made[l.Id].Icon : 0, // R-301
            Status = hasState ? made[l.Id].Status : RowStatus.Unknown,
            StatusText = hasState ? made[l.Id].StatusText : string.Empty,
            Cells = [l.Via.Length > 0 ? l.Via : made[l.Id].Sources],
        })], true);
    }
}

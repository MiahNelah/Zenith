using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Sources;

namespace Zenith.Core.Overview;

/// <summary>Spec R-271: one progress line of the native recap. <see cref="Section"/> is set for section lines only.</summary>
public sealed record ProgressRow(string Label, float Ratio, string Percent, string Count, string? Section)
{
    /// <summary>R-1610: everything is obtained.</summary>
    public bool Done { get; init; }

    /// <summary>R-1023: a part of the line above that is not one.</summary>
    public bool Step { get; init; }
}

public enum RowStatus : byte
{
    Owned,
    Missing,
    Unknown,

    /// <summary>R-477: unlocked, not done; R-505: some stages obtained.</summary>
    Available,
}

/// <summary>Spec R-273: one line of a native collectible list.</summary>
public sealed record ItemRow(uint Id, uint Icon, string Name, RowStatus Status, string Sources, string Tooltip)
{
    /// <summary>R-279: number column (cards, blue magic), else null.</summary>
    public string? Number { get; init; }

    /// <summary>R-340: card level, one star per level, else null.</summary>
    public string? Stars { get; init; }

    /// <summary>R-279: points column (achievements), else null.</summary>
    public string? Points { get; init; }

    /// <summary>R-279: faded copy column.</summary>
    public RestorationState Restoration { get; init; }

    /// <summary>R-280.</summary>
    public WishState Wish { get; init; }

    /// <summary>R-282: section key and title, wishlist rows only.</summary>
    public string? Section { get; init; }

    public string? SectionLabel { get; init; }

    /// <summary>R-302: item whose game tooltip the icon shows, 0 for none.</summary>
    public uint ItemId { get; init; }

    /// <summary>R-306: the sources behind <see cref="Sources"/>.</summary>
    public IReadOnlyList<SetSource> SourceList { get; init; } = [];

    /// <summary>R-412: the recommendation advances the collection (glyph at the start of the line).</summary>
    public bool Advances { get; init; }

    /// <summary>R-1240: the quest the line leads to, 0 for none.</summary>
    public uint Quest { get; init; }

    /// <summary>R-477, R-505: the state's text when it is not "obtained" or "missing".</summary>
    public string? StatusText { get; init; }

    /// <summary>R-536: whether each stage of a relic line is obtained, one dot each.</summary>
    public IReadOnlyList<bool> Steps { get; init; } = [];

    /// <summary>R-900: one text per column of the tab.</summary>
    public IReadOnlyList<string> Cells { get; init; } = [];

    /// <summary>R-568, R-670: a click folds or unfolds the header, or shows the stages of the line.</summary>
    public bool Expandable { get; init; }

    /// <summary>R-933: what folds this title when it is masked, else null.</summary>
    public string? FoldKey { get; init; }

    /// <summary>R-1364: all that it holds is obtained; the name is green, whatever its state.</summary>
    public bool Complete => Holds == RowStatus.Owned;

    /// <summary>R-1364, R-1430: how much of what it holds is obtained: all, a part, or null for nothing to say.</summary>
    public RowStatus? Holds { get; init; }

    /// <summary>R-1121: left out of what its group counts.</summary>
    public bool Untracked { get; init; }

    /// <summary>R-933: leads nowhere and tells nothing.</summary>
    public bool Masked { get; init; }

    /// <summary>R-2509: how far the icon and the name are from the left, in steps.</summary>
    public int Depth { get; init; }

    /// <summary>R-306: a group header; only <see cref="Name"/> is shown.</summary>
    public bool IsHeader { get; init; }
    /// <summary>Value equality, <see cref="SourceList"/> compared item by item.</summary>
    public bool Equals(ItemRow? other)
        => other is not null
           && Id == other.Id && Icon == other.Icon && Name == other.Name && Status == other.Status && Sources == other.Sources && Tooltip == other.Tooltip
           && Number == other.Number && Stars == other.Stars && Points == other.Points && Restoration == other.Restoration && Wish == other.Wish
           && Section == other.Section && SectionLabel == other.SectionLabel && ItemId == other.ItemId && IsHeader == other.IsHeader && Depth == other.Depth && Masked == other.Masked && FoldKey == other.FoldKey && Advances == other.Advances
           && StatusText == other.StatusText && Expandable == other.Expandable && Holds == other.Holds && Steps.SequenceEqual(other.Steps) && Cells.SequenceEqual(other.Cells)
           && SourceList.SequenceEqual(other.SourceList);

    public override int GetHashCode() => HashCode.Combine(Id, Name, Status, Section, ItemId, IsHeader, SourceList.Count);
}

public enum WishState : byte
{
    None,
    Off,
    On,
}

/// <summary>R-281: one notice of a section's banner.</summary>
public sealed record Notice(string Text, bool Warning);

/// <summary>What a section's rows show besides the common columns (R-277, R-279, R-280).</summary>
public sealed record ItemRowOptions(
    Func<Collectible, int?>? ExpansionOf = null,
    ExpansionChoice? Expansion = null,
    bool Number = false,
    bool Points = false,
    bool Restoration = false,
    Func<uint, bool>? IsWished = null,
    Func<CollectibleEntry, string>? RestorationDetail = null,
    Func<uint, uint>? ItemOf = null,
    Func<Collectible, string>? NameOf = null,
    IReadOnlySet<byte>? Levels = null,
    Func<uint, bool>? Facets = null)
{
    /// <summary>F53.</summary>
    public Func<uint, Collectibles.RowExtra?>? Extra { get; init; }

    /// <summary>R-1364.</summary>
    public Func<uint, RowStatus?>? Holds { get; init; }

    /// <summary>R-1451.</summary>
    public Func<uint, bool>? Gone { get; init; }

    /// <summary>R-641: the type column.</summary>
    public Func<uint, string?>? TypeOf { get; init; }

    /// <summary>R-900: the tab's own columns.</summary>
    public IReadOnlyList<ListCell> Cells { get; init; } = [];

    /// <summary>R-950: a column instead of the sort of the query, null for none.</summary>
    public ListCell? SortBy { get; init; }

    public bool SortDescending { get; init; }

    /// <summary>R-900: the name of a source category, and the text of a source without it.</summary>
    public Func<string, string>? CategoryName { get; init; }

    public Func<SetSource, string>? LabelOf { get; init; }
}

/// <summary>Spec R-277: every expansion (<see cref="All"/>) or one, possibly unknown (null).</summary>
public sealed record ExpansionChoice(bool All, int? Expansion)
{
    public static ExpansionChoice Any { get; } = new(true, null);

    public static ExpansionChoice Of(int? expansion) => new(false, expansion);
}

/// <summary>Spec R-278: one category of the advanced options.</summary>
public sealed record CategoryRow(string Category, string Label, bool Included, bool Excluded);

/// <summary>Spec R-274: where a click on a section line leads.</summary>
public sealed record NavigationTarget(bool Native, string Section);

/// <summary>Spec F28: what the native UI shows, independent of the UI toolkit.</summary>
/// <summary>R-365: a banner progress bar: ratio in [0, 1] and "x / y".</summary>
public sealed record BannerProgress(float Ratio, string Count)
{
    /// <summary>R-960: null without filter.</summary>
    public FilterShare? Filter { get; init; }
}

/// <summary>R-960, R-961: what the filters list: shares of the whole bar, and "owned / counted".</summary>
public sealed record FilterShare(float Owned, float Missing, string Progress);

/// <summary>R-970: the line under a list; an empty text shows nothing.</summary>
public sealed record ListFooter(string Filter, string Excluded)
{
    /// <summary>R-1114, R-1125: under the cursor.</summary>
    public string Tooltip { get; init; } = string.Empty;
}

public static class DisplayRows
{
    internal const string Hidden = "?";

    /// <summary>R-271.</summary>
    public static ProgressRow Row(string label, Progress progress, bool known, string? section, Language language, IFormatProvider culture)
    {
        ArgumentNullException.ThrowIfNull(progress);
        if (!known)
        {
            return new ProgressRow(label, 0f, Hidden, $"{Hidden} / {progress.Total}", section);
        }

        var ratio = Ratio(progress);
        return new ProgressRow(label, ratio, Percent(ratio, culture), Loc.Format(language, Text.Progress, progress.Owned, progress.Total), section) { Done = progress.Total > 0 && progress.Owned >= progress.Total };
    }

    /// <summary>R-272.</summary>
    public static string Header(Recap recap, Language language, IFormatProvider culture)
    {
        ArgumentNullException.ThrowIfNull(recap);
        var global = recap.Global;
        return Loc.Format(language, Text.GlobalProgress, global.Owned, global.Total, Percent(Ratio(global), culture));
    }

    /// <summary>R-272: one line per section, in the recap order.</summary>
    public static IReadOnlyList<ProgressRow> SectionRows(Recap recap, Func<string, string> title, Language language, IFormatProvider culture)
    {
        ArgumentNullException.ThrowIfNull(recap);
        ArgumentNullException.ThrowIfNull(title);
        return [.. recap.Sections.Select(s => Row(title(s.Section), s.Progress, s.Known, s.Section, language, culture))];
    }

    /// <summary>R-272: one line per expansion, always known, without section.</summary>
    public static IReadOnlyList<ProgressRow> ExpansionRows(Recap recap, Func<int?, string> name, Language language, IFormatProvider culture)
    {
        ArgumentNullException.ThrowIfNull(recap);
        ArgumentNullException.ThrowIfNull(name);
        return [.. recap.Expansions.Select(e => Row(name(e.Expansion), e.Progress, true, null, language, culture))];
    }

    /// <summary>R-301.</summary>
    /// <summary>R-371: the widest number a kind may show.</summary>
    public static string WidestNumber(CollectibleKind kind) => kind == CollectibleKind.TripleTriadCard ? "0000 ★★★★★" : "0000";

    /// <summary>R-371: a safe width for a number text (digit 8, space 4, star 14, other 9, plus 6).</summary>
    public static float EstimateWidth(string text)
        => 6f + (text ?? string.Empty).Sum(c => c switch
        {
            >= '0' and <= '9' => 8f,
            ' ' => 4f,
            '★' => 14f,
            _ => 9f,
        });

    /// <summary>R-970: what is listed in a tab that is not followed, where nothing is known to be owned.</summary>
    public static FilterShare Listed(int listed, IFormatProvider culture) => new(0f, 0f, listed.ToString("N0", culture));

    /// <summary>R-970. <paramref name="filter"/>: null without filter.</summary>
    public static ListFooter Footer(FilterShare? filter, GlobalEffects effects, Language language)
    {
        ArgumentNullException.ThrowIfNull(effects);
        string[] told =
        [
            .. effects.Excluded > 0 ? (string[])[Loc.Format(language, Text.ExcludedCount, effects.Excluded)] : [],
            .. effects.Untracked > 0 ? (string[])[Loc.Format(language, Text.UntrackedCount, effects.Untracked)] : [], // R-1125
        ];
        return new ListFooter(filter is null ? string.Empty : Loc.Format(language, Text.FilterProgress, filter.Progress), string.Join(" · ", told)) { Tooltip = effects.Tooltip(language) };
    }

    /// <summary>R-390: the notices left in the header (not the reading warnings).</summary>
    public static IReadOnlyList<Notice> HeaderNotices(IReadOnlyList<Notice> notices)
    {
        ArgumentNullException.ThrowIfNull(notices);
        return [.. notices.Where(n => !n.Warning)];
    }

    /// <summary>R-390: the reading warnings, shown in place of the tab's content.</summary>
    public static IReadOnlyList<string> Warnings(IReadOnlyList<Notice> notices)
    {
        ArgumentNullException.ThrowIfNull(notices);
        return [.. notices.Where(n => n.Warning).Select(n => n.Text)];
    }

    /// <summary>R-372: the banner notices, warnings first, each group in its order.</summary>
    public static IReadOnlyList<Notice> BannerNotices(IReadOnlyList<Notice> notices)
    {
        ArgumentNullException.ThrowIfNull(notices);
        return [.. notices.Where(n => n.Warning), .. notices.Where(n => !n.Warning)];
    }

    /// <summary>R-350: the number column's text: the number, then the card stars after a space.</summary>
    public static string NumberText(ItemRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return string.Join(' ', new[] { row.Number, row.Stars }.Where(p => !string.IsNullOrEmpty(p)));
    }

    /// <summary>R-350: the distinct shapes (digits as "0") of the shown numbers, to measure the column.</summary>
    public static IReadOnlyList<string> NumberShapes(IEnumerable<ItemRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return [.. rows
            .Where(r => !r.IsHeader)
            .Select(NumberText)
            .Where(t => t.Length > 0)
            .Select(t => new string([.. t.Select(c => char.IsAsciiDigit(c) ? '0' : c)]))
            .Distinct(StringComparer.Ordinal)];
    }

    public static bool ShowsIcon(CollectibleKind kind) => kind is not (CollectibleKind.PortraitFrame or CollectibleKind.Title); // R-295

    /// <summary>
    /// R-306: a header per distinct source (sorted by label, unknown last), then its rows in the given order;
    /// a row with several sources comes under each.
    /// </summary>
    public static IReadOnlyList<ItemRow> GroupBySource(IReadOnlyList<ItemRow> rows, Func<SetSource, string> describe, Language language, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(describe);
        ArgumentNullException.ThrowIfNull(culture);
        var groups = new Dictionary<SetSource, List<ItemRow>>();
        var unknown = new List<ItemRow>();
        foreach (var row in rows.Where(r => !r.IsHeader))
        {
            if (row.SourceList.All(s => string.IsNullOrWhiteSpace(describe(s)))) // R-771
            {
                unknown.Add(row);
                continue;
            }

            foreach (var source in row.SourceList.Distinct())
            {
                if (!groups.TryGetValue(source, out var group))
                {
                    groups[source] = group = [];
                }

                group.Add(row);
            }
        }

        static ItemRow Header(string label, int count) => new(0, 0, $"{label} ({count})", RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true };
        var compare = culture.CompareInfo;
        var result = new List<ItemRow>();
        foreach (var (label, group) in groups
                     .Select(g => (Label: describe(g.Key), Rows: g.Value))
                     .OrderBy(g => g.Label, Comparer<string>.Create((a, b) => compare.Compare(a, b, CompareOptions.IgnoreCase)))
                     .ThenBy(g => g.Label, StringComparer.Ordinal))
        {
            result.Add(Header(label, group.Count));
            result.AddRange(group);
        }

        if (unknown.Count > 0)
        {
            result.Add(Header(Loc.Get(language, Text.UnknownSource), unknown.Count));
            result.AddRange(unknown);
        }

        return result;
    }

    /// <summary>R-323.</summary>
    /// <remarks>A header per section, in order of first appearance; the section column only keeps a piece's set.</remarks>
    /// <summary>R-341: a header per expansion (F21 order, unknown last), then its rows in the given order.</summary>
    public static IReadOnlyList<ItemRow> GroupByExpansion(IReadOnlyList<ItemRow> rows, Func<ItemRow, int?> expansionOf, Func<int?, string> name)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(expansionOf);
        ArgumentNullException.ThrowIfNull(name);
        var result = new List<ItemRow>();
        foreach (var group in Expansions.Group(rows.Where(r => !r.IsHeader), expansionOf))
        {
            result.Add(new ItemRow(0, 0, $"{name(group.Expansion)} ({group.Items.Count})", RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true });
            result.AddRange(group.Items);
        }

        return result;
    }

    public static IReadOnlyList<ItemRow> GroupBySection(IReadOnlyList<ItemRow> rows, Func<string, string> title)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(title);
        var result = new List<ItemRow>();
        foreach (var group in rows.Where(r => !r.IsHeader).GroupBy(r => r.Section ?? string.Empty, StringComparer.Ordinal))
        {
            var list = group.ToList();
            result.Add(new ItemRow(0, 0, $"{title(group.Key)} ({list.Count})", RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true });
            result.AddRange(list.Select(r => r.Section == Sections.OutfitPiece ? r : r with { SectionLabel = null }));
        }

        return result;
    }

    /// <summary>R-276: owned / total of the whole section, excluded items aside, whatever the filters.</summary>
    /// <summary>R-365: the banner bar and its "x / y".</summary>
    public static BannerProgress Progress(int owned, int total, bool known, IFormatProvider culture)
    {
        var ratio = known && total > 0 ? Math.Clamp((float)owned / total, 0f, 1f) : 0f;
        var count = known ? owned.ToString("N0", culture) : "?";
        return new BannerProgress(ratio, $"{count} / {total.ToString("N0", culture)}");
    }

    /// <summary>R-960 to R-962. <paramref name="counted"/>: what the total counts, null for all that is tracked.</summary>
    public static FilterShare Share(CollectibleView view, Func<uint, bool>? counted, IReadOnlySet<uint> listed, IFormatProvider culture)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(listed);
        var all = view.Entries.Where(e => !e.Excluded && (counted is null ? e.Followed : e.Rules == TrackingRule.None && counted(e.Item.Id))).ToList();
        var kept = all.Where(e => listed.Contains(e.Item.Id)).ToList();
        return Share(view.Known ? kept.Count(e => e.Owned) : null, kept.Count, all.Count, culture);
    }

    /// <param name="owned">null without character.</param>
    internal static FilterShare Share(int? owned, int counted, int total, IFormatProvider culture)
    {
        float Of(int part) => total <= 0 ? 0f : (float)part / total;
        string Number(int value) => value.ToString("N0", culture);
        return new FilterShare(Of(owned ?? 0), Of(counted - (owned ?? 0)), $"{(owned is { } known ? Number(known) : "?")} / {Number(counted)}");
    }

    public static string Summary(CollectibleView view, Language language)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.Known
            ? Loc.Format(language, Text.CollectibleSummary, view.Owned, view.Total)
            : Loc.Format(language, Text.CollectibleTotal, view.Total);
    }

    /// <summary>R-277: "all", then the expansions of the counted items in the F21 order.</summary>
    public static IReadOnlyList<ExpansionChoice> ExpansionChoices(CollectibleView view, Func<Collectible, int?> expansionOf)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(expansionOf);
        var groups = Expansions.Group(view.Entries.Where(e => !e.Excluded), e => expansionOf(e.Item));
        return [ExpansionChoice.Any, .. groups.Select(g => ExpansionChoice.Of(g.Expansion))];
    }

    /// <summary>R-277: a choice no longer offered falls back to "all".</summary>
    public static ExpansionChoice Normalize(ExpansionChoice choice, IReadOnlyList<ExpansionChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        return choice is not null && choices.Contains(choice) ? choice : ExpansionChoice.Any;
    }

    /// <summary>R-278: one line per category of the section, in its order.</summary>
    public static IReadOnlyList<CategoryRow> CategoryRows(IReadOnlyList<string> categories, IReadOnlySet<string> include, IReadOnlySet<string> exclude, Func<string, string> label)
    {
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(include);
        ArgumentNullException.ThrowIfNull(exclude);
        ArgumentNullException.ThrowIfNull(label);
        return [.. categories.Select(c => new CategoryRow(c, label(c), include.Contains(c), exclude.Contains(c)))];
    }

    /// <summary>
    /// R-281. <paramref name="listLoaded"/>: whether the game loaded the section's list (achievements R-252, titles R-293),
    /// null for the other sections; <paramref name="listWarning"/>: the warning shown when it did not.
    /// </summary>
    public static IReadOnlyList<Notice> Notices(CollectibleView view, bool? listLoaded, Language language, Text listWarning = Text.AchievementsNotLoaded)
    {
        ArgumentNullException.ThrowIfNull(view);
        var notices = new List<Notice>();
        if (!view.Known)
        {
            notices.Add(new Notice(Loc.Get(language, Text.NoCharacterCollectibles), false));
        }

        if (view.Known && listLoaded == false)
        {
            notices.Add(new Notice(Loc.Get(language, listWarning), true)); // R-252, R-293
        }

        return notices;
    }

    /// <summary>R-282: wished items of one section, in catalog order, excluded ones included, without filter.</summary>
    public static IReadOnlyList<ItemRow> WishedItems(
        CollectibleView view, IReadOnlySet<uint> ids, string section, string sectionLabel, Func<SetSource, string> describe, Language language, ItemRowOptions options)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(describe);
        ArgumentNullException.ThrowIfNull(options);
        return [.. view.Entries.Where(e => ids.Contains(e.Item.Id)).Select(e => Row(e, view.Known, describe, options, language) with { Section = section, SectionLabel = sectionLabel })];
    }

    /// <summary>R-282: the message replacing the list, or null when there is something to show.</summary>
    public static string? WishlistMessage(bool character, int rows, int outfits, Language language)
        => !character ? Loc.Get(language, Text.WishlistNoCharacter)
            : rows <= 0 && outfits <= 0 ? Loc.Get(language, Text.WishlistEmpty)
            : null;

    /// <summary>R-273, I-270: one line per query result, in the same order.</summary>
    public static IReadOnlyList<ItemRow> Items(
        CollectibleView view, CollectibleQuery query, Func<SetSource, string> describe, Language language, ItemRowOptions? options = null)
    {
        var expansionOf = options?.ExpansionOf;
        var expansion = options?.Expansion;
        var levels = options?.Levels;
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(describe);
        var by = options?.SortBy; // R-950
        (CollectibleEntry Entry, ItemRow Row)[] rows =
        [
            .. CollectibleQueryEngine.Apply(view.Entries, by is null ? query : query with { Sort = CollectibleSort.Order, Descending = false }, view.Known)
                .Where(e => expansionOf is null || expansion is null || expansion.All || expansionOf(e.Item) == expansion.Expansion) // R-277
                .Where(e => levels is null || LevelChoices.Shown(levels, e.Item.Rarity)) // R-342
                .Where(e => options?.Facets?.Invoke(e.Item.Id) != false) // R-474
                .Select(e => (e, Row(e, view.Known, describe, options ?? Plain, language))),
        ];
        return [.. (by is null ? rows : RowSorts.Apply(rows, by, options!.SortDescending, r => Facts(r.Entry, options.Extra?.Invoke(r.Entry.Item.Id)?.Detail, options) with
        {
            Status = r.Row.Status, Points = r.Entry.Item.Rarity, Restoration = r.Row.Restoration,
        })).Select(r => r.Row)];
    }

    private static RowFacts Facts(CollectibleEntry e, string? extra, ItemRowOptions options)
        => new(e.Sources, extra, options.CategoryName ?? (c => c), options.LabelOf ?? (s => s.Label)) { Id = e.Item.Id };

    private static readonly ItemRowOptions Plain = new();

    /// <summary>R-273, R-279, R-280.</summary>
    private static ItemRow Row(CollectibleEntry e, bool known, Func<SetSource, string> describe, ItemRowOptions options, Language language)
    {
        var item = e.Item;
        var restoration = options.Restoration ? e.RestorationOrNone.State : RestorationState.None;
        if (restoration != RestorationState.None && known && e.Owned)
        {
            restoration = RestorationState.None; // R-152
        }

        var tooltip = item.Description?.Trim() ?? string.Empty;
        if (restoration != RestorationState.None && options.RestorationDetail is { } detail)
        {
            tooltip = tooltip.Length == 0 ? detail(e) : $"{tooltip}\n\n{detail(e)}";
        }

        var extra = options.Extra?.Invoke(item.Id); // F53
        if (!string.IsNullOrEmpty(extra?.Tooltip))
        {
            tooltip = tooltip.Length == 0 ? extra.Tooltip : $"{tooltip}\n\n{extra.Tooltip}";
        }

        var wish = options.IsWished is not { } isWished ? WishState.None
            : isWished(item.Id) ? WishState.On
            : known && e.Owned ? WishState.None // R-243
            : WishState.Off;

        var status = !known || !e.Followed ? RowStatus.Unknown : e.Owned ? RowStatus.Owned : e.Available ? RowStatus.Available : RowStatus.Missing;
        return new ItemRow(
            item.Id,
            item.Icon,
            options.NameOf?.Invoke(item) ?? item.Name, // R-295
            status,
            string.Join("; ", e.Sources.Select(describe).Append(extra?.Detail).Where(s => !string.IsNullOrEmpty(s))), // R-771
            tooltip)
        {
            Number = !options.Number ? null : item.Kind == CollectibleKind.Vista ? Vistas.Number(item.Order) : item.Order.ToString(CultureInfo.InvariantCulture), // R-465
            Stars = options.Number && item.Rarity > 0 ? new string('★', item.Rarity) : null, // R-340
            Points = options.Points ? item.Rarity.ToString(CultureInfo.InvariantCulture) : null,
            Restoration = restoration,
            Wish = wish,
            ItemId = options.ItemOf?.Invoke(item.Id) ?? 0, // R-302
            SourceList = e.Sources,
            SectionLabel = options.TypeOf?.Invoke(item.Id), // R-641
            Cells = options.Cells.Count == 0 ? [] : RowCells.Values(options.Cells, Facts(e, extra?.Detail, options)), // R-900
            Untracked = !e.Followed,
            Holds = options.Holds?.Invoke(item.Id), // R-1364
            StatusText = !e.Followed ? Loc.Get(language, Text.CraftUntracked) : StatusLabel(item.Kind, status, status == RowStatus.Missing && options.Gone?.Invoke(item.Id) == true) is { } text ? Loc.Get(language, text) : null, // R-477
        };
    }

    /// <summary>R-477: the state of an activity; null for what is collected, or unknown.</summary>
    /// <param name="gone">R-1451: it can no longer be done.</param>
    public static Text? StatusLabel(CollectibleKind kind, RowStatus status, bool gone = false) => (kind, status) switch
    {
        (CollectibleKind.Quest, RowStatus.Missing) when gone => Text.QuestGone,
        (_, RowStatus.Owned) when Standings.IsRanked(kind) => Text.StatusMax, // R-1541
        (_, RowStatus.Available) when Standings.IsRanked(kind) => Text.CompletionInProgress,
        (_, RowStatus.Missing) when Standings.IsRanked(kind) => Text.StatusLocked,
        (CollectibleKind.Leve, RowStatus.Owned) => Text.StatusDone,
        (_, RowStatus.Owned) when Duties.IsDuty(kind) => Text.StatusDone,
        (CollectibleKind.Craft, RowStatus.Owned) => Text.CraftDone, // R-652
        (CollectibleKind.Craft, RowStatus.Missing) => Text.CraftToDo,
        (CollectibleKind.Quest, RowStatus.Owned) => Text.QuestDone, // R-562
        (CollectibleKind.Quest, RowStatus.Available) => Text.QuestAvailable,
        (CollectibleKind.Quest, RowStatus.Missing) => Text.QuestLocked,
        (CollectibleKind.Leve, RowStatus.Missing or RowStatus.Available) => Text.StatusToDo,
        (_, RowStatus.Available) when Duties.IsDuty(kind) => Text.StatusUnlocked,
        (_, RowStatus.Missing) when Duties.IsDuty(kind) => Text.StatusLocked,
        _ => null,
    };

    /// <summary>I-271: within [0, 1] even for inconsistent counts.</summary>
    private static float Ratio(Progress progress)
        => progress.Total <= 0 ? 0f : Math.Clamp((float)progress.Owned / progress.Total, 0f, 1f);

    private static string Percent(float ratio, IFormatProvider culture)
        => (ratio * 100).ToString("0.0", culture) + " %";
}

/// <summary>Spec R-274.</summary>
public static class NativeNavigation
{
    public static NavigationTarget? Resolve(string? section, IReadOnlySet<string> nativeSections)
    {
        ArgumentNullException.ThrowIfNull(nativeSections);
        if (section is null)
        {
            return null;
        }

        if (nativeSections.Contains(section))
        {
            return new NavigationTarget(true, section);
        }

        return Sections.IsKnown(section) ? new NavigationTarget(false, section) : null;
    }
}

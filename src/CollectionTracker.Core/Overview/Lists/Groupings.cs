using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;

namespace CollectionTracker.Core.Overview;

/// <summary>Spec R-531 to R-534.</summary>
public static class Groupings
{
    public const string None = "";
    public const string Expansion = "expansion";
    public const string State = "state";

    /// <summary>R-533.</summary>
    internal static readonly RowStatus[] StateOrder = [RowStatus.Available, RowStatus.Missing, RowStatus.Owned, RowStatus.Unknown];

    private static readonly CompletionState[] SetStateOrder = [CompletionState.InProgress, CompletionState.NotStarted, CompletionState.Complete, CompletionState.NotApplicable];

    /// <summary>R-531, R-534: the groupings a list offers, the default first.</summary>
    public static IReadOnlyList<string> For(IReadOnlyList<Facet> facets, bool relics, bool states = true)
    {
        ArgumentNullException.ThrowIfNull(facets);
        return relics ? [None, Expansion, .. states ? (string[])[State] : [], FacetBuilder.JobFacet] : [None, Expansion, .. states ? (string[])[State] : [], .. facets.Where(f => !f.FilterOnly).Select(f => f.Id)];
    }

    /// <summary>R-648: the columns still useful under this grouping.</summary>
    /// <param name="column">The grouping that repeats the type column (R-654).</param>
    public static (bool Type, bool State) Columns(string grouping, bool relics, string column = FacetBuilder.TypeFacet) => (grouping != column, grouping != State || relics);

    public static Text Label(string grouping, bool relics) => grouping switch
    {
        Expansion => Text.NativeByExpansion,
        State => Text.GroupState,
        Quests.JournalFacet => Text.GroupJournal,
        FacetBuilder.JobFacet => Text.GroupJob,
        FacetBuilder.TypeFacet => Text.GroupType,
        Weapons.LevelFacet => Text.GroupLevel,
        Leves.CompanyFacet => Text.GroupCompany,
        Leves.RegionFacet => Text.GroupRegion,
        Origins.OriginFacet => Text.GroupOrigin, // R-777
        _ => relics ? Text.GroupSeries : Text.NativeNoGrouping,
    };

    /// <summary>R-1353: a filter without a word of its own gives its name.</summary>
    public static string Name(string grouping, bool relics, IReadOnlyList<Facet> facets, Language language)
    {
        ArgumentNullException.ThrowIfNull(facets);
        var known = Label(grouping, relics);
        if (grouping == None || known != Label(None, relics) || facets.FirstOrDefault(f => f.Id == grouping) is not { } facet)
        {
            return Loc.Get(language, known);
        }

        var name = Loc.Get(language, facet.Label);
        var lower = language is Language.English or Language.French && name.Length > 1 && !char.IsUpper(name[1]); // "PV" stays
        return Loc.Format(language, Text.GroupBy, lower ? char.ToLowerInvariant(name[0]) + name[1..] : name);
    }

    /// <summary>R-532, I-530.</summary>
    public static IReadOnlyList<ItemRow> Rows(IReadOnlyList<ItemRow> rows, Facet facet, Language language)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return Flatten(ByFacet([.. rows.Where(r => !r.IsHeader)], r => r.Id, facet, language), Header);
    }

    /// <summary>R-533.</summary>
    public static IReadOnlyList<ItemRow> RowsByState(IReadOnlyList<ItemRow> rows, Language language)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var groups = rows.Where(r => !r.IsHeader).ToLookup(r => r.Status);
        return Flatten(StateOrder.Where(groups.Contains).Select(s => (StateLabel(groups[s].First(), language), groups[s].ToList())), Header);
    }

    public static IReadOnlyList<SetRow> Sets(IReadOnlyList<SetRow> rows, Facet facet, Language language)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return Flatten(ByFacet([.. rows.Where(r => !r.IsHeader)], r => r.SetId, facet, language), SetHeader);
    }

    public static IReadOnlyList<SetRow> SetsByState(IReadOnlyList<SetRow> rows, Func<CompletionState, string> label)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(label);
        var groups = rows.Where(r => !r.IsHeader).ToLookup(r => r.Completion);
        return Flatten(SetStateOrder.Where(groups.Contains).Select(s => (label(s), groups[s].ToList())), SetHeader);
    }

    public static IReadOnlyList<SetRow> SetsByExpansion(IReadOnlyList<SetRow> rows, Func<uint, int?> expansionOf, Func<int?, string> name)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(expansionOf);
        ArgumentNullException.ThrowIfNull(name);
        return Flatten(Expansions.Group(rows.Where(r => !r.IsHeader), r => expansionOf(r.SetId)).Select(g => (name(g.Expansion), g.Items.ToList())), SetHeader);
    }

    internal static ItemRow Header(string text) => new(0, 0, text, RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true };

    internal static string StateLabel(ItemRow row, Language language) => row.StatusText ?? row.Status switch
    {
        RowStatus.Owned => Loc.Get(language, Text.Owned),
        RowStatus.Missing => Loc.Get(language, Text.Missing),
        RowStatus.Available => Loc.Get(language, Text.StatusUnlocked),
        _ => "?",
    };

    internal static string Counted(string label, int count) => $"{label} ({count.ToString(CultureInfo.InvariantCulture)})";

    private static SetRow SetHeader(string text) => new(0, 0, text, string.Empty, 0, CompletionState.NotApplicable, WishState.None) { IsHeader = true };

    private static List<(string Label, List<T> Items)> ByFacet<T>(List<T> rows, Func<T, uint> id, Facet facet, Language language)
    {
        ArgumentNullException.ThrowIfNull(facet);
        var groups = facet.Options.Where(o => o.Key != facet.NotGroup).DistinctBy(o => o.Key).Select(o => (o.Key, o.Label, Items: new List<T>())).ToList();
        var byKey = groups.ToDictionary(g => g.Key, g => g.Items, StringComparer.Ordinal);
        var others = new List<T>();
        foreach (var row in rows)
        {
            var found = false;
            foreach (var key in (facet.Values.GetValueOrDefault(id(row)) ?? []).Distinct(StringComparer.Ordinal))
            {
                if (byKey.TryGetValue(key, out var items))
                {
                    items.Add(row);
                    found = true;
                }
            }

            if (!found)
            {
                others.Add(row);
            }
        }

        return [.. groups.Select(g => (g.Label, g.Items)).Append((Loc.Get(language, Text.GroupOther), others)).Where(g => g.Item2.Count > 0)];
    }

    private static List<T> Flatten<T>(IEnumerable<(string Label, List<T> Items)> groups, Func<string, T> header)
        => [.. groups.SelectMany(g => g.Items.Prepend(header(Counted(g.Label, g.Items.Count))))];
}

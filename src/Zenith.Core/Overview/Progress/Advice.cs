using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Search;
using Zenith.Core.Outfits;

namespace Zenith.Core.Overview;

/// <summary>Spec F39: the kinds of advice, in display order (R-405).</summary>
public enum AdviceKind : byte
{
    Learn,
    CompleteOutfit,

    /// <summary>R-1240.</summary>
    DoQuest,

    /// <summary>R-1770.</summary>
    Buy,
    StoreArmoire,

    /// <summary>R-1390.</summary>
    MoveToArmoire,
    StoreDresser,
    Dispose,
}

/// <summary>R-400, R-407: the places examined, in location order. Saved by number: append only.</summary>
public enum AdviceSource : byte
{
    Bags,
    Armory,
    Equipped,
    Saddlebag,
    Retainers,

    /// <summary>R-1390: examined on its own, only for what the armoire takes.</summary>
    Dresser,
}

/// <summary>R-404: a way to get rid of an item.</summary>
public enum Disposal : byte
{
    Market,
    Vendor,
    GrandCompany,
    Discard,
}

/// <summary>R-401: a collectible an item unlocks; <see cref="Owned"/> is null when unknown.</summary>
public sealed record UnlockTarget(CollectibleKind Kind, uint Id, string Name, bool? Owned);

/// <summary>R-1240: a quest and what it surely gives, its coffers opened.</summary>
public sealed record QuestOffer(uint Id, string Name, uint Icon, IReadOnlySet<uint> Items);

/// <summary>R-404: what the game allows to do with an item.</summary>
public sealed record DisposalFacts(bool Marketable, bool Sellable, bool GrandCompany);

/// <summary>R-402: the outfit a piece belongs to, with its owned and counted pieces.</summary>
public sealed record AdviceSet(uint SetId, string Name, int Owned, int Total);

/// <summary>Spec F39: one piece of advice about a held item.</summary>
public sealed record Advice(
    uint ItemId,
    AdviceKind Kind,
    IReadOnlyList<AdviceSource> Locations,
    IReadOnlyList<UnlockTarget> Unlocks,
    AdviceSet? Set,
    IReadOnlyList<Disposal> Disposals)
{
    /// <summary>R-412: applying it advances the collection (a new collectible, a completed outfit).</summary>
    public bool Advances { get; init; }

    /// <summary>R-1240: the quest to do, null for an item.</summary>
    public QuestOffer? Quest { get; init; }

    /// <summary>R-1770: where to buy it, null for the others.</summary>
    public ShopOffer? Offer { get; init; }

    /// <summary>R-414: the names of the retainers holding the item, alphabetical; empty when unknown.</summary>
    public IReadOnlyList<string> RetainerNames { get; init; } = [];
}

/// <summary>Spec F39 inputs: what the player holds and what the items are.</summary>
public sealed record AdviceInput(
    OwnershipSnapshot Holdings,
    Func<uint, IReadOnlyList<UnlockTarget>> UnlocksOf,
    IReadOnlyList<SetProgress> Sets,
    IReadOnlySet<uint> ArmoireItems,
    Func<uint, DisposalFacts> FactsOf)
{
    /// <summary>R-407: the examined sources; every one but the equipped items by default.</summary>
    public IReadOnlySet<AdviceSource>? Included { get; init; }

    /// <summary>R-408: leaves out the items of the saved gearsets (off by default).</summary>
    public bool SkipGearsetItems { get; init; }

    /// <summary>R-409: the retainers source examines their inventories only (off by default).</summary>
    public bool SkipRetainerGear { get; init; }
}

/// <summary>Spec F39.</summary>
public static class Advisor
{
    /// <summary>R-407: the sources examined by default.</summary>
    public static readonly IReadOnlySet<AdviceSource> DefaultSources = new HashSet<AdviceSource>
    {
        AdviceSource.Bags, AdviceSource.Armory, AdviceSource.Saddlebag, AdviceSource.Retainers, AdviceSource.Dresser,
    };

    /// <summary>R-406: the ownership source an examined source is read from, for the unread warning.</summary>
    public static OwnershipSource? OwnershipOf(AdviceSource source) => source switch
    {
        AdviceSource.Saddlebag => OwnershipSource.Saddlebag,
        AdviceSource.Retainers => OwnershipSource.Retainers,
        AdviceSource.Dresser => OwnershipSource.Dresser,
        _ => null,
    };

    /// <summary>R-400 to R-404: one advice per held item that deserves one, by kind then item id.</summary>
    public static IReadOnlyList<Advice> Build(AdviceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var holdings = input.Holdings;
        var piecesOf = new Dictionary<uint, List<(SetProgress Set, PieceProgress Piece)>>();
        foreach (var set in input.Sets)
        {
            foreach (var piece in set.Pieces)
            {
                var id = ItemIds.Normalize(piece.Piece.ItemId);
                if (!piecesOf.TryGetValue(id, out var list))
                {
                    piecesOf[id] = list = [];
                }

                list.Add((set, piece));
            }
        }

        var armoire = input.ArmoireItems.Select(ItemIds.Normalize).ToHashSet();
        var included = input.Included ?? DefaultSources;
        var advices = new List<Advice>();
        var skipGear = input.SkipRetainerGear;
        foreach (var item in Enum.GetValues<AdviceSource>().Where(s => s != AdviceSource.Dresser && included.Contains(s)).SelectMany(source => ItemsOf(holdings, source, skipGear)).Distinct())
        {
            if (input.SkipGearsetItems && holdings.Gearsets.Contains(item))
            {
                continue; // R-408
            }

            var locations = Locations(holdings, item, included, skipGear);
            var unlocks = input.UnlocksOf(item) ?? [];
            if (unlocks.Count > 0)
            {
                if (unlocks.Any(u => u.Owned == false))
                {
                    advices.Add(new Advice(item, AdviceKind.Learn, locations, unlocks, null, []) { Advances = true }); // R-401, R-412
                }
                else if (unlocks.All(u => u.Owned == true))
                {
                    advices.Add(new Advice(item, AdviceKind.Dispose, locations, unlocks, null, Disposals(input.FactsOf(item))));
                }

                continue;
            }

            if (!piecesOf.TryGetValue(item, out var occurrences))
            {
                continue; // R-403
            }

            var best = occurrences
                .OrderByDescending(o => OwnedPieces(o.Set))
                .ThenBy(o => o.Set.Set.SetId)
                .First();
            var shown = new AdviceSet(best.Set.Set.SetId, best.Set.Set.Name, OwnedPieces(best.Set), best.Set.Total);
            var kind = occurrences.Any(o => o.Piece.State is PieceState.Registered or PieceState.InArmoire or PieceState.InDresser or PieceState.InOtherSet)
                ? AdviceKind.Dispose
                : armoire.Contains(item) ? AdviceKind.StoreArmoire
                : occurrences.Any(o => Completes(o.Set)) ? AdviceKind.CompleteOutfit
                : AdviceKind.StoreDresser; // R-402
            if (kind == AdviceKind.CompleteOutfit)
            {
                var completed = occurrences.Where(o => Completes(o.Set)).OrderByDescending(o => OwnedPieces(o.Set)).ThenBy(o => o.Set.Set.SetId).First();
                shown = new AdviceSet(completed.Set.Set.SetId, completed.Set.Set.Name, OwnedPieces(completed.Set), completed.Set.Total);
            }

            var advances = kind is AdviceKind.CompleteOutfit or AdviceKind.StoreArmoire && occurrences.Any(o => Completes(o.Set)); // R-412
            advices.Add(new Advice(item, kind, locations, [], shown, kind == AdviceKind.Dispose ? Disposals(input.FactsOf(item)) : []) { Advances = advances });
        }

        if (included.Contains(AdviceSource.Dresser) && !holdings.UnknownSources.Contains(OwnershipSource.Dresser) && !holdings.UnknownSources.Contains(OwnershipSource.Armoire)) // R-1392
        {
            foreach (var item in holdings.Dresser.Where(armoire.Contains))
            {
                var set = piecesOf.GetValueOrDefault(item)?.Select(o => o.Set).OrderByDescending(OwnedPieces).ThenBy(s => s.Set.SetId).Select(s => new AdviceSet(s.Set.SetId, s.Set.Name, OwnedPieces(s), s.Total)).FirstOrDefault();
                var kept = holdings.Armoire.Contains(item); // R-1391
                advices.Add(new Advice(item, kept ? AdviceKind.Dispose : AdviceKind.MoveToArmoire, [AdviceSource.Dresser], [], set, kept ? Disposals(input.FactsOf(item)) : []));
            }
        }

        return [.. advices
            .Select(a => a.Locations.Contains(AdviceSource.Retainers) ? a with { RetainerNames = RetainerNames(holdings, a.ItemId, skipGear) } : a)
            .OrderBy(a => a.Kind).ThenBy(a => a.ItemId)];
    }

    /// <summary>R-1240: the available quests that give all that an outfit still lacks.</summary>
    public static IReadOnlyList<Advice> Quests(IEnumerable<QuestOffer> offers, IReadOnlyList<SetProgress> sets, Func<uint, bool> available)
    {
        ArgumentNullException.ThrowIfNull(offers);
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(available);
        var lacking = sets.Where(s => s.Completion != CompletionState.Complete)
            .Select(s => (Set: s, Missing: s.Pieces.Where(p => p.Counting == PieceCounting.Counted && p.State == PieceState.Missing).Select(p => ItemIds.Normalize(p.Piece.ItemId)).ToHashSet()))
            .Where(s => s.Missing.Count > 0).ToList();
        return
        [
            .. offers.Where(o => available(o.Id)).DistinctBy(o => o.Id).OrderBy(o => o.Id).SelectMany(o => lacking.Where(s => s.Missing.IsSubsetOf(o.Items))
                .Select(s => new Advice(0, AdviceKind.DoQuest, [], [], new AdviceSet(s.Set.Set.SetId, s.Set.Set.Name, OwnedPieces(s.Set), s.Set.Total), []) { Quest = o, Advances = true })),
        ];
    }

    /// <summary>R-404.</summary>
    public static IReadOnlyList<Disposal> Disposals(DisposalFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var ways = new List<Disposal>();
        if (facts.Marketable)
        {
            ways.Add(Disposal.Market);
        }

        if (facts.Sellable)
        {
            ways.Add(Disposal.Vendor);
        }

        if (facts.GrandCompany)
        {
            ways.Add(Disposal.GrandCompany);
        }

        return ways.Count > 0 ? ways : [Disposal.Discard];
    }

    private static IReadOnlySet<uint> ItemsOf(OwnershipSnapshot holdings, AdviceSource source, bool skipRetainerGear) => source switch
    {
        AdviceSource.Retainers when skipRetainerGear => holdings.RetainerStock,
        AdviceSource.Bags => holdings.Bags,
        AdviceSource.Armory => holdings.Armory,
        AdviceSource.Equipped => holdings.Equipped,
        AdviceSource.Saddlebag => holdings.Saddlebag,
        _ => holdings.Retainers,
    };

    private static IReadOnlyList<AdviceSource> Locations(OwnershipSnapshot holdings, uint item, IReadOnlySet<AdviceSource> included, bool skipRetainerGear)
        => [.. Enum.GetValues<AdviceSource>().Where(source => source != AdviceSource.Dresser && included.Contains(source) && ItemsOf(holdings, source, skipRetainerGear).Contains(item))];

    /// <summary>R-414.</summary>
    private static IReadOnlyList<string> RetainerNames(OwnershipSnapshot holdings, uint item, bool skipGear)
        => [.. holdings.RetainerHoldings
            .Where(h => !string.IsNullOrWhiteSpace(h.Name) && (h.Stock.Contains(item) || (!skipGear && h.Gear.Contains(item))))
            .Select(h => h.Name!)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.CurrentCultureIgnoreCase)];

    private static int OwnedPieces(SetProgress set)
        => set.Pieces.Count(p => p.Counting == PieceCounting.Counted && p.State != PieceState.Missing);

    /// <summary>R-402: a set not yet complete whose counted pieces are all owned somewhere.</summary>
    private static bool Completes(SetProgress set)
        => set.Completion != CompletionState.Complete && set.Total > 0 && OwnedPieces(set) == set.Total;
}

/// <summary>Spec R-405: the lines of the recommendations tab.</summary>
/// <summary>R-442: a category of the filters: outfit pieces (no kind) or the items unlocking a kind of collectible.</summary>
public readonly record struct AdviceCategory(CollectibleKind? Kind)
{
    public static AdviceCategory Outfit => new(null);

    public static AdviceCategory Of(CollectibleKind kind) => new(kind);

    public bool Matches(Advice advice) => Kind is { } kind ? advice.Unlocks.Any(u => u.Kind == kind) : advice.Set is not null;
}

/// <summary>Spec R-442, R-443: the filters of the recommendations; a null value keeps everything.</summary>
public sealed record AdviceFilter(AdviceKind? Kind = null, AdviceCategory? Category = null, AdviceSource? Location = null, bool AdvancesOnly = false)
{
    public static AdviceFilter None { get; } = new();

    public bool Matches(Advice advice)
    {
        ArgumentNullException.ThrowIfNull(advice);
        return (Kind is not { } kind || advice.Kind == kind)
               && (Category is not { } category || category.Matches(advice))
               && (Location is not { } location || advice.Locations.Contains(location))
               && (!AdvancesOnly || advice.Advances);
    }

    /// <summary>R-443: the categories present (outfit pieces first, then the kinds in order), plus the chosen one.</summary>
    public static IReadOnlyList<AdviceCategory> Categories(IReadOnlyList<Advice> advices, AdviceCategory? selected)
    {
        ArgumentNullException.ThrowIfNull(advices);
        var present = new HashSet<AdviceCategory>();
        foreach (var advice in advices)
        {
            if (advice.Set is not null)
            {
                present.Add(AdviceCategory.Outfit);
            }

            foreach (var unlock in advice.Unlocks)
            {
                present.Add(AdviceCategory.Of(unlock.Kind));
            }
        }

        if (selected is { } chosen)
        {
            present.Add(chosen);
        }

        return [.. present.OrderBy(c => c.Kind is null ? -1 : (int)c.Kind.Value)];
    }
}

public static class AdviceRows
{
    public static Text Title(AdviceKind kind) => kind switch
    {
        AdviceKind.Learn => Text.AdviceLearn,
        AdviceKind.CompleteOutfit => Text.AdviceCompleteOutfit,
        AdviceKind.DoQuest => Text.AdviceDoQuest,
        AdviceKind.Buy => Text.AdviceBuy,
        AdviceKind.StoreArmoire => Text.AdviceStoreArmoire,
        AdviceKind.MoveToArmoire => Text.AdviceMoveToArmoire,
        AdviceKind.StoreDresser => Text.AdviceStoreDresser,
        _ => Text.AdviceDispose,
    };

    public static Text Label(Disposal disposal) => disposal switch
    {
        Disposal.Market => Text.DisposalMarket,
        Disposal.Vendor => Text.DisposalVendor,
        Disposal.GrandCompany => Text.DisposalGrandCompany,
        _ => Text.DisposalDiscard,
    };

    public static Text Label(AdviceSource source) => source switch
    {
        AdviceSource.Bags => Text.SourceInventory,
        AdviceSource.Armory => Text.SourceArmory,
        AdviceSource.Equipped => Text.SourceEquipped,
        AdviceSource.Saddlebag => Text.SourceSaddlebag,
        AdviceSource.Dresser => Text.SourceDresser,
        _ => Text.SourceRetainers,
    };

    /// <summary>R-405: the tab title, with the number of recommendations when there are some.</summary>
    public static string TabTitle(int count, Language language)
        => count > 0 ? $"{Loc.Get(language, Text.TabAdvice)} ({count.ToString(CultureInfo.InvariantCulture)})" : Loc.Get(language, Text.TabAdvice);

    /// <summary>R-405: locations; collectible or outfit; disposal.</summary>
    public static string Detail(Advice advice, Func<CollectibleKind, string> kindTitle, Language language)
    {
        ArgumentNullException.ThrowIfNull(advice);
        ArgumentNullException.ThrowIfNull(kindTitle);
        var parts = new List<string> { Where(advice, language), advice.Offer?.Price ?? string.Empty };
        parts.AddRange(advice.Unlocks.Select(u => $"{kindTitle(u.Kind)} : {u.Name}"));
        if (advice.Set is { } set)
        {
            parts.Add(Loc.Format(language, Text.AdviceSetCount, set.Name, set.Owned, set.Total));
        }

        if (advice.Disposals.Count > 0)
        {
            parts.Add(string.Join(" / ", advice.Disposals.Select(d => Loc.Get(language, Label(d)))));
        }

        return string.Join("; ", parts.Where(p => p.Length > 0));
    }

    /// <summary>R-900: the same, in the columns of <see cref="RowCells.Advice"/>.</summary>
    public static IReadOnlyList<string> Cells(Advice advice, Func<CollectibleKind, string> kindTitle, Language language)
    {
        ArgumentNullException.ThrowIfNull(advice);
        ArgumentNullException.ThrowIfNull(kindTitle);
        List<string> collections = [.. advice.Unlocks.Select(u => kindTitle(u.Kind)).Distinct(StringComparer.Ordinal)];
        List<string> details = [.. advice.Offer is { } offer ? [offer.Price] : Array.Empty<string>(), .. advice.Unlocks.Select(u => u.Name)];
        if (advice.Set is { } set)
        {
            collections.Add(Loc.Get(language, Text.ColumnOutfit));
            details.Add(Loc.Format(language, Text.AdviceSetCount, set.Name, set.Owned, set.Total));
        }

        if (advice.Disposals.Count > 0)
        {
            details.Add(string.Join(" / ", advice.Disposals.Select(d => Loc.Get(language, Label(d)))));
        }

        return [advice.Quest is not null ? Loc.Get(language, Text.OriginQuest) : Where(advice, language), string.Join(", ", collections), string.Join("; ", details)];
    }

    /// <summary>R-1770: the seller and the zone of what is bought, else the places that hold the item.</summary>
    private static string Where(Advice advice, Language language) => advice.Offer is { } offer
        ? string.Join(", ", new[] { offer.Seller, offer.Zone }.Where(t => !string.IsNullOrWhiteSpace(t)))
        : string.Join(", ", advice.Locations.Select(l => Location(advice, l, language)));

    /// <summary>R-413, R-414: a capitalised source, retainers named when known.</summary>
    private static string Location(Advice advice, AdviceSource source, Language language)
    {
        var label = Loc.Get(language, Label(source));
        label = label.Length == 0 ? label : char.ToUpper(label[0], CultureInfo.CurrentCulture) + label[1..];
        return source == AdviceSource.Retainers && advice.RetainerNames.Count > 0 ? $"{label} ({string.Join(", ", advice.RetainerNames)})" : label;
    }

    /// <summary>R-405, R-410: a header per kind ("title (n)"), then its items by name; <paramref name="search"/> keeps the matching ones.</summary>
    public static IReadOnlyList<ItemRow> Rows(
        IReadOnlyList<Advice> advices, Func<uint, string> nameOf, Func<uint, uint> iconOf, Func<CollectibleKind, string> kindTitle, Language language, string? search = null, AdviceFilter? filter = null, OtherNames? others = null)
    {
        ArgumentNullException.ThrowIfNull(advices);
        if (filter is not null && filter != AdviceFilter.None)
        {
            advices = [.. advices.Where(filter.Matches)]; // R-443
        }

        ArgumentNullException.ThrowIfNull(nameOf);
        ArgumentNullException.ThrowIfNull(iconOf);
        var rows = new List<ItemRow>();
        foreach (var group in Lines(advices, nameOf, iconOf, kindTitle, language, search, others).GroupBy(l => l.Kind).OrderBy(g => g.Key))
        {
            var items = group.Select(l => l.Row).ToList();
            rows.Add(new ItemRow(0, 0, $"{Loc.Get(language, Title(group.Key))} ({items.Count.ToString(CultureInfo.InvariantCulture)})", RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true });
            rows.AddRange(items.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Id));
        }

        return rows;
    }

    private static IEnumerable<(AdviceKind Kind, ItemRow Row)> Lines(
        IReadOnlyList<Advice> advices, Func<uint, string> nameOf, Func<uint, uint> iconOf, Func<CollectibleKind, string> kindTitle, Language language, string? search, OtherNames? others)
    {
        var text = search?.Trim() ?? string.Empty;
        foreach (var advice in advices)
        {
            var row = new ItemRow(advice.ItemId, iconOf(advice.ItemId), nameOf(advice.ItemId), RowStatus.Unknown, Detail(advice, kindTitle, language), string.Empty) { ItemId = advice.ItemId, Advances = advice.Advances, Cells = Cells(advice, kindTitle, language) };
            if (advice.Quest is { } quest)
            {
                row = row with { Id = quest.Id, Icon = quest.Icon, Name = quest.Name, Quest = quest.Id };
            }

            if (text.Length == 0
                || row.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || row.Sources.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || (others is not null && TextSearch.Clean(text) is var asked && (others.HasItem(row.ItemId, asked) || others.Has(CollectibleKind.Quest, row.Quest, asked)))) // R-1440
            {
                yield return (advice.Kind, row);
            }
        }
    }
}

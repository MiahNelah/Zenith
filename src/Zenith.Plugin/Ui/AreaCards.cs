using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Game;

namespace Zenith.Ui;

/// <summary>R-1449: what a zone gives.</summary>
internal sealed record AreaLines(IReadOnlySet<uint> Outfits, IReadOnlySet<(CollectibleKind Kind, uint Id)> Lines);

/// <summary>Spec R-1182, R-1183: the page of a zone.</summary>
internal sealed class AreaCards(GameDataCatalog catalog, QuestCards states)
{
    private readonly Dictionary<uint, IReadOnlyList<(string Person, IReadOnlyList<(string Shop, IReadOnlyList<(uint Item, Origin Price)> Goods)> Shelves)>> shops = []; // asked several times for each page
    private readonly Dictionary<uint, (IReadOnlyList<uint> Gathered, IReadOnlyList<uint> Fished)> harvests = [];
    private readonly Lazy<IReadOnlyList<AreaRow>> all = new(() => [.. catalog.Areas.Values.SelectMany(a => a.Details.Values)]);

    private const uint Gangos = 915; // TerritoryType: Delubrum Reginae opens from there

    private readonly Dictionary<string, IReadOnlyList<AreaPage>> pages = [];

    /// <summary>R-1222: the categories that at least one zone of the content has.</summary>
    public IReadOnlyList<AreaPage> PagesOf(AreaRow area)
    {
        if (!pages.TryGetValue(area.Group, out var known))
        {
            var zones = all.Value.Where(a => a.Group == area.Group).ToList();
            pages[area.Group] = known = [.. Enum.GetValues<AreaPage>().Where(p => zones.Exists(z => p == AreaPage.Goods ? Sells(z) : p == AreaPage.Quests ? QuestsOf(z).Count > 0 /* not what is hidden now: this is kept */ : InfoPages.Useful(Rows(z, p))))];
        }

        return known;
    }

    /// <summary>Without making the lines, which may be thousands.</summary>
    public bool Sells(AreaRow area) => ShopsOf(area).Any(p => p.Shelves.Any(s => s.Goods.Count > 0));

    public required Func<uint, LootItem?> Single { get; init; }

    public required Func<uint, bool> HidesQuest { get; init; }

    public required Func<uint, QuestState?> QuestStateOf { get; init; }

    public OutfitView? Outfits { get; init; }

    public IReadOnlyList<QuestInfoRow> Fixed(AreaRow area)
        => Areas.Fixed(
            area,
            L.Category(area.Group),
            QuestStateOf(area.Quest),
            [.. area.Group != Areas.Bozja ? [] : catalog.Raids.Details.Values.Where(d => d.Public && (string.IsNullOrEmpty(d.Place) ? area.Id == Gangos : d.Place == area.Name)).Select(d => (d.Id, Names.Capitalize(d.Name) ?? string.Empty, states.State((CollectibleKind.Raid, d.Id))))],
            L.Language);

    public IReadOnlyList<QuestInfoRow> Rows(AreaRow area, AreaPage page)
    {
        var name = area.Name ?? string.Empty;
        return page switch
        {
            AreaPage.Collections => Areas.Sections(name, Obtained(area)),
            AreaPage.Goods => Merchants.Rows(name, Areas.Shelves(ShopsOf(area).Select(p => (p.Person, (IReadOnlyList<Shelf>)[.. p.Shelves.Select(Priced)]))), L.Language),
            AreaPage.Prizes => PrizesOf(area, name),
            AreaPage.Gathering => HarvestOf(area, name),
            AreaPage.Quests => Npcs.Quests(name, Npcs.Without(new NpcRow(area.Id, name) { Quests = QuestsOf(area) }, HidesQuest), L.Language, QuestStateOf),
            AreaPage.Spots => SpotMap.Rows(name, SpotsOf(area), L.Language),
            _ => Areas.Sections(name, [(string.Empty, [.. PeopleOf(area).Select(p => new QuestInfoRow(string.Empty, string.IsNullOrWhiteSpace(p.Title) ? p.Name! : $"{p.Name} ({p.Title.Trim()})") { Inside = new InfoTarget(InfoKind.Merchant, p.Id) })])]),
        };
    }

    public static uint IconOf(NpcRow person) => person.Roles.HasFlag(NpcRoles.Merchant) ? SpotMap.Merchant : SpotMap.Person;

    /// <summary>R-1234: everything of the other categories whose place is known.</summary>
    private IEnumerable<MapSpot> SpotsOf(AreaRow area)
    {
        bool Here(QuestPlace? place) => place is { } at && area.Territories.Contains(at.Territory);
        _ = HarvestOf(area, string.Empty); // makes the lists
        var (gathered, fished) = harvests[area.Id];
        return PeopleOf(area).SelectMany(p => p.Places.Where(a => Here(a.Place)).Select(a => new MapSpot(a.Place, p.Name ?? string.Empty, IconOf(p)) { Inside = new InfoTarget(InfoKind.Merchant, p.Id) }))
            .Concat(QuestsOf(area).Select(q => new MapSpot(q.Place, q.Name, SpotMap.Quest) { Quest = q.Id }))
            .Concat(catalog.Fates.Details.Values.Where(f => f.Zone == area.Name).Select(f => new MapSpot(f.Place, f.Name ?? string.Empty, SpotMap.Fate) { Inside = new InfoTarget(InfoKind.Fate, f.Id) }))
            .Concat(gathered.Concat(fished).Distinct().SelectMany(i => catalog.Origins.Of(i).Where(o => o.Kind is OriginKind.Gathering or OriginKind.Fishing && Here(o.Place))
                .Select(o => new MapSpot(o.Place, Single(i)?.Name ?? string.Empty, o.Kind == OriginKind.Fishing || o.Icon == 0 ? SpotMap.Fishing : o.Icon) { Inside = new InfoTarget(InfoKind.Item, i) })));
    }

    /// <summary>Those who do something first.</summary>
    private IEnumerable<NpcRow> PeopleOf(AreaRow area)
        => catalog.Npcs.Details.Values.Where(p => p.Places.Any(a => a.Place is { } at ? area.Territories.Contains(at.Territory) : a.Zone == area.Name))
            .OrderBy(p => p.Roles == NpcRoles.None).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase);

    private Shelf Priced((string Shop, IReadOnlyList<(uint Item, Origin Price)> Goods) shop)
        => new(shop.Shop, [.. shop.Goods.Select(g => (Item: Single(g.Item), g.Price)).Where(g => g.Item is not null).Select(g => new Good(g.Item!, g.Price))]);

    private IReadOnlyList<(string Person, IReadOnlyList<(string Shop, IReadOnlyList<(uint Item, Origin Price)> Goods)> Shelves)> ShopsOf(AreaRow area)
    {
        if (!shops.TryGetValue(area.Id, out var known))
        {
            // Only the numbers of a person that are in the zone: he may sell something else elsewhere.
            shops[area.Id] = known = [.. PeopleOf(area).Where(p => p.Roles.HasFlag(NpcRoles.Merchant)).Select(p => (p.Name!, (IReadOnlyList<(string, IReadOnlyList<(uint, Origin)>)>)
                [.. p.Ids.Where(id => catalog.Origins.Merchant(id) is not { Place: { } at } || area.Territories.Contains(at.Territory)).SelectMany(catalog.Origins.SoldBy)]))];
        }

        return known;
    }

    /// <summary>R-1184.</summary>
    private IEnumerable<(string Title, IReadOnlyList<QuestInfoRow> Rows)> Obtained(AreaRow area)
    {
        return Known?.Invoke(area.Id) is { } known
            ? ObtainedFrom(e => known.Outfits.Contains(e.Set.SetId), (kind, e) => known.Lines.Contains((kind, e.Item.Id)))
            : ObtainedFrom(source => Areas.Has(area, source, all.Value));
    }

    /// <summary>R-1951: what the collections say it gives, as items; without a state when it is not followed.</summary>
    /// <param name="hides">What is not to be shown: an outfit, or a line of a tab.</param>
    public IReadOnlyList<LootItem> Collected(AreaRow area, Func<WishLink, bool> hides)
    {
        LootItem? Of(QuestInfoRow row)
        {
            if (row.State is not { } known || hides(known.Link))
            {
                return null;
            }

            var state = known.Status == RowStatus.Unknown ? null : known;
            var item = row.ItemId == 0 ? null : Single(row.ItemId);
            if (item is not null)
            {
                return item with { Kind = known.Link.Section == Sections.Outfit ? InfoKind.Outfit : InfoKind.Item, State = state };
            }

            return row.Icon != 0 && known.Link.Item != 0 && Enum.TryParse<CollectibleKind>(known.Link.Section, out var tab)
                ? new LootItem(known.Link.Item, known.Link.Search ?? string.Empty, row.Icon, false, state) { Kind = InfoKind.Sources, Hint = known.Link.Search ?? string.Empty, Line = new InfoTarget(InfoKind.Sources, known.Link.Item, tab) }
                : null;
        }

        return [.. Obtained(area).SelectMany(s => s.Rows).Select(Of).OfType<LootItem>()];
    }

    /// <summary>R-1951: what its raids, FATEs and coffers give.</summary>
    public IReadOnlyList<LootPart> Parts(AreaRow area) =>
    [
        .. catalog.Raids.Details.Values.Where(d => d.Public && d.Place == area.Name).Select(d => new LootPart(Names.Capitalize(d.Name) ?? string.Empty, [.. catalog.LootOf(d).SelectMany(g => g.Items)])),
        new(L.T(Text.TabFates), [.. catalog.Fates.Details.Values.Where(f => f.Zone == area.Name).SelectMany(f => f.Items).Select(i => i.Id)]),
        .. catalog.Origins.Games.Values.Where(g => g.Field is { } field && area.Territories.Contains(field.Territory)).OrderBy(g => g.Id).Select(g => new LootPart(L.T(g.Field!.Kind), [.. g.Tiers.SelectMany(t => t.Items).Select(p => p.Item)])),
    ];

    /// <summary>R-1367: how much of it is obtained, null when nothing is followed.</summary>
    public (int Owned, int Total)? Count(AreaRow area) => CraftRecipes.Opened(Obtained(area).SelectMany(s => s.Rows).Select(r => r.State));

    /// <summary>R-1641: the same for several zones, what two of them give being counted once.</summary>
    public (int Owned, int Total)? Count(IReadOnlyList<AreaRow> zones)
        => CraftRecipes.Opened(zones.SelectMany(Obtained).SelectMany(s => s.Rows).Select(r => r.State).OfType<QuestState>().DistinctBy(s => (s.Link.Section, s.Link.SetId, s.Link.Item, s.Link.Search)));

    /// <summary>The outfits, then the lines of the collections, whose source is one of these.</summary>
    public IReadOnlyList<(string Title, IReadOnlyList<QuestInfoRow> Rows)> ObtainedFrom(Func<Core.Sources.SetSource, bool> source)
        => ObtainedFrom(e => e.Sources.Any(source), (_, e) => e.Sources.Any(source));

    /// <summary>R-1449: what a zone gives according to the client's language; null in this language.</summary>
    public Func<uint, AreaLines?>? Known { get; init; }

    /// <summary>R-1449: null for an unknown zone.</summary>
    public AreaLines? LinesOf(uint zone)
    {
        if (all.Value.FirstOrDefault(a => a.Id == zone) is not { } area)
        {
            return null;
        }

        bool Has(Core.Sources.SetSource source) => Areas.Has(area, source, all.Value);
        return new AreaLines((Outfits?.View.Entries ?? []).Where(e => e.Sources.Any(Has)).Select(e => e.Set.SetId).ToHashSet(), states.LinesFrom(Has).ToHashSet());
    }

    private IReadOnlyList<(string Title, IReadOnlyList<QuestInfoRow> Rows)> ObtainedFrom(Func<Core.Outfits.SetEntry, bool> outfit, Func<CollectibleKind, CollectibleEntry, bool> line)
    {
        var tabs = states.ObtainedFrom(line);
        return Outfits is not { } outfits ? tabs : [(OutfitView.Title, [.. outfits.View.Entries.Where(e => outfit(e) && !states.LeavesOut(e.Set.SetId)).Select(e => new QuestInfoRow(string.Empty, e.Set.Name)
        {
            Icon = outfits.IconOf(e.Set.SetId),
            ItemId = e.Set.SetId,
            State = OutfitState(outfits, e.Set.SetId),
        })]), .. tabs];
    }

    public static QuestState OutfitState(OutfitView outfits, uint set)
    {
        var status = !outfits.Follows || !outfits.Known ? RowStatus.Unknown : outfits.IsObtained(set) ? RowStatus.Owned : RowStatus.Missing;
        return new QuestState(status, status == RowStatus.Unknown ? string.Empty : L.T(status == RowStatus.Owned ? Text.Owned : Text.Missing), new WishLink(Sections.Outfit, set, null));
    }

    /// <summary>The coffers and games of the zone, then its FATEs with a known loot.</summary>
    private IReadOnlyList<QuestInfoRow> PrizesOf(AreaRow area, string name)
    {
        var games = catalog.Origins.Games.Values
            .Where(g => g.Field is { } field ? area.Territories.Contains(field.Territory) : catalog.Origins.Merchant(g.Npc)?.Place is { } at && area.Territories.Contains(at.Territory))
            .OrderBy(g => g.Id).Select(g => (g, L.T(g.Field?.Kind ?? (g.Type == Prizes.KupoOfFortune ? Text.PrizeKupo : Text.PrizeCosmic)))).ToList();
        return
        [
            .. Prizes.Kept(name, games, i => states.LeavesOut(i) ? null : Single(i), L.Language),
            .. Areas.Sections(name, [(L.T(Text.TabFates), [.. catalog.Fates.Details.Values.Where(f => f.Zone == area.Name).OrderBy(f => f.Level).ThenBy(f => f.Id)
                .Select(f => new QuestInfoRow(string.Empty, f.Name ?? string.Empty) { Icon = f.Icon, Inside = new InfoTarget(InfoKind.Fate, f.Id), Place = f.Place })])]).Skip(1),
        ];
    }

    private IReadOnlyList<QuestInfoRow> HarvestOf(AreaRow area, string name)
    {
        if (!harvests.TryGetValue(area.Id, out var known))
        {
            harvests[area.Id] = known = catalog.Origins.HarvestOf(area.Territories);
        }

        IReadOnlyList<QuestInfoRow> Lines(IReadOnlyList<uint> items) => [.. items.Select(Single).OfType<LootItem>().Select(Merchants.Line)];
        return Areas.Sections(name, [(L.T(Text.OriginGathering), Lines(known.Gathered)), (L.T(Text.OriginFishing), Lines(known.Fished))]);
    }

    private IReadOnlyList<NpcQuest> QuestsOf(AreaRow area) => catalog.AreaQuests.GetValueOrDefault(area.Id) ?? [];
}

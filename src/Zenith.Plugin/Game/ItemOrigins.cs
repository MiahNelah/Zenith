using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Search;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>
/// Spec F64: every known way to get an item, from the sheets and the embedded files. The index is made once;
/// the texts, and the places of the merchants, when they are asked for.
/// </summary>
internal sealed class ItemOrigins
{
    private IDataManager data; // changed only by In
    private readonly IReadOnlyList<DutyRow> duties;
    private readonly IReadOnlyDictionary<uint, FateRow> fates;
    private readonly VoyageCatalog voyages;
    private readonly Dictionary<uint, List<Way>> ways = [];
    private readonly Dictionary<uint, List<(OriginKind Kind, uint Source, SalvageResult Result)>> salvaged = []; // R-741: a crystal comes from thousands of items
    private readonly Lazy<Dictionary<uint, uint>> tomestones;
    private Lazy<MerchantPlaces> merchants;
    private readonly Task<MerchantPlaces> reading;
    private readonly Lazy<HashSet<uint>> tribal;
    private readonly Lazy<IReadOnlySet<uint>> openShops; // R-1893

    /// <param name="duties">Those of the tabs, in the order to show.</param>
    /// <param name="people">Being read: half a second.</param>
    public ItemOrigins(
        IDataManager data, VoyageCatalog voyages, Supplement supplement, Salvage salvage, IReadOnlyDictionary<uint, IReadOnlyList<LootGroup>> loot, IReadOnlyList<PrizeGame> prizes, IReadOnlyList<DutyRow> duties, IReadOnlyDictionary<uint, FateRow> fates, Task<MerchantPlaces> people)
    {
        this.data = data;
        this.duties = duties;
        this.voyages = voyages;
        this.fates = fates;
        Supplement = supplement;
        Salvage = salvage;
        AddSalvage(OriginKind.Desynthesis, salvage.Desynthesis, i => i.Desynth > 0);
        AddSalvage(OriginKind.Reduction, salvage.Reduction, i => i.AetherialReduce > 0);
        Loot = loot;
        goods = new(ReadGoods);
        tomestones = new(() => data.GetExcelSheet<TomestonesItem>().Where(t => t.Tomestones.RowId != 0).GroupBy(t => t.Tomestones.RowId).ToDictionary(g => g.Key, g => g.First().Item.RowId));
        reading = people;
        openShops = new(() => Core.Overview.Purchases.OpenShops(data.GetExcelSheet<FateShop>().Select(f => (IReadOnlyList<uint>)[.. f.SpecialShop.Select(s => s.RowId)])));
        tribal = new(() => [.. data.GetExcelSheet<BeastTribe>().Select(t => t.CurrencyItem.RowId).Where(i => i != 0)]);
        merchants = new(() => people.GetAwaiter().GetResult());
        Games = prizes.ToDictionary(g => g.Id);
        AddDuties(loot);
        AddPrizes();
        AddSupplement(supplement);
        foreach (var (sector, drop) in voyages.Data.Drops.Where(d => voyages.Details.ContainsKey(d.Key)).SelectMany(d => d.Value.Select(i => (d.Key, i)))) // R-1330
        {
            Add(drop.Item, new Way(OriginKind.Voyage, sector));
        }

        AddRecipesAndHarvests();
        AddWorkshop();
        AddMateria();
        AddShops();
        AddExchangedCoffers();
        AddQuests();
        AddLeves();
    }

    /// <summary>R-1483: the same ways, told in another language.</summary>
    public ItemOrigins In(IDataManager language)
    {
        var made = (ItemOrigins)MemberwiseClone();
        (made.data, made.merchants) = (language, new Lazy<MerchantPlaces>(() => merchants.Value.In(language)));
        return made;
    }

    public Supplement Supplement { get; }

    /// <summary>R-1150.</summary>
    public IReadOnlyDictionary<uint, PrizeGame> Games { get; }

    /// <summary>R-743.</summary>
    public Salvage Salvage { get; }

    public IReadOnlyDictionary<uint, IReadOnlyList<LootGroup>> Loot { get; }

    private readonly Lazy<IReadOnlyDictionary<uint, IReadOnlyList<uint>>> goods; // R-1850: currency → what it buys

    /// <summary>R-1850: what the shops give for these currencies.</summary>
    public IEnumerable<uint> BoughtWith(IReadOnlyList<uint> currencies) => currencies.SelectMany(c => goods.Value.GetValueOrDefault(c) ?? []);

    private Dictionary<uint, IReadOnlyList<uint>> ReadGoods()
    {
        var wanted = DungeonRewards.All.SelectMany(d => d.Currencies).ToHashSet();
        return data.GetExcelSheet<SpecialShop>().SelectMany(shop => shop.Item.SelectMany(line => line.ItemCosts
                .Where(c => c.CurrencyCost != 0 && wanted.Contains(c.ItemCost.RowId))
                .SelectMany(c => line.ReceiveItems.Where(r => r.Item.RowId != 0).Select(r => (Currency: c.ItemCost.RowId, Item: r.Item.RowId)))))
            .GroupBy(g => g.Currency).ToDictionary(g => g.Key, g => (IReadOnlyList<uint>)[.. g.Select(i => i.Item).Distinct()]);
    }

    /// <summary><see cref="A"/>, <see cref="B"/>: what the kind needs; <see cref="Coffer"/>: the coffer that holds the item, 0 for none.</summary>
    private readonly record struct Way(OriginKind Kind, uint A = 0, uint B = 0, uint Coffer = 0);

    /// <summary>R-691.</summary>
    public IEnumerable<OriginKind> KindsOf(uint item)
        => (ways.TryGetValue(item, out var found) ? found.Select(w => w.Kind) : []).Concat(salvaged.TryGetValue(item, out var from) ? from.Select(f => f.Kind).Distinct() : []);

    /// <summary>R-2313: every item with a known way.</summary>
    public IReadOnlyCollection<uint> Items => ways.Keys;

    /// <summary>R-694: every way, the merchants whose place is known first.</summary>
    public IReadOnlyList<Origin> Of(uint item)
        => [.. !ways.TryGetValue(item, out var found) ? [] : found.OrderBy(w => w.Kind is OriginKind.Shop or OriginKind.Exchange && merchants.Value.Of(w.A)?.Place is null).Select(w => Describe(item, w)).OfType<Origin>()];

    /// <summary>R-1770: false while the merchants are being read; asking for an offer would wait for them.</summary>
    public bool KnowsSellers => reading.IsCompletedSuccessfully;

    /// <summary>R-1770: the counters that sell an item itself, not a coffer that holds it.</summary>
    public IReadOnlyList<ShopOffer> OffersOf(uint item)
        => !ways.TryGetValue(item, out var found) ? [] : [.. found.Where(w => w.Coffer == 0).Select(w => OfferOf(item, w)).OfType<ShopOffer>()];

    /// <summary>R-2502.</summary>
    public Core.Overview.CurrencyKind KindOfCurrency(uint item)
    {
        const byte Purse = 16; // FilterGroup: gil, seals, tomestones
        return data.GetExcelSheet<Item>().GetRowOrDefault(item) is not { } row ? Core.Overview.CurrencyKind.Token
            : row.FilterGroup == Purse || MiscItems.KindOf(row.ItemUICategory.RowId) == CollectibleKind.Currency ? Core.Overview.CurrencyKind.Money
            : row.EquipSlotCategory.RowId != 0 ? Core.Overview.CurrencyKind.Gear
            : Core.Overview.CurrencyKind.Token;
    }

    private ShopOffer? OfferOf(uint item, Way way)
    {
        const uint Gil = 1;
        if (way.Kind is not (OriginKind.Shop or OriginKind.Exchange or OriginKind.Company) || Describe(item, way) is not { } told)
        {
            return null;
        }

        var offer = new ShopOffer(told.Text, [], told.Second, told.Third);
        switch (way.Kind)
        {
            case OriginKind.Shop:
                var price = data.GetExcelSheet<Item>().GetRowOrDefault(item)?.PriceMid ?? 0;
                var line = data.GetSubrowExcelSheet<GilShopItem>().TryGetRow(way.A, out var lines) ? lines.Where(l => l.Item.RowId == item).Select(l => (GilShopItem?)l).FirstOrDefault() : null;
                return line is not { } sold ? null : offer with
                {
                    Price = $"{told.Text} {ItemName(Gil)}",
                    Costs = [(Gil, price)],
                    Quests = [.. sold.QuestRequired.Select(q => q.RowId).Append(data.GetExcelSheet<GilShop>().GetRowOrDefault(way.A)?.Quest.RowId ?? 0).Where(q => q != 0)],
                    Achievement = sold.AchievementRequired.RowId,
                };
            case OriginKind.Exchange:
                var shop = data.GetExcelSheet<SpecialShop>().GetRowOrDefault(way.A)!.Value; // told above
                var entry = shop.Item[(int)way.B];
                (uint Currency, uint Count)[] costs = [.. entry.ItemCosts.Where(c => c.CurrencyCost != 0).Select(c => (Currency(c.ItemCost.RowId, shop.UseCurrencyType), c.CurrencyCost))]; // an unknown currency is never paid
                return offer with
                {
                    Costs = costs,
                    Quests = [.. new[] { entry.Quest.RowId, shop.Quest.RowId }.Where(q => q != 0)],
                    Achievement = entry.AchievementUnlock.RowId,
                    Ranked = costs.Any(c => c.Item1 == Core.Overview.Purchases.Gemstone) && !openShops.Value.Contains(way.A),
                    Tribal = costs.Any(c => tribal.Value.Contains(c.Currency)),
                };
            default:
                var ranks = CompanyRanks(way.B, item, way.A);
                return ranks is not { } rank ? null : offer with { Price = $"{Number(way.A)} {ItemName(FirstSeals + way.B)}", Costs = [(FirstSeals + way.B, way.A)], Company = (way.B, rank) };
        }
    }

    /// <summary>The lowest rank that a Grand Company asks for an item at this price, null when it does not sell it.</summary>
    private int? CompanyRanks(uint company, uint item, uint cost)
    {
        var shelves = data.GetExcelSheet<GCScripShopCategory>().Where(c => c.GrandCompany.RowId == company).Select(c => c.RowId).ToHashSet();
        return data.GetSubrowExcelSheet<GCScripShopItem>().Where(s => shelves.Contains(s.RowId)).SelectMany(s => s).Where(l => l.Item.RowId == item && l.CostGCSeals == cost).Select(l => (int?)l.RequiredGrandCompanyRank.RowId).Min();
    }

    private InfoTarget? SellerOf(uint shop) => merchants.Value.Keeper(shop) is { } npc ? new InfoTarget(InfoKind.Merchant, npc) : null; // R-1031

    /// <summary>R-1296: null when the game does not say who keeps the shop.</summary>
    public UseSeller? KeeperOf(uint shop) => merchants.Value.Keeper(shop) is { } npc && Merchant(npc) is { } at ? new UseSeller(at.Name, at.Zone, new InfoTarget(InfoKind.Merchant, npc)) : null;

    public (string Name, string? Zone, QuestPlace? Place)? Merchant(uint npc) => merchants.Value.Describe(npc);

    /// <summary>R-1030: what a merchant sells, shop by shop.</summary>
    public IReadOnlyList<(string Shop, IReadOnlyList<(uint Item, Origin Price)> Goods)> SoldBy(uint npc) => [.. merchants.Value.ShopsOf(npc).Select(ShelfOf)];

    /// <summary>What a shop sells, whoever keeps it.</summary>
    public (string Shop, IReadOnlyList<(uint Item, Origin Price)> Goods) ShelfOf(uint shop)
    {
        const uint SpecialShops = 0x1B;
        const uint GilShops = 0x04;
        var ways = (shop >> 16) switch
        {
            GilShops => data.GetSubrowExcelSheet<GilShopItem>().TryGetRow(shop, out var lines) ? lines.Select(l => (Item: l.Item.RowId, Way: new Way(OriginKind.Shop, shop))) : [],
            SpecialShops => data.GetExcelSheet<SpecialShop>().GetRowOrDefault(shop) is { } special
                ? special.Item.SelectMany((line, i) => line.ReceiveItems.Select(r => (Item: r.Item.RowId, Way: new Way(OriginKind.Exchange, shop, (uint)i)))) : [],
            _ => CompanyGoods(shop - CompanyShops),
        };
        var name = (shop >> 16) switch
        {
            GilShops => data.GetExcelSheet<GilShop>().GetRowOrDefault(shop)?.Name.ExtractText(),
            SpecialShops => data.GetExcelSheet<SpecialShop>().GetRowOrDefault(shop)?.Name.ExtractText(),
            _ => null,
        };
        return (name ?? string.Empty, [.. ways.Where(w => w.Item != 0).Select(w => (w.Item, Price: Describe(w.Item, w.Way))).Where(w => w.Price is not null).Select(w => (w.Item, w.Price!))]);
    }

    private IEnumerable<(uint Item, Way Way)> CompanyGoods(uint company)
    {
        var shelves = data.GetExcelSheet<GCScripShopCategory>().Where(c => c.GrandCompany.RowId == company).Select(c => c.RowId).ToHashSet();
        return data.GetSubrowExcelSheet<GCScripShopItem>().Where(s => shelves.Contains(s.RowId)).SelectMany(s => s).Select(l => (l.Item.RowId, new Way(OriginKind.Company, l.CostGCSeals, company)));
    }

    /// <summary>R-1183: what is gathered, and fished, in these zones.</summary>
    public (IReadOnlyList<uint> Gathered, IReadOnlyList<uint> Fished) HarvestOf(IReadOnlyCollection<uint> territories)
    {
        var nodes = data.GetExcelSheet<GatheringPoint>().Where(p => territories.Contains(p.TerritoryType.RowId)).Select(p => p.RowId).ToHashSet();
        var spots = data.GetExcelSheet<FishingSpot>().Where(s => territories.Contains(s.TerritoryType.RowId)).Select(s => s.RowId).ToHashSet();
        IReadOnlyList<uint> Items(Func<Way, bool> there) => [.. ways.Where(w => w.Value.Exists(x => there(x))).Select(w => w.Key).Order()];
        return (Items(w => w.Kind == OriginKind.Gathering && nodes.Contains(w.A)), Items(w => w.Kind == OriginKind.Fishing && w.B == 0 && spots.Contains(w.A)));
    }

    /// <summary>R-741: the items that give this one by desynthesis or reduction.</summary>
    public IEnumerable<(uint Source, SalvageResult Result)> SalvagedFrom(uint item, OriginKind kind)
        => salvaged.TryGetValue(item, out var found) ? found.Where(f => f.Kind == kind).Select(f => (f.Source, f.Result)) : [];

    private void AddSalvage(OriginKind kind, IReadOnlyDictionary<uint, IReadOnlyList<SalvageResult>> map, Func<Item, bool> allowed)
    {
        var items = data.GetExcelSheet<Item>();
        foreach (var (source, results) in map)
        {
            if (items.GetRowOrDefault(source) is not { } from || !allowed(from))
            {
                continue;
            }

            foreach (var result in results)
            {
                if (!salvaged.TryGetValue(result.Item, out var list))
                {
                    salvaged[result.Item] = list = [];
                }

                list.Add((kind, source, result));
            }
        }
    }

    private void Add(uint item, Way way)
    {
        if (item == 0)
        {
            return;
        }

        if (!ways.TryGetValue(item, out var list))
        {
            ways[item] = list = [];
        }

        if (!list.Contains(way))
        {
            list.Add(way);
        }
    }

    private const uint FirstSeals = 19; // Item: 20 to 22, by company
    private const uint CompanyShops = 0x160000; // GCShop, then the row of the company
    private const uint Unlisted = 1; // the duty is in no tab
    private const uint FieldCoffer = 2; // R-1154: a game

    private void AddDuties(IReadOnlyDictionary<uint, IReadOnlyList<LootGroup>> loot)
    {
        for (var i = 0; i < duties.Count; i++)
        {
            foreach (var item in Core.Collectibles.Loot.Of(loot, duties[i]).SelectMany(g => g.Items))
            {
                Add(item, new Way(OriginKind.Duty, (uint)i));
            }
        }

        var listed = duties.SelectMany(d => d.Contents.Append(d.Id)).ToHashSet();
        foreach (var (duty, groups) in loot.Where(d => !listed.Contains(d.Key)))
        {
            foreach (var item in groups.SelectMany(g => g.Items))
            {
                Add(item, new Way(OriginKind.Duty, duty, Unlisted));
            }
        }
    }

    /// <summary>R-1150.</summary>
    private void AddPrizes()
    {
        foreach (var game in Games.Values)
        {
            if (game.Field is not null)
            {
                foreach (var item in game.Tiers.SelectMany(t => t.Items).Select(p => p.Item).Distinct())
                {
                    Add(item, new Way(OriginKind.Duty, game.Id, FieldCoffer)); // R-1154
                }

                continue;
            }

            foreach (var tier in game.Tiers)
            {
                foreach (var item in tier.Items.Select(p => p.Item))
                {
                    Add(item, new Way(OriginKind.Prize, game.Id, (uint)tier.Rank));
                }
            }
        }
    }

    /// <summary>R-1151: the name of a game, with its zone.</summary>
    public string NameOf(PrizeGame game) => Prizes.Name(game, game.Field is { } field ? ZoneOf(data.GetExcelSheet<TerritoryType>().GetRowOrDefault(field.Territory)) : Merchant(game.Npc)?.Zone, Ui.L.Language);

    /// <summary>R-1154: every rank that has the item on one line.</summary>
    private Origin? FieldOf(uint item, Way way)
        => Games.TryGetValue(way.A, out var game) && game.Field is { } field
            ? new Origin(way.Kind, ZoneOf(data.GetExcelSheet<TerritoryType>().GetRowOrDefault(field.Territory)) ?? string.Empty)
            {
                Second = $"{Loc.Get(Ui.L.Language, field.Kind)} ({string.Join(", ", game.Tiers.Where(t => t.Items.Any(p => p.Item == item)).Select(t => Prizes.RankLabel(t.Rank, Ui.L.Language)))})",
                Inside = new InfoTarget(InfoKind.Prizes, game.Id),
            }
            : null;

    private Origin? PrizeOf(Way way)
        => Games.TryGetValue(way.A, out var game)
            ? new Origin(way.Kind, NameOf(game))
            {
                Second = Prizes.RankLabel((int)way.B, Ui.L.Language),
                Third = way.Coffer == 0 ? null : ItemName(way.Coffer),
                Inside = new InfoTarget(InfoKind.Prizes, game.Id),
                Place = Merchant(game.Npc)?.Place,
            }
            : null;

    private void AddSupplement(Supplement supplement)
    {
        void Invert(IReadOnlyDictionary<uint, IReadOnlyList<uint>> map, OriginKind kind)
        {
            foreach (var (source, items) in map)
            {
                foreach (var item in items)
                {
                    Add(item, new Way(kind, source));
                }
            }
        }

        // R-691, R-1150: a piece in a coffer found in a duty comes from the duty too, so does one in a coffer that is a prize.
        var found = supplement.Containers.Keys.ToDictionary(c => c, c => ways.TryGetValue(c, out var list) ? list.Where(w => w.Kind is OriginKind.Duty or OriginKind.Prize).ToList() : []);
        foreach (var (coffer, items) in supplement.Containers)
        {
            foreach (var item in items)
            {
                foreach (var way in found[coffer])
                {
                    Add(item, way with { Coffer = coffer });
                }
            }
        }

        Invert(supplement.Containers, OriginKind.Coffer);
        Invert(supplement.Garden, OriginKind.Garden);
        Invert(supplement.Fates.Where(f => fates.ContainsKey(f.Key)).ToDictionary(f => f.Key, f => f.Value), OriginKind.Fate);
        foreach (var (item, monsters) in supplement.Drops)
        {
            foreach (var monster in monsters)
            {
                var places = supplement.Monsters.GetValueOrDefault(monster)?.Count ?? 0;
                for (var i = 0; i < Math.Max(1, places); i++)
                {
                    Add(item, new Way(OriginKind.Monster, monster, (uint)i));
                }
            }
        }

        foreach (var item in supplement.Store)
        {
            Add(item, new Way(OriginKind.Store));
        }
    }

    private void AddRecipesAndHarvests()
    {
        foreach (var recipe in data.GetExcelSheet<Recipe>())
        {
            Add(recipe.ItemResult.RowId, new Way(OriginKind.Craft, recipe.RowId));
        }

        // A place has many nodes with the same content: one of each is enough.
        const uint Placeless = 1;
        var gathered = data.GetExcelSheet<GatheringItem>().Where(g => g.Item.RowId != 0).ToDictionary(g => g.RowId, g => g.Item.RowId);
        var nodes = data.GetExcelSheet<GatheringPoint>()
            .Where(p => p.GatheringPointBase.RowId != 0 && p.TerritoryType.RowId > Placeless && p.PlaceName.RowId != 0)
            .DistinctBy(p => (p.GatheringPointBase.RowId, p.TerritoryType.RowId, p.PlaceName.RowId));
        foreach (var node in nodes)
        {
            if (node.GatheringPointBase.ValueNullable is { } content)
            {
                foreach (var slot in content.Item)
                {
                    Add(gathered.GetValueOrDefault(slot.RowId), new Way(OriginKind.Gathering, node.RowId));
                }
            }
        }

        foreach (var spot in data.GetExcelSheet<FishingSpot>().Where(s => s.TerritoryType.RowId > Placeless && s.PlaceName.RowId != 0))
        {
            foreach (var fish in spot.Item)
            {
                Add(fish.RowId, new Way(OriginKind.Fishing, spot.RowId));
            }
        }

        foreach (var fish in data.GetExcelSheet<SpearfishingItem>().Where(s => s.IsVisible))
        {
            Add(fish.Item.RowId, new Way(OriginKind.Fishing, fish.TerritoryType.RowId, 1)); // R-462: a notebook row
        }
    }

    /// <summary>R-780.</summary>
    private void AddWorkshop()
    {
        foreach (var project in data.GetExcelSheet<CompanyCraftSequence>())
        {
            Add(project.ResultItem.RowId, new Way(OriginKind.Workshop, project.RowId));
        }
    }

    /// <summary>R-821.</summary>
    private void AddMateria()
    {
        var gone = GoneItems.Materia(data, Supplement.Retired);
        foreach (var item in data.GetExcelSheet<Materia>().SelectMany(m => m.Item).Select(i => i.RowId).Where(i => i != 0 && !gone.Contains(i)))
        {
            Add(item, new Way(OriginKind.Extraction));
        }
    }

    private void AddShops()
    {
        foreach (var shop in data.GetSubrowExcelSheet<GilShopItem>())
        {
            foreach (var line in shop)
            {
                Add(line.Item.RowId, new Way(OriginKind.Shop, line.RowId));
            }
        }

        foreach (var shop in data.GetExcelSheet<SpecialShop>())
        {
            for (var i = 0; i < shop.Item.Count; i++)
            {
                foreach (var received in shop.Item[i].ReceiveItems)
                {
                    if (received.Item.RowId != 0 && shop.Item[i].ItemCosts.Any(c => c.CurrencyCost != 0))
                    {
                        Add(received.Item.RowId, new Way(OriginKind.Exchange, shop.RowId, (uint)i));
                    }
                }
            }
        }

        var companies = data.GetExcelSheet<GCScripShopCategory>().ToDictionary(c => c.RowId, c => c.GrandCompany.RowId);
        foreach (var shop in data.GetSubrowExcelSheet<GCScripShopItem>())
        {
            foreach (var line in shop)
            {
                Add(line.Item.RowId, new Way(OriginKind.Company, line.CostGCSeals, companies.GetValueOrDefault(shop.RowId)));
            }
        }
    }

    /// <summary>R-1081: gear in a coffer that is exchanged.</summary>
    private void AddExchangedCoffers()
    {
        var items = data.GetExcelSheet<Item>();
        foreach (var (coffer, contents) in Supplement.Containers)
        {
            if (!ways.TryGetValue(coffer, out var sold) || sold.Where(w => w.Kind == OriginKind.Exchange).ToList() is not { Count: > 0 } exchanges)
            {
                continue;
            }

            foreach (var item in contents.Where(i => items.GetRowOrDefault(i) is { EquipSlotCategory.RowId: not 0 }))
            {
                foreach (var way in exchanges)
                {
                    Add(item, way with { Coffer = coffer });
                }
            }
        }
    }

    private void AddQuests()
    {
        foreach (var quest in data.GetExcelSheet<Quest>().Where(q => q.JournalGenre.RowId != 0)) // not the former versions, out of the journal
        {
            foreach (var item in QuestFactsReader.ItemsOf(data, quest))
            {
                Add(item, new Way(OriginKind.Quest, quest.RowId));
            }
        }
    }

    /// <summary>R-702.</summary>
    private void AddLeves()
    {
        foreach (var leve in data.GetExcelSheet<Leve>().Where(l => !l.Name.IsEmpty))
        {
            if (leve.LeveRewardItem.ValueNullable is not { } table)
            {
                continue;
            }

            var given = new HashSet<uint>();
            foreach (var lot in table.LeveRewardItemGroup)
            {
                if (lot.RowId != 0 && lot.ValueNullable is { } items)
                {
                    given.UnionWith(items.Item.Select(i => i.RowId));
                }
            }

            foreach (var item in given.Where(i => i != 0))
            {
                if (!ways.TryGetValue(item, out var list))
                {
                    ways[item] = list = [];
                }

                list.Add(new Way(OriginKind.Leve, leve.RowId)); // new by construction: a crystal has a thousand of them
            }
        }
    }

    private string? ItemName(uint id) => data.GetExcelSheet<Item>().GetRowOrDefault(id)?.Name.ExtractText() is { Length: > 0 } name ? Names.Capitalize(name) : null;

    private uint ItemIcon(uint id) => data.GetExcelSheet<Item>().GetRowOrDefault(id)?.Icon ?? 0;

    private static string? Level(int level) => level > 0 ? level.ToString(CultureInfo.InvariantCulture) : null;

    private Origin? Describe(uint item, Way way) => way.Kind switch
    {
        OriginKind.Duty => way.B == FieldCoffer ? FieldOf(way.Coffer == 0 ? item : way.Coffer, way) : DutyOf(way),
        OriginKind.Coffer => FromItem(way),
        OriginKind.Prize => PrizeOf(way),
        OriginKind.Garden => FromItem(way),
        OriginKind.Fate => fates.TryGetValue(way.A, out var fate)
            ? new Origin(way.Kind, Names.Capitalize(fate.Name) ?? string.Empty) { Second = fate.Zone, Icon = fate.Icon, Inside = new InfoTarget(InfoKind.Fate, way.A) }
            : null,
        OriginKind.Voyage => voyages.Details.TryGetValue(way.A, out var sector) ? new Origin(way.Kind, sector.Name!.Trim()) { Second = sector.Sea, Third = Level(sector.Rank), Icon = sector.Icon, Inside = Voyages.Page(way.A) } : null,
        OriginKind.Craft => CraftOf(way),
        OriginKind.Workshop => data.GetExcelSheet<CompanyCraftSequence>().GetRowOrDefault(way.A) is { } project
            ? new Origin(way.Kind, string.Join(", ", new[] { project.CompanyCraftDraftCategory.ValueNullable?.Name.ExtractText(), project.CompanyCraftType.ValueNullable?.Name.ExtractText() }.Where(t => !string.IsNullOrWhiteSpace(t)))) { Inside = new InfoTarget(InfoKind.Workshop, way.A) }
            : null,
        OriginKind.Extraction => new Origin(way.Kind, Loc.Get(Ui.L.Language, Text.ExtractionFrom)),
        OriginKind.Gathering => GatheringOf(way),
        OriginKind.Fishing => FishingOf(way),
        OriginKind.Monster => MonsterOf(way),
        OriginKind.Shop => new Origin(way.Kind, Number(data.GetExcelSheet<Item>().GetRowOrDefault(item)?.PriceMid ?? 0)) { Costs = [(string.Empty, data.GetExcelSheet<Item>().GetRowOrDefault(item)?.PriceMid ?? 0)], Icon = QuestInfo.GilIcon, Second = merchants.Value.Of(way.A)?.Name, Third = merchants.Value.Of(way.A)?.Zone, Place = merchants.Value.Of(way.A)?.Place, SellerUnknown = merchants.Value.Of(way.A) is null, Seller = SellerOf(way.A) },
        OriginKind.Exchange => ExchangeOf(item, way),
        OriginKind.Company => new Origin(way.Kind, QuestInfo.SealsIcon(way.B) != 0 ? Number(way.A) : Loc.Format(Ui.L.Language, Text.OriginSeals, Number(way.A))) // R-830
        {
            Costs = QuestInfo.SealsIcon(way.B) != 0 ? [(string.Empty, way.A)] : [], // R-994
            Paid = QuestInfo.SealsIcon(way.B) != 0 ? [new PriceTag(FirstSeals + way.B, ItemName(FirstSeals + way.B) ?? string.Empty, QuestInfo.SealsIcon(way.B), Number(way.A))] : [], // R-1170
            Second = merchants.Value.Of(CompanyShops + way.B)?.Name,
            Third = merchants.Value.Of(CompanyShops + way.B)?.Zone,
            Icon = QuestInfo.SealsIcon(way.B),
            Place = merchants.Value.Of(CompanyShops + way.B)?.Place,
            Seller = SellerOf(CompanyShops + way.B),
        },
        OriginKind.Quest => data.GetExcelSheet<Quest>().GetRowOrDefault(way.A) is { } quest
            ? new Origin(way.Kind, quest.Name.ExtractText().TrimStart('\uE0BE', '\uE0BF', ' ')) { Icon = QuestIconReader.Of(quest), Quest = way.A, Second = Level(quest.ClassJobLevel[0] + quest.QuestLevelOffset) } // R-881
            : null,
        OriginKind.Leve => data.GetExcelSheet<Leve>().GetRowOrDefault(way.A) is { } leve
            ? new Origin(way.Kind, leve.Name.ExtractText()) { Second = Level(leve.ClassJobLevel), Icon = (uint)Math.Max(0, leve.LeveAssignmentType.ValueNullable?.Icon ?? 0), Inside = new InfoTarget(InfoKind.Leve, way.A) }
            : null,
        _ => new Origin(way.Kind, "Mog Station"),
    };

    private static string Number(uint value) => value.ToString("N0", CultureInfo.CurrentCulture);

    private Origin? DutyOf(Way way)
    {
        var coffer = way.Coffer == 0 ? null : ItemName(way.Coffer);
        if (way.B == Unlisted)
        {
            return data.GetExcelSheet<ContentFinderCondition>().GetRowOrDefault(way.A)?.Name.ExtractText() is { Length: > 0 } name
                ? new Origin(way.Kind, Names.Capitalize(name)!) { Second = coffer }
                : null;
        }

        var duty = duties[(int)way.A];
        return new Origin(way.Kind, Names.Capitalize(duty.Name) ?? string.Empty)
        {
            Second = coffer,
            Icon = duty.Icon,
            Inside = Duties.KindOf(duty) is { } kind ? new InfoTarget(InfoKind.Duty, duty.Id, kind) : null,
        };
    }

    private Origin? FromItem(Way way)
        => ItemName(way.A) is { } name ? new Origin(way.Kind, name) { Icon = ItemIcon(way.A), Inside = new InfoTarget(InfoKind.Item, way.A) } : null;

    private Origin? CraftOf(Way way)
    {
        const uint FirstCrafter = 8;
        const uint JobIcons = 62100;
        if (data.GetExcelSheet<Recipe>().GetRowOrDefault(way.A) is not { } recipe)
        {
            return null;
        }

        var level = recipe.RecipeLevelTable.ValueNullable;
        return new Origin(way.Kind, Names.Capitalize(data.GetExcelSheet<ClassJob>().GetRowOrDefault(recipe.CraftType.RowId + FirstCrafter)?.Name.ExtractText()) ?? string.Empty)
        {
            Second = Level(level?.ClassJobLevel ?? 0) + (level is { Stars: > 0 } hard ? $" {new string('★', hard.Stars)}" : string.Empty),
            Icon = JobIcons + recipe.CraftType.RowId + FirstCrafter, // R-881
            Inside = new InfoTarget(InfoKind.Recipe, way.A),
        };
    }

    private static string? ZoneOf(TerritoryType? territory) => territory?.PlaceName.ValueNullable?.Name.ExtractText();

    /// <summary>The place alone when its zone has no name.</summary>
    private static Origin Spot(OriginKind kind, string? zone, string? place, int level)
        => string.IsNullOrWhiteSpace(zone) ? new Origin(kind, place ?? string.Empty) { Third = Level(level) } : new Origin(kind, zone) { Second = place, Third = Level(level) };

    private Origin? GatheringOf(Way way)
    {
        if (data.GetExcelSheet<GatheringPoint>().GetRowOrDefault(way.A) is not { } point || point.GatheringPointBase.ValueNullable is not { } content)
        {
            return null;
        }

        return Spot(way.Kind, ZoneOf(point.TerritoryType.ValueNullable), point.PlaceName.ValueNullable?.Name.ExtractText(), content.GatheringLevel) with
        {
            Icon = (uint)Math.Max(0, content.GatheringType.ValueNullable?.IconMain ?? 0),
            Place = data.GetExcelSheet<ExportedGatheringPoint>().GetRowOrDefault(content.RowId) is { } at && (at.X != 0 || at.Y != 0) ? MapPlaces.At(point.TerritoryType.ValueNullable, at.X, at.Y) : null, // R-699
        };
    }

    private Origin? FishingOf(Way way)
    {
        if (way.B == 1)
        {
            return data.GetExcelSheet<SpearfishingNotebook>().GetRowOrDefault(way.A) is { } notebook
                ? Spot(way.Kind, ZoneOf(notebook.TerritoryType.ValueNullable), notebook.PlaceName.ValueNullable?.Name.ExtractText(), notebook.GatheringLevel) with { Place = MapPlaces.AtHole(notebook.TerritoryType.ValueNullable, notebook.X, notebook.Y, notebook.Radius) }
                : null;
        }

        return data.GetExcelSheet<FishingSpot>().GetRowOrDefault(way.A) is { } spot
            ? Spot(way.Kind, ZoneOf(spot.TerritoryType.ValueNullable), spot.PlaceName.ValueNullable?.Name.ExtractText(), spot.GatheringLevel) with { Place = MapPlaces.AtHole(spot.TerritoryType.ValueNullable, spot.X, spot.Z, spot.Radius) }
            : null;
    }

    private Origin? MonsterOf(Way way)
    {
        if (data.GetExcelSheet<BNpcName>().GetRowOrDefault(way.A)?.Singular.ExtractText() is not { Length: > 0 } raw)
        {
            return null;
        }

        var name = Names.Capitalize(raw.Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal)); // German endings
        var places = Supplement.Monsters.GetValueOrDefault(way.A) ?? [];
        var place = way.B < places.Count ? places[(int)way.B] : null;
        var territory = place is null ? null : data.GetExcelSheet<TerritoryType>().GetRowOrDefault(place.Territory);
        var zone = ZoneOf(territory);
        var shown = place is { X: >= 1, Y: >= 1 } ? MapPlaces.AtCoordinates(territory, place.X, place.Y) : null; // R-699: a zone without map, or a point out of it, has no useful coordinates
        return new Origin(way.Kind, name ?? string.Empty) { Second = zone, Place = shown, Inside = new InfoTarget(InfoKind.Monster, way.A) }; // R-705
    }

    private Origin? ExchangeOf(uint item, Way way)
    {
        if (data.GetExcelSheet<SpecialShop>().GetRowOrDefault(way.A) is not { } shop)
        {
            return null;
        }

        var costs = shop.Item[(int)way.B].ItemCosts.Where(c => c.CurrencyCost != 0)
            .Select(c => (Id: Currency(c.ItemCost.RowId, shop.UseCurrencyType), Count: c.CurrencyCost)).Where(c => c.Id != 0 && c.Id != item).ToList();
        return costs.Count == 0 ? null : new Origin(way.Kind, string.Join(" + ", costs.Select(c => $"{Number(c.Count)}x {ItemName(c.Id) ?? "?"}")))
        {
            Coffer = way.Coffer, // R-1081
            Costs = [.. costs.Select(c => (ItemName(c.Id) ?? "?", (uint)c.Count))], // R-994
            Paid = [.. costs.Select(c => new PriceTag(c.Id, ItemName(c.Id) ?? "?", ItemIcon(c.Id), Number(c.Count)))], // R-1170
            Second = merchants.Value.Of(way.A)?.Name,
            Third = merchants.Value.Of(way.A)?.Zone,
            Place = merchants.Value.Of(way.A)?.Place,
            Seller = SellerOf(way.A),
            SellerUnknown = merchants.Value.Of(way.A) is null, // R-708
            Icon = ItemIcon(costs[0].Id),
            Inside = costs.Select(c => c.Id).FirstOrDefault(c => KindsOf(c).Any()) is var found and not 0 ? new InfoTarget(InfoKind.Item, found) : null, // R-824
        };
    }

    /// <summary>Some shops name a currency by its rank rather than by its item.</summary>
    public uint Currency(uint id, byte use)
    {
        const uint FirstItem = 8;
        const byte Tomestones = 4;
        const byte Scrips = 16;
        return id is 0 or >= FirstItem ? id : use switch
        {
            Tomestones => tomestones.Value.GetValueOrDefault(id),
            Scrips => id switch { 1 => 28, 2 => 33913, 4 => 33914, 6 => 41784, 7 => 41785, _ => 0 },
            _ => id,
        };
    }
}

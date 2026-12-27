using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Search;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>R-694: a merchant of each shop, with its place, from the sheets, else from the zone files.</summary>
internal sealed class MerchantPlaces
{
    private const byte Person = 8; // Level.Type
    private const int MaxDepth = 4;

    private IDataManager data; // changed only by In
    private readonly Dictionary<uint, (Map Map, float X, float Z)> places = [];
    private readonly Dictionary<uint, uint> merchantOf = [];
    private Dictionary<uint, (string Name, string? Zone, QuestPlace? Place)?> known = [];
    private readonly ILookup<uint, uint> shopsOf;

    /// <param name="keepers">R-1080: a person → the shops that no sheet gives.</param>
    public MerchantPlaces(IDataManager data, IReadOnlyDictionary<uint, IReadOnlyList<uint>> keepers)
    {
        this.data = data;
        foreach (var level in data.GetExcelSheet<Level>())
        {
            if (level.Type == Person && level.Map.RowId != 0 && level.Map.ValueNullable is { } map)
            {
                places.TryAdd(level.Object.RowId, (map, level.X, level.Z));
            }
        }

        var sellers = new List<(uint Shop, uint Merchant)>();
        foreach (var npc in data.GetExcelSheet<ENpcBase>())
        {
            foreach (var handler in npc.ENpcData)
            {
                Follow(handler.RowId, 0, shop => sellers.Add((shop, npc.RowId)));
            }
        }

        foreach (var shops in data.GetExcelSheet<FateShop>())
        {
            sellers.AddRange(shops.SpecialShop.Where(s => s.RowId != 0).Select(s => (s.RowId, shops.RowId)));
        }

        sellers.AddRange(keepers.SelectMany(k => k.Value.Select(shop => (shop, k.Key))));
        shopsOf = sellers.Distinct().ToLookup(s => s.Merchant, s => s.Shop);
        var people = data.GetExcelSheet<ENpcResident>().Where(n => !n.Singular.IsEmpty).Select(n => n.RowId).Concat(sellers.Select(s => s.Merchant)).ToHashSet(); // R-1100: the same files tell where everyone is
        foreach (var everywhere in new[] { false, true }) // R-841: the usual places first
        {
            foreach (var (merchant, at) in ZonePlaces.Find(data, people.Where(p => !places.ContainsKey(p)).ToHashSet(), ZoneObject.Person, everywhere))
            {
                if (at.Territory.Map.ValueNullable is { } map)
                {
                    places[merchant] = (map, at.X, at.Z);
                }
            }

            foreach (var (shop, merchant) in sellers.Where(s => places.ContainsKey(s.Merchant)))
            {
                merchantOf.TryAdd(shop, merchant);
            }
        }

        foreach (var (shop, merchant) in sellers.Where(s => NameOf(s.Merchant) is not null)) // R-830: at least a name
        {
            merchantOf.TryAdd(shop, merchant);
        }
    }

    /// <summary>R-1483: the same places, told in another language.</summary>
    public MerchantPlaces In(IDataManager language)
    {
        var made = (MerchantPlaces)MemberwiseClone();
        (made.data, made.known) = (language, []);
        return made;
    }

    /// <summary>R-705, R-830: the merchant and his zone, or his name alone, null when unknown; the map button gives the exact place.</summary>
    public (string Name, string? Zone, QuestPlace? Place)? Of(uint shop)
    {
        if (!known.TryGetValue(shop, out var found))
        {
            found = merchantOf.TryGetValue(shop, out var npc) ? Describe(npc) : null;
            known[shop] = found;
        }

        return found;
    }

    /// <summary>R-1031: the person who keeps a shop, null when the game does not name him.</summary>
    public uint? Keeper(uint shop) => merchantOf.TryGetValue(shop, out var npc) && NameOf(npc) is not null ? npc : null;

    /// <summary>R-1030.</summary>
    public IEnumerable<uint> ShopsOf(uint npc) => shopsOf[npc];

    /// <summary>R-1100: the map of a person, null when unknown.</summary>
    public Map? MapOf(uint npc) => places.TryGetValue(npc, out var at) ? at.Map : null;

    /// <summary>R-1132: whether a person sells for gil, and exchanges anything else.</summary>
    public (bool Sells, bool Exchanges) Trades(uint npc)
    {
        const uint GilShops = 0x04;
        const uint SpecialShops = 0x1B;
        var shops = shopsOf[npc].ToList();
        return (shops.Exists(s => s >> 16 == GilShops && data.GetSubrowExcelSheet<GilShopItem>().HasRow(s)),
            shops.Exists(s => s >> 16 != GilShops && (s >> 16 != SpecialShops || (data.GetExcelSheet<SpecialShop>().GetRowOrDefault(s) is { } shop && shop.Item.Any(i => i.ReceiveItems.Any(r => r.Item.RowId != 0))))));
    }

    public (string Name, string? Zone, QuestPlace? Place)? Describe(uint npc)
    {
        if (NameOf(npc) is not { } name)
        {
            return null;
        }

        return places.TryGetValue(npc, out var at) && data.GetExcelSheet<Map>().GetRowOrDefault(at.Map.RowId)?.PlaceName.ValueNullable?.Name.ExtractText() is { Length: > 0 } zone
            ? (name, zone, MapPlaces.At(at.Map, at.Map.TerritoryType.RowId, at.X, at.Z))
            : (name, null, null);
    }

    private string? NameOf(uint npc)
        => data.GetExcelSheet<ENpcResident>().GetRowOrDefault(npc)?.Singular.ExtractText().Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal) is { } name && !string.IsNullOrWhiteSpace(name)
            ? Names.Capitalize(name)
            : null;

    /// <summary>A person leads to a shop directly or through a choice; the upper half of an id tells its sheet.</summary>
    private void Follow(uint id, int depth, Action<uint> sells)
    {
        if (id == 0 || depth > MaxDepth)
        {
            return;
        }

        switch (id >> 16)
        {
            case 0x04 or 0x1B or 0x16: // GilShop, SpecialShop, GCShop
                sells(id);
                break;
            case 0x32 when data.GetExcelSheet<TopicSelect>().TryGetRow(id, out var topic):
                foreach (var shop in topic.Shop)
                {
                    Follow(shop.RowId, depth + 1, sells);
                }

                break;
            case 0x36 when data.GetExcelSheet<PreHandler>().TryGetRow(id, out var before):
                Follow(before.Target.RowId, depth + 1, sells);
                break;
            case 0x3A when data.GetExcelSheet<InclusionShop>().TryGetRow(id, out var inclusion):
                foreach (var category in inclusion.Category)
                {
                    if (category.RowId != 0 && category.ValueNullable is { } part && data.GetSubrowExcelSheet<InclusionShopSeries>().TryGetRow(part.InclusionShopSeries.RowId, out var series))
                    {
                        foreach (var line in series)
                        {
                            Follow(line.SpecialShop.RowId, depth + 1, sells);
                        }
                    }
                }

                break;
            case 0x0B when data.GetExcelSheet<CustomTalk>().TryGetRow(id, out var talk):
                Follow(talk.SpecialLinks.RowId, depth + 1, sells);
                foreach (var line in talk.Script)
                {
                    if (line.ScriptArg >> 16 is 0x04 or 0x1B or 0x32 or 0x36 or 0x3A)
                    {
                        Follow(line.ScriptArg, depth + 1, sells);
                    }
                }

                break;
        }
    }
}

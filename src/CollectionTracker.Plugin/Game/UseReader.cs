using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Search;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>Spec R-727: what each item is for, from the sheets and the embedded files. The index is made once, the texts when they are asked for.</summary>
internal sealed class UseReader
{
    private IDataManager data; // both changed only by In
    private ItemOrigins origins;
    private readonly Dictionary<uint, List<Use>> uses = [];

    public UseReader(IDataManager data, ItemOrigins origins, IReadOnlyDictionary<uint, FishGuide> guides)
    {
        this.data = data;
        Guides = guides;
        AddFishing();
        this.origins = origins;
        AddGiven(origins.Supplement.Containers, UseKind.Contents);
        AddRecipes();
        AddWorkshop();
        AddLeves();
        AddDeliveries();
        AddCollectables();
        AddExchanges();
        AddGiven(origins.Supplement.Garden, UseKind.Garden);
    }

    /// <summary>R-1483: the same uses, told in another language.</summary>
    public UseReader In(IDataManager language, ItemOrigins told)
    {
        var made = (UseReader)MemberwiseClone();
        (made.data, made.origins) = (language, told);
        return made;
    }

    /// <summary>R-834: the Grand Company of the character, 0 for none.</summary>
    public Func<uint> Company { get; init; } = () => 0;

    /// <summary>R-734.</summary>
    public IReadOnlyDictionary<uint, FishGuide> Guides { get; }

    /// <summary><see cref="A"/>, <see cref="B"/>: what the kind needs.</summary>
    private readonly record struct Use(UseKind Kind, uint A, uint B = 0, int Count = 0, uint Last = 0);

    public IReadOnlyList<ItemUse> Of(uint item) => uses.TryGetValue(item, out var found) ? [.. found.SelectMany(u => u.Kind == UseKind.Company ? DeliveryOf(u) : Describe(u) is { } use ? [use] : [])] : [];

    private void Add(uint item, Use use)
    {
        if (item == 0)
        {
            return;
        }

        if (!uses.TryGetValue(item, out var list))
        {
            uses[item] = list = [];
        }

        list.Add(use);
    }

    private void AddGiven(IReadOnlyDictionary<uint, IReadOnlyList<uint>> map, UseKind kind)
    {
        foreach (var (source, items) in map)
        {
            foreach (var item in items)
            {
                Add(source, new Use(kind, item));
            }
        }
    }

    /// <summary>R-737.</summary>
    private void AddFishing()
    {
        foreach (var bait in FishGuides.BaitOf(Guides))
        {
            foreach (var fish in bait.Order())
            {
                Add(bait.Key, new Use(UseKind.Bait, fish));
            }
        }

        foreach (var (fish, guide) in Guides.OrderBy(g => g.Key))
        {
            foreach (var before in guide.Before)
            {
                Add(before.Item, new Use(UseKind.Before, fish, 0, before.Count));
            }
        }

        foreach (var fish in data.GetExcelSheet<AquariumFish>())
        {
            Add(fish.Item.RowId, new Use(UseKind.Aquarium, fish.AquariumWater.RowId, fish.Size));
        }
    }

    private void AddRecipes()
    {
        foreach (var recipe in data.GetExcelSheet<Recipe>().Where(r => r.ItemResult.RowId != 0).OrderBy(r => r.RecipeLevelTable.RowId))
        {
            for (var i = 0; i < recipe.Ingredient.Count; i++)
            {
                if (recipe.AmountIngredient[i] != 0)
                {
                    Add(recipe.Ingredient[i].RowId, new Use(UseKind.Craft, recipe.RowId, 0, recipe.AmountIngredient[i]));
                }
            }
        }
    }

    /// <summary>The whole quantity of a construction.</summary>
    private void AddWorkshop()
    {
        var supplies = data.GetExcelSheet<CompanyCraftSupplyItem>();
        foreach (var project in data.GetExcelSheet<CompanyCraftSequence>().Where(p => p.ResultItem.RowId != 0))
        {
            var needed = new Dictionary<uint, int>();
            foreach (var part in project.CompanyCraftPart)
            {
                if (part.RowId == 0 || part.ValueNullable is not { } built)
                {
                    continue;
                }

                foreach (var process in built.CompanyCraftProcess)
                {
                    if (process.RowId == 0 || process.ValueNullable is not { } step)
                    {
                        continue;
                    }

                    for (var i = 0; i < step.SupplyItem.Count; i++)
                    {
                        if (step.SupplyItem[i].RowId != 0 && supplies.GetRowOrDefault(step.SupplyItem[i].RowId) is { } supply)
                        {
                            needed[supply.Item.RowId] = needed.GetValueOrDefault(supply.Item.RowId) + (step.SetQuantity[i] * step.SetsRequired[i]);
                        }
                    }
                }
            }

            foreach (var (item, count) in needed)
            {
                Add(item, new Use(UseKind.Workshop, project.ResultItem.RowId, project.RowId, count));
            }
        }
    }

    private void AddLeves()
    {
        foreach (var leve in data.GetExcelSheet<Leve>().Where(l => !l.Name.IsEmpty))
        {
            if (leve.DataId.TryGetValue<CraftLeve>(out var craft))
            {
                for (var i = 0; i < craft.Item.Count; i++)
                {
                    Add(craft.Item[i].RowId, new Use(UseKind.Leve, leve.RowId, 0, craft.ItemCount[i]));
                }
            }
        }
    }

    private void AddDeliveries()
    {
        const uint FirstCrafter = 8;
        uint[] gatherers = [16, 17, 18]; // the last three columns
        var crafters = data.GetExcelSheet<Recipe>().Where(r => r.ItemResult.RowId != 0).DistinctBy(r => r.ItemResult.RowId).ToDictionary(r => r.ItemResult.RowId, r => r.CraftType.RowId + FirstCrafter);
        foreach (var level in data.GetExcelSheet<GCSupplyDuty>())
        {
            for (var column = 0; column < level.SupplyData.Count; column++)
            {
                var asked = level.SupplyData[column];
                var gatherer = column - (level.SupplyData.Count - gatherers.Length);
                for (var i = 0; i < asked.Item.Count; i++)
                {
                    var item = asked.Item[i].RowId;
                    var job = gatherer >= 0 ? gatherers[gatherer] : crafters.GetValueOrDefault(item);
                    var before = item != 0 && uses.TryGetValue(item, out var list) ? list.FindIndex(u => u.Kind == UseKind.Company && u.B == job && u.Count == asked.ItemCount[i] && u.Last + 1 == level.RowId) : -1;
                    if (before >= 0)
                    {
                        uses[item][before] = uses[item][before] with { Last = level.RowId }; // R-776: one entry for the levels that follow each other
                    }
                    else
                    {
                        Add(item, new Use(UseKind.Company, level.RowId, job, asked.ItemCount[i], level.RowId));
                    }
                }
            }
        }

        var wanted = data.GetSubrowExcelSheet<SatisfactionSupply>();
        foreach (var client in data.GetExcelSheet<SatisfactionNpc>().Where(c => c.Npc.RowId != 0))
        {
            var items = client.SatisfactionNpcParams.Where(p => p.SupplyIndex > 0 && wanted.HasRow((uint)p.SupplyIndex)).SelectMany(p => wanted.GetRow((uint)p.SupplyIndex)).Select(s => s.Item.RowId);
            foreach (var item in items.Distinct())
            {
                Add(item, new Use(UseKind.Delivery, client.RowId));
            }
        }
    }

    private void AddCollectables()
    {
        const byte Scrips = 1;
        var offers = data.GetSubrowExcelSheet<CollectablesShopItem>();
        foreach (var shop in data.GetExcelSheet<CollectablesShop>())
        {
            foreach (var offer in shop.ShopItems.Select(i => i.RowId).Where(i => i != 0 && offers.HasRow(i)).Distinct().SelectMany(i => offers.GetRow(i)))
            {
                Add(offer.Item.RowId, new Use(UseKind.Collectable, offer.CollectablesShopRewardScrip.RowId, shop.RewardType == Scrips ? 1u : 0));
            }
        }
    }

    private void AddExchanges()
    {
        foreach (var shop in data.GetExcelSheet<SpecialShop>())
        {
            foreach (var line in shop.Item)
            {
                foreach (var cost in line.ItemCosts.Where(c => c.CurrencyCost != 0))
                {
                    var paid = origins.Currency(cost.ItemCost.RowId, shop.UseCurrencyType);
                    foreach (var received in line.ReceiveItems.Where(r => r.Item.RowId != 0 && r.Item.RowId != paid))
                    {
                        Add(paid, new Use(UseKind.Exchange, received.Item.RowId, 0, (int)Math.Min(cost.CurrencyCost, int.MaxValue), shop.RowId));
                    }
                }
            }
        }
    }

    private static string? Level(int level) => level > 0 ? level.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;

    private ItemUse? Describe(Use use) => use.Kind switch
    {
        UseKind.Craft => RecipeOf(use),
        UseKind.Leve => data.GetExcelSheet<Leve>().GetRowOrDefault(use.A) is { } leve
            ? new ItemUse(use.Kind, 0, leve.Name.ExtractText(), use.Count) { Second = Level(leve.ClassJobLevel), Icon = (uint)Math.Max(0, leve.LeveAssignmentType.ValueNullable?.Icon ?? 0), Inside = new InfoTarget(InfoKind.Leve, use.A) }
            : null,
        UseKind.Workshop => new ItemUse(use.Kind, use.A, string.Empty, use.Count) { Inside = new InfoTarget(InfoKind.Workshop, use.B) }, // R-780
        UseKind.Exchange => new ItemUse(use.Kind, use.A, string.Empty, use.Count) { Seller = origins.KeeperOf(use.Last) }, // R-1296
        UseKind.Delivery => ClientOf(use),
        UseKind.Collectable => RewardOf(use),
        UseKind.Aquarium => new ItemUse(use.Kind, 0, data.GetExcelSheet<AquariumWater>().GetRowOrDefault(use.A)?.Name.ExtractText() ?? string.Empty) { Second = Core.Overview.ItemFilters.AquariumSize((int)use.B) },
        _ => new ItemUse(use.Kind, use.A, string.Empty, use.Count),
    };

    /// <summary>R-776.</summary>
    private IEnumerable<ItemUse> DeliveryOf(Use use)
    {
        const uint Icons = 62100;
        const uint FirstGatherer = 16;
        var rewards = data.GetExcelSheet<GCSupplyDutyReward>();
        var levels = new List<(int Level, long Experience, long Seals)>();
        for (var level = use.A; level <= use.Last; level++)
        {
            var given = rewards.GetRowOrDefault(level);
            levels.Add(((int)level, use.B >= FirstGatherer ? given?.ExperienceProvisioning ?? 0 : given?.ExperienceSupply ?? 0, use.B >= FirstGatherer ? given?.SealsProvisioning ?? 0 : given?.SealsSupply ?? 0));
        }

        var job = use.B == 0 ? null : Names.Capitalize(data.GetExcelSheet<ClassJob>().GetRowOrDefault(use.B)?.Name.ExtractText());
        return ItemUses.Delivery(new CompanyDelivery(job, job is null ? 0 : Icons + use.B, use.Count, levels) { Company = Company() }, Ui.L.Language);
    }

    private ItemUse? RecipeOf(Use use)
    {
        const uint FirstCrafter = 8;
        if (data.GetExcelSheet<Recipe>().GetRowOrDefault(use.A) is not { } recipe)
        {
            return null;
        }

        var job = Names.Capitalize(data.GetExcelSheet<ClassJob>().GetRowOrDefault(recipe.CraftType.RowId + FirstCrafter)?.Name.ExtractText());
        return new ItemUse(use.Kind, recipe.ItemResult.RowId, string.Empty, use.Count) { Second = job, Third = Level(recipe.RecipeLevelTable.ValueNullable?.ClassJobLevel ?? 0), Inside = new InfoTarget(InfoKind.Recipe, use.A) };
    }

    private ItemUse? ClientOf(Use use)
        => data.GetExcelSheet<SatisfactionNpc>().GetRowOrDefault(use.A) is { } client
            ? new ItemUse(use.Kind, 0, client.Npc.ValueNullable?.Singular.ExtractText().Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal) ?? string.Empty) // German endings
            {
                Icon = (uint)Math.Max(0, client.Icon),
                Place = client.Level.RowId == 0 ? null : MapPlaces.AtLevel(client.Level.ValueNullable),
            }
            : null;

    /// <summary>The reward from the lowest to the highest quality.</summary>
    private ItemUse? RewardOf(Use use)
    {
        const byte Scrips = 16; // SpecialShop.UseCurrencyType
        static string Range(int low, int high) => high <= low ? $"{low}x" : $"{low}x - {high}x";
        if (use.B == 0)
        {
            return data.GetExcelSheet<CollectablesShopRewardItem>().GetRowOrDefault(use.A) is { Item.RowId: not 0 } given
                ? new ItemUse(use.Kind, given.Item.RowId, string.Empty) { Quantity = Range(given.RewardLow, given.RewardHigh) }
                : null;
        }

        return data.GetExcelSheet<CollectablesShopRewardScrip>().GetRowOrDefault(use.A) is { } scrips && origins.Currency(scrips.Currency, Scrips) is not 0 and var currency
            ? new ItemUse(use.Kind, currency, string.Empty) { Quantity = Range(scrips.LowReward, scrips.HighReward) }
            : null;
    }

    /// <summary>R-1070: the first recipe of an item, 0 for none.</summary>
    public static uint FirstRecipe(IDataManager data, uint item)
        => data.GetExcelSheet<RecipeLookup>().GetRowOrDefault(item) is { } made
            ? new[] { made.CRP, made.BSM, made.ARM, made.GSM, made.LTW, made.WVR, made.ALC, made.CUL }.Select(r => r.RowId).FirstOrDefault(r => r != 0)
            : 0;
}

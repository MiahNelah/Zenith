using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Spec F87: what the game's sheets say of each item.</summary>
internal static class ItemPropertyReader
{
    /// <summary>R-884.</summary>
    /// <param name="salvage">R-1361: what is known to come from a reduction.</param>
    public static IReadOnlyDictionary<uint, ItemProperties> Load(IDataManager data, Core.Collectibles.Salvage salvage)
    {
        var armoire = data.GetExcelSheet<Cabinet>().Select(c => c.Item.RowId).ToHashSet();
        var fish = data.GetExcelSheet<AquariumFish>().Where(f => f.Item.RowId != 0).GroupBy(f => f.Item.RowId).ToDictionary(g => g.Key, g => ((int)g.First().Size, (int)g.First().AquariumWater.RowId));
        var all = new Dictionary<uint, ItemProperties>();
        foreach (var item in data.GetExcelSheet<Item>().Where(i => i.RowId != 0 && i.Icon != 0))
        {
            var worn = item.EquipSlotCategory.RowId != 0;
            var (size, water) = fish.GetValueOrDefault(item.RowId);
            ItemTraits If(bool has, ItemTraits trait) => has ? trait : ItemTraits.None;
            all[item.RowId] = new ItemProperties(
                If(item.Desynth > 0, ItemTraits.Desynthesis)
                | If(salvage.Reduces(item.RowId, item.AetherialReduce), ItemTraits.Reduction)
                | If(item.ItemRepair.RowId != 0, ItemTraits.Repair)
                | If(item.CanBeHq, ItemTraits.HighQuality)
                | If(item.DyeCount > 0, ItemTraits.Dye)
                | If(item.DyeCount > 1, ItemTraits.TwoDyes)
                | If(item.IsGlamorous, ItemTraits.Glamour)
                | If(item.IsCrestWorthy, ItemTraits.Crest)
                | If(item.IsAdvancedMeldingPermitted, ItemTraits.Overmeld)
                | If(item.IsCollectable || item.AlwaysCollectable, ItemTraits.Collectable)
                | If(item.IsUnique, ItemTraits.UniqueItem)
                | If(!item.IsUntradable, ItemTraits.Trade)
                | If(item.ItemSearchCategory.RowId != 0, ItemTraits.Market)
                | If(item.PriceLow > 0, ItemTraits.Sell)
                | If(!item.IsIndisposable, ItemTraits.Discard)
                | If(item.StackSize > 1, ItemTraits.Stack)
                | If(armoire.Contains(item.RowId), ItemTraits.Armoire)
                | If(item.IsPvP, ItemTraits.PlayerCombat)
                | If(worn && item.EquipRestriction.RowId > 1, ItemTraits.Restricted),
                item.Rarity,
                worn ? item.MateriaSlotCount : -1,
                (int)item.LevelItem.RowId,
                size,
                water,
                (int)Math.Min(item.PriceLow, int.MaxValue))
            {
                Wear = worn ? item.LevelEquip : 0,
                Jobs = worn ? item.ClassJobCategory.RowId : 0,
                Restriction = worn && item.EquipRestriction.RowId != 0 && item.EquipRestriction.ValueNullable is { } who && who.Male != who.Female ? who.Male ? GenderRestriction.MaleOnly : GenderRestriction.FemaleOnly : GenderRestriction.Unisex, // R-1112
            };
        }

        return all;
    }

    /// <summary>Names of the waters of an aquarium.</summary>
    public static IReadOnlyDictionary<int, string> Waters(IDataManager data) => data.GetExcelSheet<AquariumWater>().ToDictionary(w => (int)w.RowId, w => w.Name.ExtractText());

    /// <summary>R-880, R-1113: worn by Game Masters only.</summary>
    public static IReadOnlySet<uint> Reserved(IDataManager data)
        => data.GetExcelSheet<Item>(Dalamud.Game.ClientLanguage.English).Where(i => i.EquipSlotCategory.RowId != 0 && ItemFilters.Reserved(i.Description.ExtractText())).Select(i => i.RowId).ToHashSet();
}

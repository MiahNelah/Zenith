using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Ui;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>R-980: the statistics in the order of the columns, and what each item has of them.</summary>
internal sealed record ItemStatSheet(IReadOnlyList<ItemStat> Known, IReadOnlyDictionary<uint, StatValue[]> Values);

/// <summary>Spec F97.</summary>
internal static class ItemStatReader
{
    private const int Delay = 14; // BaseParam, like the others
    private static readonly int[] First = [12, 13, Delay, 17, 18, 21, 24]; // damage, delay, block, defences

    private const int Rank = 6604; // Addon, like the others; their rows never meet those of BaseParam
    private const int FirstFigure = 6568;
    private const int Capacity = 6573;
    private const int Repair = -1; // no text of the game

    public static ItemStatSheet Load(IDataManager data)
    {
        var values = new Dictionary<uint, StatValue[]>();
        foreach (var item in data.GetExcelSheet<Item>().Where(i => i.RowId != 0 && i.Icon != 0))
        {
            var found = item.EquipSlotCategory.RowId != 0 ? GearOf(item) : MiscItems.KindOf(item.ItemUICategory.RowId) == CollectibleKind.Vessel ? VesselOf(data, item) : [];
            if (found.Length > 0)
            {
                values[item.RowId] = found;
            }
        }

        var addon = data.GetExcelSheet<Addon>();
        string Name(int row) => (addon.GetRowOrDefault((uint)row)?.Text.ExtractText() ?? string.Empty).TrimEnd(':', '：', ' ', '\u00A0');
        var parameters = data.GetExcelSheet<BaseParam>().Where(p => p.RowId != 0).Select(p => (Id: (int)p.RowId, Name: p.Name.ExtractText(), p.OrderPriority)).Where(p => p.Name.Length > 0)
            .OrderBy(p => Array.IndexOf(First, p.Id) is var at and >= 0 ? at : First.Length).ThenBy(p => p.OrderPriority).ThenBy(p => p.Id);
        return new ItemStatSheet(
            [
                .. parameters.Select(p => new ItemStat(p.Id, p.Name, p.Id == Delay ? StatFormat.Seconds : StatFormat.Plain)),
                new ItemStat(Rank, Name(Rank)),
                .. Enumerable.Range(FirstFigure, Capacity - FirstFigure).Select(row => new ItemStat(row, Name(row), StatFormat.WithSign)),
                new ItemStat(Capacity, Name(Capacity)),
                new ItemStat(Repair, L.T(Text.VesselRepair)),
            ],
            values);
    }

    private static StatValue[] GearOf(Item item)
    {
        List<StatValue> own = [new(12, item.DamagePhys), new(13, item.DamageMag), new(Delay, item.Delayms), new(17, item.Block), new(18, item.BlockRate), new(21, item.DefensePhys), new(24, item.DefenseMag)];
        for (var i = 0; i < item.BaseParam.Count; i++)
        {
            own.Add(new StatValue((int)item.BaseParam[i].RowId, item.BaseParamValue[i]));
        }

        List<StatValue> better = []; // for gear without high quality these are bonuses of a set
        for (var i = 0; item.CanBeHq && i < item.BaseParamSpecial.Count; i++)
        {
            better.Add(new StatValue((int)item.BaseParamSpecial[i].RowId, item.BaseParamValueSpecial[i]));
        }

        return [.. ItemStats.Best(own, better)];
    }

    /// <summary>0 is a value there.</summary>
    private static StatValue[] VesselOf(IDataManager data, Item item)
    {
        static StatValue[] Told(int rank, int capacity, int repair, params int[] figures)
            => [new(Rank, rank), .. figures.Select((f, i) => new StatValue(FirstFigure + i, f)), new(Capacity, capacity), new(Repair, repair)];
        var part = item.AdditionalData.RowId;
        return item.ItemUICategory.RowId < 100 // airships, then submersibles
            ? data.GetExcelSheet<AirshipExplorationPart>().GetRowOrDefault(part) is { Rank: > 0 } a ? Told(a.Rank, a.Components, a.RepairMaterials, a.Surveillance, a.Retrieval, a.Speed, a.Range, a.Favor) : []
            : data.GetExcelSheet<SubmarinePart>().GetRowOrDefault(part) is { Rank: > 0 } s ? Told(s.Rank, s.Components, s.RepairMaterials, s.Surveillance, s.Retrieval, s.Speed, s.Range, s.Favor) : [];
    }
}

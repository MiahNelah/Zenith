using CollectionTracker.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>Spec R-821, R-822: the materia and the dyes that are only left in the sheets.</summary>
internal static class GoneItems
{
    public static IReadOnlySet<uint> Load(IDataManager data, IReadOnlySet<uint> retired)
        => Materia(data, retired).Concat(data.GetExcelSheet<Item>().Where(i => MiscItems.IsGoneDye(i.RowId, i.ItemUICategory.RowId, i.FilterGroup)).Select(i => i.RowId)).ToHashSet();

    public static IReadOnlySet<uint> Materia(IDataManager data, IReadOnlySet<uint> retired)
    {
        var items = data.GetExcelSheet<Item>();
        return MiscItems.GoneMateria(data.GetExcelSheet<Materia>().Select(m => (IReadOnlyList<(uint Id, bool Lost)>)
            [.. m.Item.Select(i => (i.RowId, retired.Contains(i.RowId) || items.GetRowOrDefault(i.RowId) is { IsUntradable: true }))]));
    }
}

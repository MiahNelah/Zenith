using CollectionTracker.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>R-1212: the weathers a zone can have.</summary>
internal static class WeatherReader
{
    public static IReadOnlyList<WeatherChance> Of(IDataManager data, uint territory)
    {
        if (data.GetExcelSheet<TerritoryType>().GetRowOrDefault(territory) is not { } zone || zone.WeatherRate.ValueNullable is not { } rates)
        {
            return [];
        }

        var all = new List<WeatherChance>();
        for (var i = 0; i < Math.Min(rates.Weather.Count, rates.Rate.Count); i++)
        {
            if (rates.Weather[i].RowId != 0 && rates.Rate[i] != 0)
            {
                all.Add(new WeatherChance(rates.Weather[i].RowId, rates.Rate[i]));
            }
        }

        return all;
    }
}

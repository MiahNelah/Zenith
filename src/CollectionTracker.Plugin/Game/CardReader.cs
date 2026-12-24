using CollectionTracker.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>Spec F78: the values and the type of the Triple Triad cards, from the game's sheets.</summary>
internal static class CardReader
{
    public static IReadOnlyDictionary<uint, CardFacts> Load(IDataManager data)
        => data.GetExcelSheet<TripleTriadCardResident>().Where(c => c.RowId != 0).ToDictionary(
            c => c.RowId,
            c => new CardFacts(c.RowId, c.Top, c.Right, c.Bottom, c.Left, (int)c.TripleTriadCardType.RowId, c.TripleTriadCardType.ValueNullable?.Name.ExtractText() ?? string.Empty, (int)c.TripleTriadCardRarity.RowId));
}

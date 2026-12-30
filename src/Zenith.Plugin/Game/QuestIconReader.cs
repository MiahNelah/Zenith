using Lumina.Excel.Sheets;
using Zenith.Core.Collectibles;

namespace Zenith.Game;

/// <summary>Spec R-2270.</summary>
internal static class QuestIconReader
{
    /// <summary>0 for a quest out of the journal.</summary>
    public static uint Of(Quest quest) => QuestIcons.Of(quest.JournalGenre.RowId == 0 ? 0 : quest.JournalGenre.ValueNullable?.Icon ?? 0, quest.EventIconType.RowId);
}

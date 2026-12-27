using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Zenith.Core.Collectibles;

namespace Zenith.Game;

/// <summary>Spec F174: the quests of the side contents.</summary>
internal static class SideReader
{
    /// <summary>R-1641: without those that can be done again.</summary>
    public static IReadOnlyDictionary<SideChain, IReadOnlyList<SideQuest>> Quests(IDataManager data)
    {
        var chains = SideContents.All.SelectMany(s => s.Story is { } story ? s.Others.Prepend(story) : s.Others).ToList();
        var genres = chains.Select(c => c.Genre).ToHashSet();
        var quests = data.GetExcelSheet<Quest>().Where(q => genres.Contains(q.JournalGenre.RowId) && !q.IsRepeatable && !q.Name.IsEmpty).ToList();
        return chains.ToDictionary(c => c, c => (IReadOnlyList<SideQuest>)[.. quests.Where(q => c.Has(q.JournalGenre.RowId, q.SortKey)).Select(q => new SideQuest(q.RowId, q.Name.ExtractText().TrimStart('\uE0BE', '\uE0BF', ' '), q.SortKey))]);
    }

    /// <summary>The name of the restoration of Ishgard, which no source category has.</summary>
    public static string? GenreName(IDataManager data, uint genre) => data.GetExcelSheet<JournalGenre>().GetRowOrDefault(genre)?.Name.ExtractText();
}

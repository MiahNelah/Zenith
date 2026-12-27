using Zenith.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Spec F164: those whose esteem is earned, from the game's sheets.</summary>
internal static class StandingReader
{
    /// <summary>R-1540: the custom deliveries. A line has the number of its person.</summary>
    public static StandingCatalog Deliveries(IDataManager data)
    {
        var expansions = data.GetExcelSheet<ExVersion>();
        StandingRow Row(SatisfactionNpc client)
        {
            Quest? quest = client.QuestRequired.RowId == 0 ? null : client.QuestRequired.ValueNullable;
            var level = client.Level.ValueNullable;
            var icon = client.RankParams.Select(r => (uint)Math.Max(0, r.ImageId)).FirstOrDefault(i => i != 0);
            return new StandingRow(
                client.Npc.RowId, Names.Capitalize(Plain(client.Npc.ValueNullable?.Singular.ExtractText())), icon, (int)client.RowId - 1,
                [.. client.SatisfactionNpcParams.Select((p, rank) => new StandingRank(rank, null, p.SatisfactionRequired) { Rewards = [.. p.Item.Select((item, i) => (item.RowId, (int)p.ItemCount[i], p.IsHQ[i]))] }).Skip(1)])
            {
                Level = client.LevelUnlock,
                Expansion = (int?)quest?.Expansion.RowId,
                ExpansionName = quest is { } opening ? expansions.GetRowOrDefault(opening.Expansion.RowId)?.Name.ExtractText() : null,
                Region = RegionOf(level),
                Place = MapPlaces.AtLevel(level),
                Unlock = quest is { } known ? NpcReader.QuestOf(known) : null,
                Npc = client.Npc.RowId,
                Weekly = client.DeliveriesPerWeek,
            };
        }

        return Standings.Build(data.GetExcelSheet<SatisfactionNpc>().Where(c => c.Npc.RowId != 0).Select(Row));
    }

    private static string? RegionOf(Level? level) => level?.Territory.ValueNullable?.PlaceNameRegion.ValueNullable?.Name.ExtractText();

    /// <summary>Without the German endings.</summary>
    private static string? Plain(string? name) => name?.Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal);
}

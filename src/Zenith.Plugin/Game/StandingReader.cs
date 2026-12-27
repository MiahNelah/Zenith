using Zenith.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Specs F164, F165: those whose esteem is earned, from the game's sheets.</summary>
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

    /// <summary>R-1550.</summary>
    public static StandingCatalog Tribes(IDataManager data)
    {
        var expansions = data.GetExcelSheet<ExVersion>();
        var ranks = data.GetExcelSheet<BeastReputationRank>();
        var quests = data.GetExcelSheet<Quest>().Where(q => q.BeastTribe.RowId != 0 && q.JournalGenre.RowId != 0 && !q.Name.IsEmpty).ToLookup(q => q.BeastTribe.RowId); // not the former versions, out of the journal
        StandingRow Row(BeastTribe tribe)
        {
            var own = quests[tribe.RowId].OrderBy(q => q.SortKey).Select(q => new StandingQuest(NpcReader.QuestOf(q), (int)q.BeastReputationRank.RowId, q.IsRepeatable)).ToList();
            var first = own.FirstOrDefault(q => q is { Rank: 0, Daily: false })?.Quest;
            var level = tribe.Level.ValueNullable;
            Item? currency = tribe.CurrencyItem.RowId == 0 ? null : tribe.CurrencyItem.ValueNullable;
            return new StandingRow(
                tribe.RowId, Names.Capitalize(Plain(tribe.Name.ExtractText())), tribe.IconReputation, (int)tribe.RowId - 1,
                [.. ranks.Where(r => r.RowId >= 1 && r.RowId <= tribe.MaxRank).Select(r => new StandingRank((int)r.RowId, r.Name.ExtractText(), r.RequiredReputation))])
            {
                Level = Math.Max(tribe.MinLevel, first?.Level ?? 0),
                Expansion = (int)tribe.Expansion.RowId,
                ExpansionName = expansions.GetRowOrDefault(tribe.Expansion.RowId)?.Name.ExtractText(),
                Region = RegionOf(level),
                Place = MapPlaces.AtLevel(level),
                Unlock = first,
                Currency = currency is { } known ? (known.RowId, Names.Capitalize(known.Name.ExtractText()) ?? string.Empty, known.Icon) : null,
                Quests = own,
            };
        }

        return Standings.Build(data.GetExcelSheet<BeastTribe>().Where(t => t.RowId != 0 && t.MaxRank > 0).OrderBy(t => t.Expansion.RowId).ThenBy(t => t.DisplayOrder).Select(Row));
    }

    private static string? RegionOf(Level? level) => level?.Territory.ValueNullable?.PlaceNameRegion.ValueNullable?.Name.ExtractText();

    /// <summary>Without the German endings.</summary>
    private static string? Plain(string? name) => name?.Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal);
}

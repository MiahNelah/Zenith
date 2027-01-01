using Zenith.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Specs F164, F165: those whose esteem is earned, from the game's sheets.</summary>
internal static class StandingReader
{
    /// <summary>R-1540: the custom deliveries. A line has the number of its person.</summary>
    /// <param name="scrips">The item of a currency that the game names by its rank.</param>
    public static StandingCatalog Deliveries(IDataManager data, Func<uint, uint> scrips)
    {
        var supplies = data.GetSubrowExcelSheet<SatisfactionSupply>();
        IEnumerable<StandingRequest> Asked(int rank, int supply)
            => supply > 0 && supplies.TryGetRow((uint)supply, out var lines)
                ? lines.Where(l => l.Item.RowId != 0 && Enum.IsDefined((RequestKind)l.Slot)).Select(l => l.Reward.ValueNullable is { } gives
                    ? new StandingRequest(rank, l.Item.RowId, (RequestKind)l.Slot, new RequestSpan(gives.SatisfactionLow, gives.SatisfactionHigh), new RequestSpan(gives.GilLow, gives.GilHigh),
                        [.. gives.SatisfactionSupplyRewardData.Select(d => (Item: scrips(d.RewardCurrency), Count: new RequestSpan(d.QuantityLow, d.QuantityHigh))).Where(d => d.Item != 0)])
                    : new StandingRequest(rank, l.Item.RowId, (RequestKind)l.Slot, default, default, []))
                : [];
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
                Requests = [.. client.SatisfactionNpcParams.SelectMany((p, rank) => rank == 0 ? [] : Asked(rank, p.SupplyIndex))], // R-1582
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
        var special = data.GetExcelSheet<SpecialShop>();
        var counters = data.GetExcelSheet<GilShop>().Where(s => s.Quest.RowId != 0).ToLookup(s => s.Quest.RowId, s => s.RowId);
        var sold = data.GetSubrowExcelSheet<GilShopItem>();
        StandingGood Sold(uint shop, uint item, uint tribe, params IEnumerable<uint> asked) // R-1580
        {
            var needs = asked.Where(q => q != 0).Select(q => data.GetExcelSheet<Quest>().GetRowOrDefault(q)).OfType<Quest>().ToList();
            var ranks = needs.Where(q => q.BeastTribe.RowId == tribe).Select(q => (int)q.BeastReputationRank.RowId + 1).ToList(); // the quest of a rank opens the next one
            var other = needs.Where(q => q.BeastTribe.RowId != tribe && !q.Name.IsEmpty).Select(q => (Quest?)q).FirstOrDefault();
            return new StandingGood(shop, item, other is null ? ranks.DefaultIfEmpty(0).Max() : 0, other is { } known ? NpcReader.QuestOf(known) : null);
        }

        IEnumerable<StandingGood> GoodsOf(BeastTribe tribe)
        {
            var currency = tribe.CurrencyItem.RowId;
            var exchanged = currency == 0 ? [] : special.Where(s => s.Item.Any(l => l.ItemCosts.Any(c => c.ItemCost.RowId == currency && c.CurrencyCost > 0)))
                .SelectMany(s => s.Item.SelectMany(l => l.ReceiveItems.Where(r => r.Item.RowId != 0).Select(r => Sold(s.RowId, r.Item.RowId, tribe.RowId, l.Quest.RowId))));
            var bought = quests[tribe.RowId].SelectMany(q => counters[q.RowId].Select(s => (Shop: s, Quest: q.RowId))).Distinct()
                .SelectMany(s => sold.TryGetRow(s.Shop, out var lines) ? lines.Where(l => l.Item.RowId != 0).Select(l => Sold(s.Shop, l.Item.RowId, tribe.RowId, l.QuestRequired.Select(q => q.RowId).Append(s.Quest))) : []);
            return exchanged.Concat(bought);
        }

        StandingRow Row(BeastTribe tribe)
        {
            var own = quests[tribe.RowId].OrderBy(q => q.SortKey).Select(q => new StandingQuest(NpcReader.QuestOf(q), (int)q.BeastReputationRank.RowId, q.IsRepeatable) { Picture = q.Icon, Locks = [.. q.QuestLock.Select(l => l.RowId).Where(l => l != 0)], Reputation = q.ReputationReward, Gains = QuestFactsReader.GainsOf(data, q) }).ToList();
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
                Goods = [.. GoodsOf(tribe)],
            };
        }

        return Standings.Build(data.GetExcelSheet<BeastTribe>().Where(t => t.RowId != 0 && t.MaxRank > 0).OrderBy(t => t.Expansion.RowId).ThenBy(t => t.DisplayOrder).Select(Row));
    }

    private static string? RegionOf(Level? level) => level?.Territory.ValueNullable?.PlaceNameRegion.ValueNullable?.Name.ExtractText();

    /// <summary>Without the German endings.</summary>
    internal static string? Plain(string? name) => name?.Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal);
}

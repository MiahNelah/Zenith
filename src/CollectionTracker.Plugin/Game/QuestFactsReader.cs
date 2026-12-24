using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>Spec R-622 to R-624: what the sheets say about one quest, read when it is shown.</summary>
internal static class QuestFactsReader
{
    /// <summary>ItemRewardType: what the reward columns hold.</summary>
    private const byte ByGender = 3;
    private const byte ByCase = 5;
    private const byte ByJob = 6;
    private const byte ByRank = 7;

    public static QuestFacts? Read(IDataManager data, uint id)
    {
        if (!data.GetExcelSheet<Quest>().TryGetRow(id, out var quest))
        {
            return null;
        }

        var level = (uint)(quest.ClassJobLevel[0] + quest.QuestLevelOffset);
        return new QuestFacts
        {
            Place = PlaceOf(quest),
            JobName = quest.ClassJobCategory0.ValueNullable?.Name.ExtractText(),
            ExpansionName = quest.Expansion.ValueNullable?.Name.ExtractText(),
            Interval = quest.RepeatIntervalType,
            Experience = data.GetExcelSheet<ParamGrow>().TryGetRow(level, out var grow) ? QuestInfo.Experience(quest.ExpFactor, grow.ScaledQuestXP, grow.QuestExpModifier) : 0,
            Gil = quest.GilReward,
            Gains = GainsOf(data, quest),
            Banner = quest.Icon,
            Bell = (quest.BellStart, quest.BellEnd),
            ReputationGain = quest.ReputationReward,
            Tribe = quest.BeastTribe.RowId == 0 ? null : quest.BeastTribe.ValueNullable?.Name.ExtractText(),
        };
    }

    private static QuestPlace? PlaceOf(Quest quest)
    {
        var giver = quest.IssuerStart.TryGetValue<ENpcResident>(out var npc) ? npc.Singular.ExtractText()
            : quest.IssuerStart.TryGetValue<EObjName>(out var thing) ? thing.Singular.ExtractText()
            : null;
        if (quest.IssuerLocation.RowId == 0 || quest.IssuerLocation.ValueNullable is not { } at || at.Map.RowId == 0 || at.Map.ValueNullable is not { } map)
        {
            return string.IsNullOrWhiteSpace(giver) ? null : new QuestPlace(giver, null, 0, 0, 0, 0, 0);
        }

        var territory = map.TerritoryType.RowId != 0 ? map.TerritoryType.RowId : at.Territory.RowId; // a story version of a zone shares its map
        return new QuestPlace(giver, map.PlaceName.ValueNullable?.Name.ExtractText(), at.X, at.Y, at.Z, territory, at.Map.RowId, map.SizeFactor, map.OffsetX, map.OffsetY);
    }

    /// <summary>R-691: the items a quest gives, whatever the condition.</summary>
    public static IEnumerable<uint> ItemsOf(IDataManager data, Quest quest) => GainsOf(data, quest).Where(g => g.Kind == QuestGainKind.Item).Select(g => g.Id);

    /// <summary>R-1240: the quests that surely give a piece of an outfit, by the line of their tab; a coffer counts for what it holds.</summary>
    public static IReadOnlyList<QuestOffer> Offers(IDataManager data, GameDataCatalog catalog)
    {
        var pieces = catalog.Sets.SelectMany(s => s.Pieces).Select(p => ItemIds.Normalize(p.ItemId)).ToHashSet();
        var containers = catalog.Origins.Supplement.Containers;
        var offers = new List<QuestOffer>();
        foreach (var quest in data.GetExcelSheet<Quest>().Where(q => q.JournalGenre.RowId != 0))
        {
            if (catalog.Quests.LineOf(quest.RowId) is not { } line)
            {
                continue;
            }

            var given = GainsOf(data, quest).Where(g => g.Kind == QuestGainKind.Item && g.Rule is QuestGainRule.Given or QuestGainRule.ByGender && g.Job is null) // what depends on the job is not sure
                .SelectMany(g => containers.TryGetValue(g.Id, out var held) ? held.Append(g.Id) : [g.Id]).Select(ItemIds.Normalize).ToHashSet();
            if (given.Overlaps(pieces))
            {
                offers.Add(new QuestOffer(line.Id, line.Name ?? string.Empty, line.Icon, given));
            }
        }

        return offers;
    }

    /// <summary>R-1395.</summary>
    public static Facet Rewards(IDataManager data, GameDataCatalog catalog)
        => QuestOutfits.Rewards(
            data.GetExcelSheet<Quest>().Where(q => q.JournalGenre.RowId != 0).Select(q => (Line: catalog.Quests.LineOf(q.RowId)?.Id, Quest: q)).Where(q => q.Line is not null)
                .Select(q => (q.Line!.Value, (IReadOnlyList<QuestGain>)GainsOf(data, q.Quest))),
            catalog.Sets,
            catalog.Origins.Supplement.Containers.ToDictionary(c => c.Key, c => (IReadOnlyList<uint>)[.. c.Value]),
            Ui.L.Language);

    private static List<QuestGain> GainsOf(IDataManager data, Quest quest)
    {
        var gains = new List<QuestGain>();
        var items = data.GetExcelSheet<Item>();
        void AddItem(uint id, int count, QuestGainRule rule = QuestGainRule.Given, string? job = null)
        {
            if (id != 0 && items.TryGetRow(id, out var item))
            {
                gains.Add(new QuestGain(QuestGainKind.Item, id, item.Name.ExtractText(), item.Icon, count, rule) { Job = job });
            }
        }

        AddItem(quest.CurrencyReward.RowId, (int)quest.CurrencyRewardCount);
        if (quest.TomestoneReward != 0 && quest.TomestoneCountReward != 0)
        {
            var kind = quest.TomestoneReward;
            AddItem(data.GetExcelSheet<TomestonesItem>().Where(t => t.Tomestones.RowId == kind).Select(t => t.Item.RowId).FirstOrDefault(), quest.TomestoneCountReward);
        }

        for (var i = 0; i < quest.Reward.Count; i++)
        {
            switch (quest.ItemRewardType)
            {
                case ByJob:
                    if (quest.Reward[i].RowId != 0 && data.GetSubrowExcelSheet<QuestClassJobReward>().TryGetRow(quest.Reward[i].RowId, out var jobs))
                    {
                        foreach (var part in jobs)
                        {
                            var job = part.ClassJobCategory.ValueNullable?.Name.ExtractText();
                            for (var k = 0; k < part.RewardItem.Count; k++)
                            {
                                AddItem(part.RewardItem[k].RowId, part.RewardAmount[k], QuestGainRule.Given, job);
                            }
                        }
                    }

                    break;
                case ByRank:
                    if (quest.Reward[i].TryGetValue<BeastRankBonus>(out var bonus))
                    {
                        AddItem(bonus.Item.RowId, 0); // the count follows the reputation
                    }

                    break;
                case ByGender:
                    AddItem(quest.Reward[i].RowId, quest.ItemCountReward[i], QuestGainRule.ByGender);
                    break;
                case ByCase:
                    AddItem(quest.Reward[i].RowId, quest.ItemCountReward[i], QuestGainRule.ByCase);
                    break;
                default:
                    AddItem(quest.Reward[i].RowId, quest.ItemCountReward[i]);
                    break;
            }
        }

        for (var i = 0; i < quest.OptionalItemReward.Count; i++)
        {
            AddItem(quest.OptionalItemReward[i].RowId, quest.OptionalItemCountReward[i], QuestGainRule.Choice);
        }

        if (quest.EmoteReward.RowId != 0 && quest.EmoteReward.ValueNullable is { } emote)
        {
            gains.Add(new QuestGain(QuestGainKind.Emote, emote.RowId, emote.Name.ExtractText(), emote.Icon));
        }

        if (quest.ActionReward.RowId != 0 && quest.ActionReward.ValueNullable is { } action)
        {
            gains.Add(new QuestGain(QuestGainKind.Action, action.RowId, action.Name.ExtractText(), action.Icon));
        }

        foreach (var general in quest.GeneralActionReward)
        {
            if (general.RowId != 0 && general.ValueNullable is { } row)
            {
                gains.Add(new QuestGain(QuestGainKind.Other, row.RowId, row.Name.ExtractText(), (uint)Math.Max(0, row.Icon)));
            }
        }

        if (quest.OtherReward.RowId != 0 && quest.OtherReward.ValueNullable is { } other)
        {
            gains.Add(new QuestGain(QuestGainKind.Other, other.RowId, other.Name.ExtractText(), other.Icon));
        }

        return gains;
    }
}

using Zenith.Core.Collectibles;
using Zenith.Core.Outfits;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Spec F262: the conditions of the quests that the sheets hold besides the level, the quests and the duties.</summary>
internal sealed class QuestGateReader(IDataManager data)
{
    private const uint FirstQuest = 0x10000; // R-2514: under it, an unlock of the game

    private readonly Dictionary<uint, string> notes = data.GetExcelSheet<MKDLore>().Where(n => n.UnlockLink != 0).GroupBy(n => (uint)n.UnlockLink).ToDictionary(g => g.Key, g => g.First().Name.ExtractText());

    private readonly Dictionary<uint, string> spells = data.GetExcelSheet<AozAction>().Where(a => a.Action.ValueNullable?.UnlockLink.RowId is > 0)
        .GroupBy(a => a.Action.Value.UnlockLink.RowId).ToDictionary(g => g.Key, g => g.First().Action.Value.Name.ExtractText());

    /// <summary>R-2511, R-2512.</summary>
    public IReadOnlyList<QuestGate> Of(Quest quest, string? reputation)
    {
        const ushort Full = ushort.MaxValue; // BeastReputationValue: all the points of the rank
        var gates = new List<QuestGate>();
        if (quest is { SatisfactionNpc.RowId: not 0, SatisfactionLevel: not 0 })
        {
            gates.Add(new QuestGate(QuestGateKind.Client, quest.SatisfactionNpc.RowId, Name(StandingReader.Plain(quest.SatisfactionNpc.ValueNullable?.Npc.ValueNullable?.Singular.ExtractText())), quest.SatisfactionLevel));
        }

        if (quest is { BeastTribe.RowId: not 0, BeastReputationRank.RowId: not 0 })
        {
            gates.Add(new QuestGate(QuestGateKind.Tribe, quest.BeastTribe.RowId, reputation ?? string.Empty, (int)quest.BeastReputationRank.RowId, quest.BeastReputationValue == Full ? quest.BeastReputationRank.ValueNullable?.RequiredReputation ?? 0 : quest.BeastReputationValue));
        }

        if (quest.GrandCompanyRank.RowId != 0)
        {
            gates.Add(new QuestGate(QuestGateKind.Company, quest.GrandCompany.RowId, CompanyRank(quest.GrandCompany.RowId, quest.GrandCompanyRank.RowId), (int)quest.GrandCompanyRank.RowId));
        }

        if (quest.MountRequired.RowId != 0)
        {
            gates.Add(new QuestGate(QuestGateKind.Mount, quest.MountRequired.RowId, Name(quest.MountRequired.ValueNullable?.Singular.ExtractText())));
        }

        gates.AddRange(Asked(quest).Where(a => a < FirstQuest).Select(a => new QuestGate(QuestGateKind.Unlock, a, notes.GetValueOrDefault(a) ?? string.Empty)));
        gates.AddRange(QuestGates.Known(quest.RowId));
        gates.AddRange(quest.PreviousQuest.Where(p => p.RowId != 0).SelectMany(p => p.ValueNullable is { } before ? Learnt(before) : [])); // R-2518
        if (quest.IsHouseRequired)
        {
            gates.Add(new QuestGate(QuestGateKind.House, 0, string.Empty));
        }

        return gates;
    }

    /// <summary>R-2510: the quests asked in all, and whether one is enough.</summary>
    public (IReadOnlyList<uint> Quests, bool Any) Previous(Quest quest)
    {
        const byte One = 2;
        List<uint> usual = [.. quest.PreviousQuest.Select(p => p.RowId).Where(p => p != 0)];
        var any = quest.PreviousQuestJoin == One && usual.Count > 1;
        List<uint> more = [.. Asked(quest).Where(a => a >= FirstQuest).Except(usual)];
        return more.Count == 0 || any ? (usual, any) : ([.. usual, .. more], false); // no quest of the game has one of several, then others
    }

    public string CompanyRank(uint company, uint rank) => Name(company switch
    {
        1 => data.GetExcelSheet<GCRankLimsaMaleText>().GetRowOrDefault(rank)?.NameRank.ExtractText(),
        2 => data.GetExcelSheet<GCRankGridaniaMaleText>().GetRowOrDefault(rank)?.NameRank.ExtractText(),
        _ => data.GetExcelSheet<GCRankUldahMaleText>().GetRowOrDefault(rank)?.NameRank.ExtractText(),
    });

    /// <summary>R-2518: the spell a blue mage quest sends the player to learn before the next one.</summary>
    private IEnumerable<QuestGate> Learnt(Quest quest)
        => quest.QuestParams.Where(p => p.ScriptInstruction.ExtractText().StartsWith("REWARD_AOZ_ACTION", StringComparison.Ordinal) && spells.ContainsKey(p.ScriptArg))
            .Select(p => new QuestGate(QuestGateKind.Spell, p.ScriptArg, Name(spells[p.ScriptArg])));

    private IEnumerable<uint> Asked(Quest quest)
        => data.GetExcelSheet<QuestAcceptAdditionCondition>().GetRowOrDefault(quest.RowId) is { } more
            ? new[] { more.Requirement0.RowId, more.Requirement1.RowId, more.Unknown0 }.Where(a => a != 0) : [];

    private static string Name(string? name) => Names.Capitalize(name?.Trim()) ?? string.Empty;
}

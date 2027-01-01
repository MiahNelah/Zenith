using Zenith.Core.Localization;

namespace Zenith.Core.Collectibles;

/// <summary>R-2511.</summary>
public enum QuestGateKind
{
    /// <summary>The satisfaction of a custom delivery client.</summary>
    Client,

    /// <summary>The reputation with an allied society.</summary>
    Tribe,

    /// <summary>The rank in the Grand Company.</summary>
    Company,

    Mount,

    /// <summary>R-2514: an unlock of the game; <see cref="QuestGate.Name"/> is empty when nothing names it.</summary>
    Unlock,

    /// <summary>Never checked: the plugin does not read it.</summary>
    House,

    /// <summary>R-2517: a level of a side content; <see cref="QuestGate.Id"/> is the <see cref="SideLevel"/>.</summary>
    Level,

    /// <summary>R-2519: the visions of the island. Never checked, as for a house.</summary>
    Vision,

    /// <summary>R-2518: a blue magic spell; <see cref="QuestGate.Id"/> is its unlock.</summary>
    Spell,
}

/// <summary>Spec F262: what a quest asks besides a level, other quests and duties. <see cref="Id"/>: the row in the sheet of its kind.</summary>
public sealed record QuestGate(QuestGateKind Kind, uint Id, string Name, int Rank = 0, int Points = 0);

/// <summary><see cref="Met"/>: null when it is not known; <see cref="Now"/>: where the character is, when it is not enough.</summary>
public readonly record struct GateState(bool? Met, string? Now = null);

public static class QuestGates
{
    // R-2517: only the server checks these, no sheet holds them. From the public wikis.
    private static readonly Dictionary<uint, (SideLevel Level, int Rank)> Levels = new()
    {
        [70181] = (SideLevel.Sanctuary, 9),
        [70265] = (SideLevel.Sanctuary, 12),
        [70299] = (SideLevel.Sanctuary, 15),
        [70329] = (SideLevel.Sanctuary, 19),
        [69481] = (SideLevel.Resistance, 5),
        [69482] = (SideLevel.Resistance, 6),
        [69483] = (SideLevel.Resistance, 7),
        [69484] = (SideLevel.Resistance, 8),
        [69485] = (SideLevel.Resistance, 9),
        [69486] = (SideLevel.Resistance, 9),
        [69487] = (SideLevel.Resistance, 10),
        [71054] = (SideLevel.Knowledge, 40),
    };

    private static readonly HashSet<uint> Visions = [70181, 70299, 70329]; // R-2519

    /// <summary>R-2517, R-2519: what is known of a quest without the sheets.</summary>
    public static IReadOnlyList<QuestGate> Known(uint quest)
        => !Levels.TryGetValue(quest, out var asked) ? []
            : Visions.Contains(quest) ? [new(QuestGateKind.Level, (uint)asked.Level, string.Empty, asked.Rank), new(QuestGateKind.Vision, 0, string.Empty)]
            : [new(QuestGateKind.Level, (uint)asked.Level, string.Empty, asked.Rank)];

    /// <summary>R-2517: against the last level seen; one never seen does not open the quest.</summary>
    public static GateState Of(QuestGate gate, SideLevelsSeen seen, Language language)
    {
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(seen);
        return !seen.Levels.TryGetValue((SideLevel)gate.Id, out var now) ? new GateState(false, Loc.Get(language, Text.GateUnseen))
            : now >= gate.Rank ? new GateState(true)
            : new GateState(false, QuestInfo.Number(now, language));
    }

    /// <summary>R-2511, R-2512: a higher rank, or this one with enough points.</summary>
    public static GateState Of(QuestGate gate, Standing now, Func<int, string> rankName, Language language)
    {
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(rankName);
        return now.Rank > gate.Rank || (now.Rank == gate.Rank && now.Points >= gate.Points) ? new GateState(true)
            : new GateState(false, now.Rank == gate.Rank ? $"{QuestInfo.Number(now.Points, language)} / {QuestInfo.Number(gate.Points, language)}" : rankName(now.Rank));
    }

    /// <summary>R-2513: a label and a value.</summary>
    public static (string Label, string Value) Told(QuestGate gate, Language language)
    {
        ArgumentNullException.ThrowIfNull(gate);
        string T(Text text) => Loc.Get(language, text);
        return gate.Kind switch
        {
            QuestGateKind.Client => (T(Text.RequestPoints), $"{gate.Name}, {Loc.Format(language, Text.GateRank, gate.Rank)}"),
            QuestGateKind.Tribe => (T(Text.InfoReputation), gate.Name),
            QuestGateKind.Company => (T(Text.VoyageRank), gate.Name),
            QuestGateKind.Mount => (T(Text.GateMount), gate.Name),
            QuestGateKind.Level => (T((SideLevel)gate.Id switch { SideLevel.Sanctuary => Text.SideSanctuary, SideLevel.Resistance => Text.SideResistance, SideLevel.Elemental => Text.SideElemental, _ => Text.SideKnowledge }), QuestInfo.Number(gate.Rank, language)),
            QuestGateKind.Vision => (T(Text.InfoOther), T(Text.GateVision)),
            QuestGateKind.Spell => (T(Text.InfoOther), Loc.Format(language, Text.GateSpell, gate.Name)),
            QuestGateKind.House => (T(Text.InfoOther), T(Text.GateHouse)),
            _ => (T(Text.InfoOther), gate.Name.Length == 0 ? T(Text.GateUnlock) : Loc.Format(language, Text.GateNote, gate.Name)),
        };
    }
}

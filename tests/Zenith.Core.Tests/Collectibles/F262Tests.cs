using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F262: what a quest asks besides a level, quests and duties.</summary>
[Trait("Feature", "F262")]
public sealed class F262Tests
{
    private static readonly QuestGate Client = new(QuestGateKind.Client, 10, "Margrat", 5);
    private static readonly QuestGate Tribe = new(QuestGateKind.Tribe, 12, "Pixies (Ami)", 3, 510);

    private static QuestRow Quest(uint id, params uint[] previous) => new(id, $"Quête {id}", 0, 0, 1, 0) { Previous = previous, SectionKey = "x", Category = 1 };

    private static QuestProgress Progress(uint[] done, Func<QuestGate, GateState>? gate = null, Func<uint, int, bool>? begun = null)
        => new(done.Contains, _ => 90, 0, _ => true) { Gate = gate ?? (_ => default), Begun = begun ?? ((_, _) => false) };

    private static uint[] Available(QuestProgress progress, params QuestRow[] quests) => [.. Quests.Available(new QuestGraph(quests), progress).Order()];

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, true)] // not known: as before
    [Trait("Spec", "R-2511")]
    public void A_condition_that_is_not_met_closes_the_quest(bool? met, bool open)
        => Assert.Equal(open, Available(Progress([1], _ => new GateState(met)), Quest(1), Quest(2, 1) with { Gates = [Client] }).Contains(2u));

    [Fact]
    [Trait("Spec", "R-2511")]
    public void Every_condition_counts()
        => Assert.Empty(Available(Progress([], g => new GateState(g == Client)), Quest(2) with { Gates = [Client, Tribe] }));

    [Theory]
    [InlineData(2, 900, false, "rang 2")]
    [InlineData(3, 509, false, "509 / 510")]
    [InlineData(3, 510, true, null)]
    [InlineData(4, 0, true, null)]
    [Trait("Spec", "R-2512")]
    public void A_rank_is_reached_with_its_points(int rank, int points, bool met, string? now)
        => Assert.Equal(new GateState(met, now), QuestGates.Of(Tribe, new Standing(rank, points), r => $"rang {r}", Language.French));

    [Theory]
    [InlineData(4, 255, false)]
    [InlineData(5, 0, true)]
    [Trait("Spec", "R-2511")]
    public void A_client_asks_for_a_rank_alone(int rank, int points, bool met)
        => Assert.Equal(met, QuestGates.Of(Client, new Standing(rank, points), r => $"{r}", Language.French).Met);

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    [Trait("Spec", "R-2515")]
    public void A_quest_under_way_may_be_enough(int step, bool open)
        => Assert.Equal(open, Available(Progress([], begun: (q, s) => q == 1 && step >= s), Quest(1), Quest(2, 1) with { Begun = (1, 4) }).Contains(2u));

    [Fact]
    [Trait("Spec", "R-2515")]
    [Trait("Category", "Adversarial")]
    public void The_other_quests_are_still_to_be_completed()
    {
        QuestRow[] quests = [Quest(1), Quest(3), Quest(2, 1, 3) with { Begun = (1, 4) }, Quest(4, 1)];
        Assert.Equal([1u, 3u], Available(Progress([], begun: (_, _) => true), quests));
        Assert.Equal([1u, 2u], Available(Progress([3], begun: (_, _) => true), quests)); // not 4, which asks for the whole quest
    }

    [Theory]
    [InlineData(70329, 18, false, "18")]
    [InlineData(70329, 19, true, null)]
    [InlineData(70265, 12, true, null)]
    [InlineData(70329, null, false, "inconnu, à lire sur place")] // never seen
    [Trait("Spec", "R-2517")]
    public void A_level_of_a_side_content_is_the_last_one_seen(uint quest, int? level, bool met, string? now)
    {
        var seen = SideLevelsSeen.Empty.With(level is { } l ? [KeyValuePair.Create(SideLevel.Sanctuary, l), KeyValuePair.Create(SideLevel.Resistance, 25)] : [KeyValuePair.Create(SideLevel.Resistance, 25)], []);
        Assert.Equal(new GateState(met, now), QuestGates.Of(QuestGates.Known(quest)[0], seen, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-2517")]
    public void The_known_conditions_are_told()
    {
        Assert.Empty(QuestGates.Known(70330));
        Assert.Equal([("Rang de félicité", "19"), ("Autre", "les visions de l'île à ce rang (non vérifié)")], QuestGates.Known(70329).Select(g => QuestGates.Told(g, Language.French)));
        Assert.Equal(("Rang de résistant", "10"), QuestGates.Told(Assert.Single(QuestGates.Known(69487)), Language.French));
        Assert.Equal(("Niveau de savoir", "40"), QuestGates.Told(Assert.Single(QuestGates.Known(71054)), Language.French));
        Assert.Equal("le sort de mage bleu Suceur de sang", QuestGates.Told(new QuestGate(QuestGateKind.Spell, 114, "Suceur de sang"), Language.French).Value); // R-2518
    }

    [Fact]
    [Trait("Spec", "R-2513")]
    public void The_sheet_tells_the_condition_and_where_the_character_is()
    {
        QuestInfoRow Row(QuestGate gate, QuestProgress? progress, string? reputation = null)
            => QuestInfo.Build(Quest(2) with { Gates = [gate], Reputation = reputation }, new QuestFacts(), QuestNeeds.None, progress, [], _ => null, _ => null, Language.French).Rows
                .Single(r => r.Label is "Satisfaction" or "Réputation" or "Autre");
        var away = Progress([], g => QuestGates.Of(g, new Standing(3, 20), r => $"rang {r}", Language.French));
        Assert.Equal(("Margrat, rang 5 (actuel : rang 3)", false), (Row(Client, away).Value, Row(Client, away).Met));
        Assert.Equal("Pixies (Ami) (actuel : 20 / 510)", Row(Tribe, away, "Pixies (Ami)").Value); // once, not twice
        Assert.Equal(("Margrat, rang 5", null), (Row(Client, null).Value, Row(Client, null).Met));
        Assert.Null(Row(Client, Progress([2], _ => new GateState(false, "x"))).Met); // done: nothing to check
        Assert.Equal("un déblocage du jeu", Row(new QuestGate(QuestGateKind.Unlock, 17, string.Empty), null).Value);
        Assert.Equal("la note Forteresse perdue", Row(new QuestGate(QuestGateKind.Unlock, 509, "Forteresse perdue"), null).Value);
    }
}

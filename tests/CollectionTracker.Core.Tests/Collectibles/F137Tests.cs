using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F137")]
[Trait("Spec", "R-1349")]
public sealed class F137Tests
{
    private static readonly QuestFacts Full = new()
    {
        Bell = (1800, 600),
        ReputationGain = 10,
        Tribe = "amalj'aa",
        Banner = 100056,
    };

    private static QuestCard Card(QuestFacts facts, QuestProgress? progress = null) => F58Data.Card(facts: facts, progress: progress);

    [Fact]
    public void The_hours_are_in_the_head_and_the_reputation_in_the_rewards()
    {
        Assert.Contains(Card(Full).On(QuestPage.Head), r => r.Value == "18:00–6:00");
        Assert.Contains(Card(Full).On(QuestPage.Rewards), r => r.Value == "+10 (Amalj'aa)");
        Assert.Equal(100056u, Card(Full).Banner);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_quest_without_facts_has_no_hour_and_no_banner()
    {
        var card = Card(new QuestFacts());
        Assert.DoesNotContain(card.On(QuestPage.Head), r => r.Wraps || r.Value.Contains(':', StringComparison.Ordinal));
        Assert.Equal(0u, card.Banner);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Midnight_to_dawn_is_an_hour_too()
        => Assert.Contains(Card(new QuestFacts { Bell = (0, 530) }).On(QuestPage.Head), r => r.Value == "0:00–5:30");

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [Trait("Category", "Adversarial")]
    public void No_reputation_no_line(int gain)
        => Assert.DoesNotContain(Card(Full with { ReputationGain = gain }).On(QuestPage.Rewards), r => r.Value.Contains("malj", StringComparison.Ordinal));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_tribe_without_name_leaves_the_number()
        => Assert.Contains(Card(Full with { Tribe = " " }).On(QuestPage.Rewards), r => r.Value == "+10");
}

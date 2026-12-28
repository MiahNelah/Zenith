using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F191")]
public sealed class F191Tests
{
    private static StandingQuest Quest(uint id, params uint[] locks) => new(new NpcQuest(id, $"q{id}", 1), 1, false) { Locks = locks };

    /// <summary>As the Qitari: 1, then 2 or 3, then 4.</summary>
    private static readonly StandingRow Row = new(13, "Qitari", 0, 1, []) { Quests = [Quest(1), Quest(2, 3), Quest(3, 2), Quest(4)] };

    private static (int Owned, int Total, uint[] Shown) Story(params uint[] done)
    {
        var card = StandingCards.Card(CollectibleKind.Tribe, Row, null, false, q => done.Contains(q) ? RowStatus.Owned : RowStatus.Missing, _ => false, [], Language.French);
        var count = card.Counts.Single(c => c.Label == Loc.Get(Language.French, Text.SideStory));
        return (count.Owned, count.Total, [.. card.Steps.Select(s => s.Quest.Id)]);
    }

    [Fact]
    [Trait("Spec", "R-1810")]
    public void A_choice_counts_once()
    {
        var before = Story();
        Assert.Equal((0, 3), (before.Owned, before.Total));
        Assert.Equal([1u, 2u, 3u, 4u], before.Shown);
        var after = Story(1, 3, 4);
        Assert.Equal((3, 3), (after.Owned, after.Total));
        Assert.Equal([1u, 3u, 4u], after.Shown);
    }

    [Theory]
    [Trait("Spec", "R-1810")]
    [Trait("Category", "Adversarial")]
    [InlineData(2u)]
    [InlineData(3u)]
    public void The_total_does_not_move_with_the_choice(uint chosen)
    {
        var (owned, total, shown) = Story(1, chosen);
        Assert.Equal((2, 3), (owned, total));
        Assert.Equal([1u, chosen, 4u], shown);
    }
}

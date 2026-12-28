using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F193")]
public sealed class F193Tests
{
    private static readonly JobRow Paladin = new(19, "Paladin", 62119, JobRole.Tank, 100, 1) { ByQuest = true };

    private static readonly Dictionary<int, int> Experience = new() { [87] = 780 };

    private static readonly (uint, RowStatus?)[] Quests = [(10, RowStatus.Owned), (11, RowStatus.Owned), (12, RowStatus.Missing)];

    private static LootItem Outfit(uint id, RowStatus status) => new(id, $"o{id}", 1, true, new QuestState(status, string.Empty, new WishLink("Outfit", id, null)));

    private static JobCard Card(JobLevel? at, bool masked = false, (uint, RowStatus?)[]? quests = null, params LootItem[] outfits)
        => JobCards.Card(Paladin, at, Experience, masked, quests ?? Quests, outfits, Language.French);

    [Fact]
    [Trait("Spec", "R-1830")]
    public void What_a_card_tells()
    {
        var card = Card(new JobLevel(87, 120, true), false, null, Outfit(1, RowStatus.Owned), Outfit(2, RowStatus.Missing));
        Assert.Equal([(120, 780), (2, 3), (1, 2)], card.Counts.Select(c => (c.Owned, c.Total)));
        Assert.Equal((87, 11u, false), (card.Level, card.Image, card.Done));
        Assert.Equal([2u, 1u], card.Outfits.Select(o => o.Id));
    }

    [Fact]
    [Trait("Spec", "R-1830")]
    [Trait("Category", "Adversarial")]
    public void Locked_unknown_or_hidden()
    {
        Assert.Equal(0, Card(new JobLevel(87, 120, false)).Level); // the level of its class
        Assert.Null(Card(null).Level);
        var hidden = Card(new JobLevel(100, 0, true), true, null, Outfit(1, RowStatus.Missing));
        Assert.True(hidden is { Masked: true, Image: 0, Outfits.Count: 0 });
        Assert.NotEqual("Paladin", hidden.Title);
    }

    [Fact]
    [Trait("Spec", "R-1831")]
    public void Done_at_the_last_level_with_its_quests()
    {
        (uint, RowStatus?)[] all = [(10, RowStatus.Owned)];
        var top = new JobLevel(100, 0, true);
        JobCard[] cards = [Card(top), Card(top, false, all, Outfit(1, RowStatus.Missing)), Card(new JobLevel(87, 0, true), false, all), Card(top, false, [])];
        Assert.Equal([false, true, false, true], cards.Select(c => c.Done));
        Assert.Equal(2, JobCards.Filter(cards, StandingFilter.Finished).Count);
        Assert.Equal(2, JobCards.Filter(cards, StandingFilter.Unfinished).Count);
        Assert.Single(JobCards.Filter([Card(null)], StandingFilter.Finished)); // nothing is known
    }
}

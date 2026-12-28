using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F196")]
public sealed class F196Tests
{
    private static LogPage Page(uint id, int position, bool company = false)
        => new(id, $"Page {id}", company ? 9 : 0, position, company ? "Maelstrom" : "Gladiateur", company, [new LogTarget(id + 1, "rat", 5, 3, "Thanalan central", "Puits"), new LogTarget(id + 2, "loup", 6, 2, "Thanalan central, Noscea")]);

    private static readonly LogCatalog Catalog = HuntingLogs.Build([Page(10001, 0), Page(10002, 1), Page(10011, 10), Page(1000001, 0, true)]);

    private static IReadOnlyList<LogCard> Cards(uint company, LogProgress? progress, params uint[] done)
        => LogCards.Build(Catalog, _ => progress, p => done.Contains(p.Id), company, Language.French);

    [Fact]
    [Trait("Spec", "R-1860")]
    public void What_is_left_of_the_rank()
    {
        var card = Cards(1, new LogProgress(0, [[3, 2], [3, 1]]), 10001)[0];
        Assert.Equal((1u, 1, 2, 10002u), (card.Owner, card.Rank, card.Ranks, card.Next));
        Assert.Equal([(1, 2), (1, 3)], card.Counts.Select(c => (c.Owned, c.Total)));
        var monster = Assert.Single(card.Left);
        Assert.Equal(new InfoTarget(InfoKind.Monster, 10004), monster.Page);
        Assert.Contains("1 / 2", monster.Hint, StringComparison.Ordinal);
        Assert.Equal(["Thanalan central", "Noscea"], card.Zones);
        Assert.Equal(2, Cards(1, null, 10001, 10002)[0].Rank); // on to the next one
    }

    [Fact]
    [Trait("Spec", "R-1861")]
    public void Filters()
    {
        var cards = Cards(2, null, 10001, 10002, 10011);
        Assert.True(cards[0] is { Done: true, Left.Count: 0, Next: 10001 });
        Assert.Equal([1u], LogCards.Filter(cards, StandingFilter.Finished).Select(c => c.Owner));
        Assert.Empty(LogCards.Filter(cards, StandingFilter.Unfinished)); // the other log is of another company
        Assert.Single(LogCards.Filter(Cards(1, null, 10001, 10002, 10011), StandingFilter.Unfinished));
    }

    [Fact]
    [Trait("Spec", "R-1860")]
    [Trait("Category", "Adversarial")]
    public void Nothing_is_known()
    {
        var cards = LogCards.Build(Catalog, _ => null, _ => null, 0, Language.French);
        Assert.All(cards, c => Assert.True(c is { Known: false, Done: false, Counts.Count: 0, Progress: (0, 0) }));
        Assert.All(cards[0].Left, m => Assert.Null(m.State));
        Assert.Equal(cards.Count, LogCards.Filter(cards, StandingFilter.Finished).Count);
    }
}

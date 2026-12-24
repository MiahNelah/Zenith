using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F151")]
public sealed class F151Tests
{
    [Theory]
    [Trait("Spec", "R-1430")]
    [InlineData(RowStatus.Owned, 3, 3, 2, 2)]
    [InlineData(RowStatus.Available, 3, 3, 0, 2)]
    [InlineData(RowStatus.Available, 1, 3, 0, 2)]
    [InlineData(null, 0, 3, 0, 2)]
    public void Every_run_must_be_whole(RowStatus? told, int owned, int total, int ownedThen, int totalThen)
        => Assert.Equal(told, GameEvents.Obtained([(owned, total), (ownedThen, totalThen)]));

    [Fact]
    [Trait("Spec", "R-1430")]
    [Trait("Category", "Adversarial")]
    public void A_run_without_known_reward_does_not_count()
    {
        Assert.Equal(RowStatus.Owned, GameEvents.Obtained([null, (2, 2), (0, 0)]));
        Assert.Null(GameEvents.Obtained([null, null]));
        Assert.Null(GameEvents.Obtained([(0, 0)]));
        Assert.Null(GameEvents.Obtained([]));
    }

    private static EventLine Line()
    {
        EventRow Run(uint id, int year) => new(id, "Fête", GameEvents.Seasonal, 1, new EventPeriod(0, "Starlight Celebration", new DateOnly(year, 12, 15), new DateOnly(year, 12, 31)));
        return new EventLine(1, "Fête", GameEvents.Seasonal, 1, [Run(3, 2026), Run(2, 2025), Run(1, 2024)]);
    }

    [Fact]
    [Trait("Spec", "R-1431")]
    public void Each_run_has_its_colour()
    {
        var line = Line();
        var rows = GameEvents.Fixed(line, line.Runs[1], new DateOnly(2026, 12, 24), Language.French, r => r.Id switch { 3 => RowStatus.Available, 2 => RowStatus.Owned, _ => null });
        Assert.Equal([RowStatus.Available, RowStatus.Owned, null], rows.Skip(1).Select(r => r.Tint));
    }

    [Fact]
    [Trait("Spec", "R-1431")]
    [Trait("Category", "Adversarial")]
    public void The_colour_does_not_take_the_place_of_the_state()
    {
        var line = Line();
        var now = GameEvents.Fixed(line, line.Runs[0], new DateOnly(2026, 12, 24), Language.French, _ => RowStatus.Available)[1];
        Assert.Equal((RowStatus.Owned, "En cours", RowStatus.Available), (now.Status, now.StatusText, now.Tint));
        Assert.All(GameEvents.Fixed(line, line.Runs[0], new DateOnly(2026, 12, 24), Language.French), r => Assert.Null(r.Tint)); // without character
    }

    private static ItemRow Row(Func<uint, RowStatus?>? holds)
    {
        var item = CollectibleCatalogBuilder.Build(CollectibleKind.Event, [new RawCollectible(5, "Fête", 1, 1)])[0];
        var view = CollectibleViewBuilder.Build([item], null, SourceMetadata.Empty);
        return Assert.Single(DisplayRows.Items(view, new CollectibleQuery(), s => s.Label, Language.French, new ItemRowOptions { Holds = holds }));
    }

    [Fact]
    [Trait("Spec", "R-1430")]
    [Trait("Category", "Adversarial")]
    public void A_line_of_the_list_keeps_what_it_holds()
    {
        Assert.Equal(RowStatus.Available, Row(_ => RowStatus.Available).Holds);
        Assert.Null(Row(null).Holds);
        Assert.NotEqual(Row(_ => RowStatus.Owned), Row(_ => RowStatus.Available)); // the list is drawn again
    }

    [Property]
    [Trait("Spec", "R-1430")]
    [Trait("Category", "Adversarial")]
    public bool Green_only_when_nothing_is_missing(byte[] counts)
    {
        var runs = (counts ?? []).Chunk(2).Where(c => c.Length == 2).Select(c => ((int, int)?)(Math.Min(c[0], c[1]), c[1])).ToList();
        var whole = runs.Count > 0 && runs.All(r => r!.Value.Item1 == r.Value.Item2) && runs.Any(r => r!.Value.Item2 > 0);
        return GameEvents.Obtained(runs) == RowStatus.Owned == whole;
    }
}

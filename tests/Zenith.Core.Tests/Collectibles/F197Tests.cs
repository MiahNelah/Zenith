using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F197")]
public sealed class F197Tests
{
    private static readonly CurrentZone Zone = new(3, "Hautes terres", "Coerthas", 1,
        [new(10, null), new(11, null), new(12, null, 700, "La quête"), new(13, null, 701, "Une autre")]) { Picture = 50 };

    private static CurrentCard Card(Func<uint, bool>? unlocked, bool masked = false, uint hidden = 0) => CurrentCards.Card(Zone, unlocked, masked, q => q == hidden, Language.French);

    [Fact]
    [Trait("Spec", "R-1870")]
    public void What_a_card_tells()
    {
        var card = Card(id => id is 10 or 12);
        Assert.Equal([(1, 2), (1, 2)], card.Counts.Select(c => (c.Owned, c.Total)));
        Assert.Equal([11u, 13u, 10u, 12u], card.Spots.Select(s => s.Id));
        Assert.Equal(["Vent 2", "Une autre", "Vent 1", "La quête"], card.Spots.Select(s => s.Name)); // the numbers of the sheet
        Assert.Equal((50u, (2, 4), false), (card.Image, card.Progress, card.Done));
        Assert.Equal(701u, card.Spots[1].Quest);
    }

    [Fact]
    [Trait("Spec", "R-1870")]
    [Trait("Category", "Adversarial")]
    public void Nothing_that_is_hidden()
    {
        var quest = Card(_ => false, false, 700).Spots.Single(s => s.Id == 12);
        Assert.Equal((0u, null), (quest.Quest, quest.Place));
        Assert.DoesNotContain("La quête", quest.Name + quest.Hint, StringComparison.Ordinal);
        Assert.True(Card(_ => true, true) is { Image: 0, Spots.Count: 0, Title: not "Hautes terres" });
    }

    [Fact]
    [Trait("Spec", "R-1871")]
    public void Filters()
    {
        CurrentCard[] cards = [Card(_ => true), Card(_ => false)];
        Assert.Equal([cards[0]], CurrentCards.Filter(cards, StandingFilter.Finished));
        Assert.Equal([cards[1]], CurrentCards.Filter(cards, StandingFilter.Unfinished));
        var unknown = Card(null);
        Assert.True(unknown is { Known: false, Done: false, Counts.Count: 0 });
        Assert.Single(CurrentCards.Filter([unknown], StandingFilter.Finished));
    }

    [Fact]
    [Trait("Spec", "R-1872")]
    public void Not_the_flight_of_the_first_zones()
        => Assert.Equal([3u], AetherCurrents.Build([Zone, Zone with { Id = 19, Expansion = 0 }]).Rows.Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-1873")]
    public void The_loading_screen_of_a_zone()
    {
        Assert.Equal("ui/loadingimage/-nowloading_base03.tex", ZonePicture.PathOf(ZonePicture.Of("-nowloading_base03")));
        Assert.Null(ZonePicture.PathOf(112087)); // an icon
        Assert.Null(ZonePicture.PathOf(0));
        Assert.All(new[] { null, "", "base03", "-nowloading_base3", "-nowloading_base03/../x" }, n => Assert.Equal(0u, ZonePicture.Of(n)));
        Assert.True(ZonePicture.Top + ZonePicture.Height < 1000f); // above the black edge
    }

    [Theory]
    [Trait("Spec", "R-1872")]
    [InlineData(560f, 3)]
    [InlineData(471f, 3)]
    [InlineData(100f, 1)]
    public void Whole_cards_fill_the_window(float room, int shown)
    {
        const float Gap = 6f;
        var plan = EventCards.Plan(EventCards.Even([.. Enumerable.Repeat(153f, 9), 120f], room, Gap), Gap);
        Assert.Single(plan.Heights.Distinct());
        Assert.True(plan.Heights[0] >= 153f);
        Assert.Equal(shown, InfoHeights.Window(plan, 0f, room).Count);
        Assert.True(shown == 1 || room - (plan.Tops[shown - 1] + plan.Heights[shown - 1]) < shown + 1);
        Assert.Equal((10 - shown, shown), InfoHeights.Window(plan, plan.Total - Math.Max(room, plan.Heights[0]), room));
        Assert.Empty(EventCards.Even([], room, Gap));
    }
}

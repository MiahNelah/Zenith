using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F198")]
public sealed class F198Tests
{
    private static VistaRow Row(uint id, string? place, int? expansion = 0, int from = 0, int to = 0) => new(id, $"vue {id}", 900 + id, place, "Noscea", "Prier", from, to, expansion) { Picture = 50 };

    private static readonly VistaZone Zone = Assert.Single(Vistas.Build([Row(1, "Limsa"), Row(2, " Limsa ", 0, 800, 1159), Row(3, "Limsa", 0, 1800, 459)], Language.French).Zones);

    private static VistaCard Card(Func<uint, bool>? seen, Func<uint, bool>? hides = null, Func<uint, bool>? open = null) => VistaCards.Card(Zone, seen, hides ?? (_ => false), open ?? (_ => false), Language.French);

    [Fact]
    [Trait("Spec", "R-1880")]
    public void A_card_for_each_place()
    {
        var zones = Vistas.Build([Row(5, "Kugane", 2), Row(1, "Limsa"), Row(2, "Thanalan"), Row(3, "Limsa"), Row(3, "Limsa"), Row(4, null)], Language.French).Zones;
        Assert.Equal(["Limsa", "Thanalan", "Noscea", "Kugane"], zones.Select(z => z.Name));
        Assert.Equal([1u, 3u], zones[0].Vistas.Select(v => v.Id));
    }

    [Fact]
    [Trait("Spec", "R-1880")]
    public void What_a_card_tells()
    {
        var card = Card(id => id == 1);
        Assert.Equal(("Limsa", 50u, (1, 3), false), (card.Title, card.Image, card.Progress, card.Done));
        Assert.Equal([2u, 3u, 1u], card.Spots.Select(s => s.Id));
        Assert.Contains("8:00–11:59", card.Spots[0].Hint, StringComparison.Ordinal);
        Assert.Contains("Prier", card.Spots[0].Hint, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Spec", "R-1881")]
    public void Those_of_this_hour_first()
    {
        var card = Card(id => id == 1, null, id => id is 1 or 3);
        Assert.Equal(1, card.Open); // the first one is seen
        Assert.Equal([3u, 2u, 1u], card.Spots.Select(s => s.Id));
        Assert.Equal(0, Card(null, null, _ => true).Open);
    }

    [Fact]
    [Trait("Spec", "R-1880")]
    [Trait("Category", "Adversarial")]
    public void Nothing_that_is_hidden()
    {
        var card = Card(_ => false, id => id == 2, _ => true);
        var spot = card.Spots.Single(s => s.Id == 2);
        Assert.Equal((Spoilers.Mask, Spoilers.Mask, 2), (spot.Name, spot.Hint, card.Open));
        Assert.NotEqual(902u, spot.Icon);
        Assert.True(Card(_ => false, _ => true, _ => true) is { Masked: true, Image: 0, Open: 0, Spots.Count: 0, Title: not "Limsa" });
    }

    [Theory]
    [Trait("Spec", "R-1883")]
    [InlineData(0, 50, 2, 0)]
    [InlineData(50, 300, 39, 8775)]
    [InlineData(60, 500, 50, 18750)]
    [InlineData(70, 750, 72, 40500)]
    [InlineData(80, 1020, 110, 84150)]
    [InlineData(90, 1480, 168, 186480)]
    public void Experience_of_a_vista(int level, int scaled, int modifier, int expected) => Assert.Equal(expected, Vistas.Experience(level, scaled, modifier));

    [Fact]
    [Trait("Spec", "R-1883")]
    public void Experience_of_a_card()
    {
        var zone = Zone with { Vistas = [.. Zone.Vistas.Select(v => v with { Experience = 100 })] };
        VistaCard Of(Func<uint, bool>? seen, bool hidden = false) => VistaCards.Card(zone, seen, _ => hidden, _ => false, Language.French);
        var card = Of(id => id == 1);
        Assert.Equal([(1, 3), (100, 300)], card.Bars.Select(b => (b.Owned, b.Total)));
        Assert.Equal("\uE0BC Expérience", card.Experience!.Label);
        Assert.Equal((1, 3), card.Progress); // of the vistas only
        Assert.True(Of(_ => true).Experience!.Done);
        Assert.Null(Of(null).Experience);
        Assert.Null(Of(_ => false, true).Experience);
        Assert.Single(Card(_ => false).Bars); // these give none
    }

    [Fact]
    [Trait("Spec", "R-1882")]
    public void Filters()
    {
        VistaCard[] cards = [Card(_ => true), Card(_ => false)];
        Assert.Equal([cards[0]], VistaCards.Filter(cards, StandingFilter.Finished));
        Assert.Equal([cards[1]], VistaCards.Filter(cards, StandingFilter.Unfinished));
        Assert.True(Card(null) is { Known: false, Done: false, Counts.Count: 0 });
        Assert.Single(VistaCards.Filter([Card(null)], StandingFilter.Finished));
    }

    [Fact]
    [Trait("Spec", "R-1873")]
    public void The_screen_without_a_number()
        => Assert.Equal("ui/loadingimage/-nowloading_base.tex", ZonePicture.PathOf(ZonePicture.Of("-nowloading_base")));
}

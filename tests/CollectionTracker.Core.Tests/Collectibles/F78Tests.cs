using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F78")]
public sealed class F78Tests
{
    [Fact]
    [Trait("Spec", "R-800")]
    public void The_values_go_round_the_card() => Assert.Equal(["7", "8", "3", "A"], Cards.Digits(new CardFacts(1, 7, 8, 3, 10)));

    [Fact]
    [Trait("Spec", "R-800")]
    [Trait("Category", "Adversarial")]
    public void No_card_has_no_values() => Assert.Empty(Cards.Digits(null));

    [Theory]
    [Trait("Spec", "R-800")]
    [Trait("Category", "Adversarial")]
    [InlineData(0, 0, 0, 0)]
    [InlineData(5, 5, 5, 0)]
    [InlineData(5, -1, 5, 5)]
    [InlineData(5, 5, 11, 5)]
    public void Impossible_values_are_not_shown(int top, int right, int bottom, int left) => Assert.Empty(Cards.Digits(new CardFacts(1, top, right, bottom, left)));

    [Fact]
    [Trait("Spec", "R-801")]
    [Trait("Category", "Adversarial")]
    public void A_card_without_type_says_nothing()
    {
        Assert.Null(Cards.TypeOf(null));
        Assert.Null(Cards.TypeOf(new CardFacts(1, 1, 1, 1, 1)));
        Assert.Null(Cards.TypeOf(new CardFacts(1, 1, 1, 1, 1, 3, " ")));
        Assert.Equal("Héritier", Cards.TypeOf(new CardFacts(1, 1, 1, 1, 1, 2, " Héritier ")));
    }

    [Fact]
    [Trait("Spec", "R-801")]
    public void The_types_are_a_filter_in_the_order_of_the_game()
    {
        var facet = Cards.Types([new(1, 1, 1, 1, 1, 4, "Garlemaldais"), new(2, 1, 1, 1, 1), new(3, 1, 1, 1, 1, 1, "Primordial"), new(4, 1, 1, 1, 1, 4, "Garlemaldais"), new(5, 1, 1, 1, 1, 3, " ")], "Normale");
        Assert.Equal(["Normale", "Primordial", "Garlemaldais"], facet.Options.Select(o => o.Label));
        Assert.Equal(["0"], facet.Values[2]); // R-1356
        Assert.Empty(facet.Values[5]); // a type whose name is not known is not "normal"
        Assert.Equal(facet.Values[1], facet.Values[4]);
        Assert.Contains(facet.Id, Groupings.For([facet], false));
    }

    [Fact]
    [Trait("Spec", "R-801")]
    [Trait("Category", "Adversarial")]
    public void The_same_card_twice_is_one() => Assert.Single(Cards.Types([new(1, 1, 1, 1, 1, 1, "P"), new(1, 1, 1, 1, 1, 1, "P")], "N").Values);

    [Fact]
    [Trait("Spec", "R-800")]
    public void Each_type_has_its_own_symbol()
    {
        var symbols = Enumerable.Range(1, 4).Select(t => Cards.Symbol(new CardFacts(1, 1, 1, 1, 1, t, "x"))).ToList();
        Assert.Equal([38, 60, 82, 16], symbols.Select(s => s ?? -1));
    }

    [Theory]
    [Trait("Spec", "R-800")]
    [Trait("Category", "Adversarial")]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-1)]
    public void An_unknown_type_has_no_symbol(int type) => Assert.Null(Cards.Symbol(new CardFacts(1, 1, 1, 1, 1, type, "x")));

    [Theory]
    [Trait("Spec", "R-802")]
    [InlineData(520, 208, 90, true, 208, 90)]
    [InlineData(520, 208, 72, true, 208, 72)]
    [InlineData(520, 208, 390, true, 208, 90)]
    [InlineData(520, 208, 390, false, 208, 312)]
    [InlineData(520, 208, 0, true, 208, 0)]
    public void Five_places_at_most_are_shown_above_a_category(int room, int stay, int scroll, bool below, int fixedRows, int scrolled)
        => Assert.Equal(((float)fixedRows, (float)scrolled), InfoPages.Shares(room, stay, scroll, below));

    [Theory]
    [Trait("Spec", "R-802")]
    [Trait("Category", "Adversarial")]
    [InlineData(0, 130, 130, true)]
    [InlineData(-30, 130, 130, false)]
    [InlineData(52, 1300, 1300, true)]
    public void A_tiny_window_overflows_nothing(int room, int stay, int scroll, bool below)
    {
        var (a, b) = InfoPages.Shares(room, stay, scroll, below);
        Assert.True(a >= 0 && b >= 0 && a + b <= Math.Max(0, room));
    }

    [Property]
    [Trait("Spec", "R-802")]
    public bool Everything_stays_in_the_window_and_the_places_are_never_lost(byte stay, byte scroll, bool below)
    {
        const float Room = 520f;
        var (still, moving) = (stay * 4f, scroll * 4f);
        var (a, b) = InfoPages.Shares(Room, still, moving, below);
        return a >= 0 && a <= still && b <= moving && a + b <= Room && (scroll == 0 || b > 0) && (!below || a + b < Room) && (still > Room - 168f /* five places and three lines, R-860 */ || a == still);
    }
}

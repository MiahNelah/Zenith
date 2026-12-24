using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F70")]
public sealed class PlaceTextsTests
{
    [Theory]
    [Trait("Spec", "R-706")]
    [InlineData("Morbol - Mor Dhona (15, 14)", "Morbol - Mor Dhona", "Mor Dhona", 15, 14)]
    [InlineData("Lv 1 Star Marmot - Central Thanalan (20,25)", "Lv 1 Star Marmot - Central Thanalan", "Central Thanalan", 20, 25)]
    [InlineData("Master Coeurl - Upper La Noscea (8.5, 21) ", "Master Coeurl - Upper La Noscea", "Upper La Noscea", 8.5, 21)]
    [InlineData("Lv 30 Apkallu  -  Eastern La Noscea (30, 34)", "Lv 30 Apkallu  -  Eastern La Noscea", "Eastern La Noscea", 30, 34)]
    [InlineData("Mor Dhona (15, 14)", "Mor Dhona", "Mor Dhona", 15, 14)]
    public void Coordinates_leave_the_text(string text, string shown, string zone, double x, double y) => Assert.Equal((shown, zone, x, y), PlaceTexts.Split(text));

    [Theory]
    [Trait("Spec", "R-706")]
    [Trait("Category", "Adversarial")]
    [InlineData("Dôjun Maru (2ème boss) - Château de Kugane")]
    [InlineData("Moonfire Faire (2025)")]
    [InlineData("Wamoura (soigne les alliés) - Les Pics")]
    [InlineData("Lot (1,000)")]
    [InlineData("(12, 13) avant le texte")]
    [InlineData("")]
    public void What_is_not_a_place_is_left_as_it_is(string text) => Assert.Equal((text, null, 0d, 0d), PlaceTexts.Split(text));

    [Theory]
    [Trait("Spec", "R-706")]
    [InlineData("The Peaks", "peaks")]
    [InlineData("L’Écume des cieux d'Abalathia", "L'écume des cieux d'Abalathia")]
    [InlineData("Wesern La Noscea", "Western La Noscea")]
    [InlineData("Mer des nuages", "The Sea of Clouds")]
    public void Two_writings_of_a_zone_are_one(string a, string b) => Assert.Equal(PlaceTexts.Key(a), PlaceTexts.Key(b));

    [Fact]
    [Trait("Spec", "R-706")]
    public void A_source_gets_its_place_and_loses_its_coordinates()
    {
        var place = new QuestPlace(null, "Zone", 1, 0, 2, 134, 15);
        var located = PlaceTexts.Locate(
            new SourceMetadata(new Dictionary<uint, IReadOnlyList<SetSource>> { [1] = [new SetSource("A", "Loup - Zone (1, 2)"), new SetSource("A", "Ours - Nulle part (3, 4)"), new SetSource("B", "Quête")] }),
            (zone, x, y) => (zone, x, y) == (PlaceTexts.Key("Zone"), 1, 2) ? place : null);
        Assert.Equal([new SetSource("A", "Loup - Zone") { Place = place }, new SetSource("A", "Ours - Nulle part"), new SetSource("B", "Quête")], located.For(1));
    }

    [Property]
    [Trait("Spec", "R-706")]
    public bool Any_place_written_is_read_back(byte x, byte y)
        => PlaceTexts.Split($"Loup - Zone ({x % 100}, {y % 100})") == ("Loup - Zone", "Zone", x % 100, y % 100);

    [Fact]
    [Trait("Spec", "R-708")]
    public void A_price_without_seller_gives_way_to_the_same_with_one()
        => Assert.Equal(["5 gils · Smydhaemr, Limsa"], Shops(Price(), F64Data.Way(OriginKind.Shop, "5 gils · Smydhaemr, Limsa")));

    [Fact]
    [Trait("Spec", "R-708")]
    public void A_price_alone_says_that_its_seller_is_unknown() => Assert.Equal(["5 gils | marchand inconnu"], Shops(Price(), Price()));

    [Fact]
    [Trait("Spec", "R-708")]
    [Trait("Category", "Adversarial")]
    public void Another_price_with_a_seller_wins()
        => Assert.Equal(["50 gils · Smydhaemr"], Shops(Price(), F64Data.Way(OriginKind.Shop, "50 gils · Smydhaemr")));

    [Fact]
    [Trait("Spec", "R-708")]
    [Trait("Category", "Adversarial")]
    public void An_exchange_replaces_a_sale_by_nobody()
        => Assert.Equal(["5 gils · Smydhaemr"], Shops(Price(), F64Data.Way(OriginKind.Exchange, "5 gils · Smydhaemr")));

    private static Origin Price() => F64Data.Way(OriginKind.Shop, "5 gils") with { SellerUnknown = true };

    private static IEnumerable<string> Shops(params Origin[] origins) => F64Data.Rows(origins).Skip(1).Where(r => !r.IsHeader).Select(F64Data.Said);
}

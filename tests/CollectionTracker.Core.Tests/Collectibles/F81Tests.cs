using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F81")]
public sealed class F81Tests
{
    private static readonly QuestPlace Here = new(null, "Limsa", 1, 0, 2, 3, 4);

    private static Origin Way(OriginKind kind, string text, bool unknown = false, bool placed = false) => new(kind, text) { SellerUnknown = unknown, Place = placed ? Here : null };

    private static string[] Lines(params Origin[] origins) => [.. F64Data.Rows(origins).Skip(1).Where(r => !r.IsHeader).Select(F64Data.Said)];

    [Fact]
    [Trait("Spec", "R-830")]
    public void A_merchant_with_a_place_replaces_one_without() => Assert.Equal(["5 · A, Limsa"], Lines(Way(OriginKind.Shop, "5 · B"), Way(OriginKind.Shop, "5 · A, Limsa", placed: true)));

    [Fact]
    [Trait("Spec", "R-830")]
    public void A_name_alone_is_shown_when_nobody_has_a_place() => Assert.Equal(["5 · B"], Lines(Way(OriginKind.Shop, "5 · B"), Way(OriginKind.Shop, "5", unknown: true)));

    [Fact]
    [Trait("Spec", "R-830")]
    [Trait("Category", "Adversarial")]
    public void Exchanges_without_place_keep_their_own_price() => Assert.Equal(["2x x · B", "3x y · A"], Lines(Way(OriginKind.Exchange, "2x x · B"), Way(OriginKind.Exchange, "3x y · A", placed: true)));

    [Fact]
    [Trait("Spec", "R-830")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_exchange_stays_beside_another_kind()
        => Assert.Equal(["Mission", "2x x | marchand inconnu"], Lines(Way(OriginKind.Exchange, "2x x", unknown: true), Way(OriginKind.Duty, "Mission")));

    [Fact]
    [Trait("Spec", "R-830")]
    [Trait("Category", "Adversarial")]
    public void A_nameless_origin_replaces_nothing() => Assert.Equal(["5 | marchand inconnu"], Lines(Way(OriginKind.Shop, "5", unknown: true), Way(OriginKind.Duty, " ")));

    [Property]
    [Trait("Spec", "R-830")]
    public bool A_price_always_says_from_whom_and_no_item_loses_everything(byte[] ways)
    {
        var origins = ways.Take(12).Select((w, i) => Way(w % 2 == 0 ? OriginKind.Shop : OriginKind.Exchange, $"{i}", w % 3 == 0, w % 3 == 1)).ToArray();
        var lines = Lines(origins);
        return lines.Length > 0 == origins.Length > 0 && origins.Where(o => o.SellerUnknown).All(o => !lines.Contains(o.Text));
    }

    [Fact]
    [Trait("Spec", "R-831")]
    public void What_can_be_made_faces_what_is_owned()
    {
        var stock = new Stock(new Dictionary<uint, int> { [1] = 4, [2] = 5 }, new Dictionary<uint, int>());
        var row = RecipeInfo.Rows(new RecipeFacts(F63Data.Item(1), 1, "", [new(F63Data.Item(2), 2, false)]), stock, Language.French).Single(r => r.Label == "Possédés");
        Assert.Equal(("4", "Réalisables", "2"), (row.Value, row.Beside?.Label, row.Beside?.Value));
    }

    private static List<QuestInfoRow> Quest(long experience, long gil) => [.. F58Data.Card(facts: new QuestFacts { Experience = experience, Gil = gil }).On(QuestPage.Rewards).Skip(1)];

    [Fact]
    [Trait("Spec", "R-831")]
    public void The_gil_of_a_quest_faces_its_experience()
    {
        var row = Assert.Single(Quest(6960, 1245));
        Assert.Equal((QuestInfo.ExperienceIcon, "6 960", "1 245"), (row.Icon, row.Value, row.Beside?.Value));
    }

    [Fact]
    [Trait("Spec", "R-831")]
    [Trait("Category", "Adversarial")]
    public void A_quest_with_one_of_them_has_a_plain_line()
    {
        Assert.Equal((QuestInfo.ExperienceIcon, null), (Assert.Single(Quest(5, 0)).Icon, Quest(5, 0)[0].Beside));
        Assert.Equal((QuestInfo.GilIcon, null), (Assert.Single(Quest(0, 5)).Icon, Quest(0, 5)[0].Beside));
        Assert.Empty(Quest(0, 0));
    }

    [Fact]
    [Trait("Spec", "R-834")]
    public void Each_company_has_its_seals() => Assert.Equal([0u, 65004u, 65005u, 65006u, 0u], new uint[] { 0, 1, 2, 3, 4 }.Select(QuestInfo.SealsIcon));

    [Theory]
    [Trait("Spec", "R-831")]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    [InlineData(5, 4)]
    public void The_figures_of_a_part_are_in_two_columns(int figures, int lines)
    {
        var rows = WorkshopInfo.Rows(new VesselPart("Rang", 1, [.. Enumerable.Range(1, figures).Select(i => ($"f{i}", i))], "Capacité", 9, 2), Language.French);
        Assert.Equal(lines, rows.Count);
        Assert.Equal(figures + 3, rows.SelectMany(F80Tests.Both).Count());
        Assert.All(rows, r => Assert.True(r.Compact));
    }

    [Fact]
    [Trait("Spec", "R-832")]
    public void What_is_general_is_compact()
    {
        var card = F58Data.Card();
        Assert.All(card.Rows.Where(r => !r.IsHeader), r => Assert.Equal(r.Page != QuestPage.Rewards, r.Compact));
        Assert.All(LeveInfo.Fixed(new LeveFacts("x", 5, "Armurier") { Giver = Here with { Giver = "a" }, Start = Here }, Language.French), r => Assert.True(r.Compact));
        var needs = RecipeInfo.Rows(new RecipeFacts(F63Data.Item(1), 1, "", []) { Control = 5, Status = "x" }, null, Language.French).Where(r => !r.IsHeader).ToList();
        Assert.Equal(2, needs.Count);
        Assert.All(needs, r => Assert.True(r.Compact));
    }

    [Fact]
    [Trait("Spec", "R-832")]
    public void Fishing_places_are_compact()
    {
        var names = new FishNames(id => F63Data.Item(id), _ => false, _ => null, _ => null);
        var row = FishInfo.Rows(new FishFacts(F63Data.Item(1), null) { Spots = [new Origin(OriginKind.Fishing, "Lac")] }, names, Language.French)[^1];
        Assert.True(row is { Compact: true, Scrolls: true });
    }
}

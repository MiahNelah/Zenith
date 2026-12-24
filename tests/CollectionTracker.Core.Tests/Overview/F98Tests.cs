using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F98")]
public sealed class F98Tests
{
    private static readonly KnownSource[] Outfit = [new("Event", "Événement", "Feux de la Lune (2025)"), new("Premium", "Boutique", "Mog Station")];
    private const string Scrip = "Assignat mauve";

    private static Origin Traded(uint price, string seller = "Comptable", bool unknown = false) => new(OriginKind.Exchange, $"{price}x {Scrip}") { Second = seller, Icon = 65, Costs = [(Scrip, price)], SellerUnknown = unknown };

    private static IReadOnlyList<QuestInfoRow> With(KnownSource known, params IReadOnlyList<Origin>[] pieces)
        => [.. Lines(OutfitSources.Rows([.. pieces.Select((p, i) => new SourcedPiece($"p{i}", (uint)i + 100, 1, p))], [], [known], Language.French)).Select(l => l.Row with { Label = l.Title })];

    private static readonly Origin Quest = new(OriginKind.Quest, "Le chant") { Quest = 7, Icon = 71, Second = "Niv. 50" };

    private static IReadOnlyList<QuestInfoRow> Of(params (string Name, IReadOnlyList<Origin> Origins)[] pieces)
        => [.. Lines(OutfitSources.Rows([.. pieces.Select((p, i) => new SourcedPiece(p.Name, (uint)i + 100, (uint)i + 500, p.Origins))], [], [], Language.French)).Select(l => l.Row with { Label = l.Title })];

    /// <summary>R-1382: without the titles, each line with the title it is under.</summary>
    internal static List<(string Title, QuestInfoRow Row)> Lines(IReadOnlyList<QuestInfoRow> rows)
    {
        var title = string.Empty;
        var lines = new List<(string, QuestInfoRow)>();
        foreach (var row in rows)
        {
            if (row.IsHeader)
            {
                title = row.Label;
            }
            else
            {
                lines.Add((title, row));
            }
        }

        return lines;
    }

    internal static string Price(QuestInfoRow row) => string.Join(" + ", (row.Cells ?? []).SelectMany(c => c.Tags).Select(t => t.Icon == 0 ? t.Count : $"{t.Count}x {t.Name}"));

    private static string Kind(OriginKind kind) => Loc.Get(Language.French, Origins.Label(kind));

    private static Origin Recipe(uint id) => new(OriginKind.Craft, "Couturier") { Inside = new InfoTarget(InfoKind.Recipe, id), Icon = 9 };

    [Fact]
    [Trait("Spec", "R-990")]
    public void The_same_quest_for_every_piece_is_one_line_like_a_reward()
    {
        var row = Assert.Single(Of(("Tunique", [Quest]), ("Gants", [Quest])));
        Assert.Equal((Kind(OriginKind.Quest), "Le chant", 71u, 7u), (row.Label, row.Value, row.Icon, row.Quest));
        Assert.False(row.IsHeader);
    }

    [Fact]
    [Trait("Spec", "R-990")]
    public void A_recipe_is_shown_as_the_piece_it_makes()
        => Assert.Equal([("Tunique", 500u, 100u, 1u), ("Gants", 501u, 101u, 2u)], Of(("Tunique", [Recipe(1)]), ("Gants", [Recipe(2)])).Select(r => (r.Value, r.Icon, r.ItemId, r.Inside!.Id)));

    [Fact]
    [Trait("Spec", "R-991")]
    [Trait("Category", "Adversarial")]
    public void What_gives_most_pieces_first_and_salvage_never()
    {
        var salvage = new Origin(OriginKind.Desynthesis, "Autre") { Inside = new InfoTarget(InfoKind.Item, 9) };
        var duty = new Origin(OriginKind.Duty, "Sastasha") { Inside = new InfoTarget(InfoKind.Duty, 4) };
        Assert.Equal(["Le chant", "Sastasha"], Of(("Tunique", [salvage, duty, Quest]), ("Gants", [salvage, Quest]), ("Bottes", [salvage])).Select(r => r.Value));
    }

    [Fact]
    [Trait("Spec", "R-990")]
    [Trait("Category", "Adversarial")]
    public void One_merchant_with_a_price_per_piece_is_one_line_without_the_icon_of_the_price()
    {
        static Origin Sold(string price) => new(OriginKind.Shop, price) { Second = "Marchande", Third = "Gridania", Icon = 65002, Place = new QuestPlace("Marchande", "Gridania", 0f, 0f, 0f, 1, 1) };
        var row = Assert.Single(Of(("Tunique", [Sold("120")]), ("Gants", [Sold("80")])));
        Assert.Equal(("Marchande", 0u), (row.Value, row.Icon));
        Assert.NotNull(row.Place); // R-992
    }

    [Fact]
    [Trait("Spec", "R-993")]
    [Trait("Category", "Adversarial")]
    public void Without_known_way_those_of_the_outfit()
        => Assert.Equal(Outfit.Select(k => (k.Kind, k.Text)), Lines(OutfitSources.Rows([new SourcedPiece("Tunique", 1, 2, [new Origin(OriginKind.Shop, " ")])], [], Outfit, Language.French)).Select(l => (l.Title, l.Row.Value)));

    [Fact]
    [Trait("Spec", "R-993")]
    [Trait("Category", "Adversarial")]
    public void Without_anything_it_is_unknown()
    {
        Assert.Equal(Loc.Get(Language.French, Text.OriginUnknown), Assert.Single(Of()).Value);
        Assert.Equal(Loc.Get(Language.French, Text.OriginUnknown), Assert.Single(Of(("Tunique", []))).Value);
    }

    [Fact]
    [Trait("Spec", "R-993")]
    [Trait("Category", "Adversarial")]
    public void A_hidden_recipe_stays_hidden()
    {
        var row = Assert.Single(Of(("Tunique", [new Origin(OriginKind.Craft, Spoilers.Mask)]), ("Gants", [new Origin(OriginKind.Craft, Spoilers.Mask)])));
        Assert.Equal((Spoilers.Mask, 0u, 0u, (string?)null), (row.Value, row.Icon, row.ItemId, row.Name));
    }

    [Fact]
    [Trait("Spec", "R-994")]
    public void A_seller_asks_for_the_whole_outfit()
    {
        var row = Assert.Single(Of(("Tunique", [Traded(150), Traded(150)]), ("Gants", [Traded(325)])));
        Assert.Equal(("Comptable", $"475x {Scrip}"), (row.Value, Price(row)));
    }

    [Fact]
    [Trait("Spec", "R-994")]
    [Trait("Category", "Adversarial")]
    public void Without_seller_the_price_of_the_outfit_is_one_line()
        
    {
        var row = Assert.Single(Of(("Tunique", [Traded(150, unknown: true)]), ("Gants", [Traded(325, unknown: true)])));
        Assert.Equal((Loc.Get(Language.French, Text.OriginNoSeller), $"475x {Scrip}"), (row.Value, Price(row)));
    }

    [Fact]
    [Trait("Spec", "R-994")]
    [Trait("Category", "Adversarial")]
    public void Too_many_currencies_are_not_told()
    {
        static Origin By(string currency) => new(OriginKind.Exchange, "1x") { Second = "Troqueur", Costs = [(currency, 1)] };
        Assert.Equal(string.Empty, Price(Assert.Single(Of(("a", [By("v")]), ("b", [By("w")]), ("c", [By("x")]), ("d", [By("y")]), ("e", [By("z")])))));
        Assert.Equal("1x x + 1x y", Price(Assert.Single(Of(("a", [By("x")]), ("b", [By("y")])))));
    }

    [Theory]
    [Trait("Spec", "R-995")]
    [Trait("Category", "Adversarial")]
    [InlineData("475 assignats mauves", 1)]
    [InlineData("4 750 assignats mauves", 2)]
    [InlineData("1475 assignats mauves", 2)]
    [InlineData("Un haut fait", 2)]
    public void A_price_already_told_is_not_repeated(string text, int lines) => Assert.Equal(lines, With(new KnownSource("Gathering", "Récolte", text), [Traded(150)], [Traded(325)]).Count);

    [Fact]
    [Trait("Spec", "R-995")]
    [Trait("Category", "Adversarial")]
    public void A_big_price_is_known_with_its_separators()
    {
        Assert.Single(With(new KnownSource("Purchase", "Achat", "Rianne - 36\u202F000 gils"), [Traded(30000)], [Traded(6000)]));
        Assert.Single(With(new KnownSource("Purchase", "Achat", "Rianne - 36,000 Gil"), [Traded(36000)]));
    }

    [Theory]
    [Trait("Spec", "R-995")]
    [Trait("Category", "Adversarial")]
    [InlineData("Fabriqué par un artisan", true, 1)]
    [InlineData("Kakalan - 5 éléments", true, 2)]
    [InlineData("Fabriqué par un artisan", false, 1)]
    public void Crafted_is_not_told_twice(string text, bool recipe, int lines)
        => Assert.Equal(lines, With(new KnownSource("Crafting", "Artisanat", text), recipe ? [Recipe(1)] : []).Count);

    [Fact]
    [Trait("Spec", "R-995")]
    public void Desynthesis_leads_to_each_item_it_names()
    {
        static Origin Fish(string name, uint id) => new(OriginKind.Desynthesis, name) { Inside = new InfoTarget(InfoKind.Item, id), Icon = id };
        var rows = With(new KnownSource("Gathering", "Récolte", "Recycler Giga requin et Mégalopoulpe"), [Fish("Giga requin", 7), Fish("Autre poisson", 9)], [Fish("Mégalopoulpe", 8)]);
        Assert.Equal([(Kind(OriginKind.Desynthesis), "Giga requin", 7u), (Kind(OriginKind.Desynthesis), "Mégalopoulpe", 8u)], rows.Select(r => (r.Label, r.Value, r.Inside!.Id)));
    }

    [Property]
    [Trait("Spec", "R-990")]
    [Trait("Category", "Adversarial")]
    public bool Always_something_to_read_and_never_too_long(byte[] kinds)
    {
        var values = Enum.GetValues<OriginKind>();
        SourcedPiece[] pieces = [.. (kinds ?? []).Select((k, i) => new SourcedPiece($"p{i}", (uint)i, 1, [new Origin(values[k % values.Length], $"x{k}") { Quest = (uint)(k % 3) }]))];
        return Enum.GetValues<Language>().All(l => Lines(OutfitSources.Rows(pieces, [], [], l)) is { Count: > 0 and <= 13 } rows && rows.All(r => r.Row.Value.Length > 0));
    }
}

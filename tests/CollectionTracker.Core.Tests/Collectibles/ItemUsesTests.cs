using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F69")]
[Trait("Spec", "R-727")]
public sealed class ItemUsesTests
{
    private static IReadOnlyList<QuestInfoRow> Rows(params ItemUse[] uses) => ItemUses.Rows(F63Data.Item(1), uses, id => id >= 1000 ? null : F63Data.Item(id), Language.French);

    private static ItemUse Craft(uint item, int count = 1, uint recipe = 7) => new(UseKind.Craft, item, string.Empty, count) { Second = "Forgeron", Inside = new InfoTarget(InfoKind.Recipe, recipe) };

    [Fact]
    public void A_recipe_gives_its_quantity_its_product_and_its_page()
    {
        var row = Rows(Craft(5, 7))[^1];
        Assert.Equal(("7x", F63Data.Item(5).Name, new InfoTarget(InfoKind.Recipe, 7)), (row.Quantity, row.Value, row.Inside));
        Assert.Equal(["7x", F63Data.Item(5).Name, "Forgeron"], row.Cells!.Select(c => c.Text));
    }

    [Fact]
    public void What_has_no_page_leads_to_the_item_obtained()
        => Assert.Equal(new InfoTarget(InfoKind.Item, 5), Rows(new ItemUse(UseKind.Exchange, 5, string.Empty, 3))[^1].Inside);

    [Fact]
    public void The_kinds_keep_their_order()
        => Assert.Equal(["Contient", "Artisanat", "Échange"], Rows(new ItemUse(UseKind.Exchange, 5, ""), Craft(5), new ItemUse(UseKind.Contents, 6, "")).Skip(1).Where(r => r.IsHeader).Select(r => r.Label));

    [Fact]
    public void Nothing_known_is_not_said() => Assert.Single(Rows());

    [Fact]
    [Trait("Category", "Adversarial")]
    public void An_item_that_no_longer_exists_is_no_use() => Assert.Single(Rows(Craft(1000)));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_use_without_any_text_is_left_out() => Assert.Single(Rows(new ItemUse(UseKind.Delivery, 0, " ")));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void The_same_exchange_in_two_shops_is_one_line()
        => Assert.Equal(3, Rows(new ItemUse(UseKind.Exchange, 5, "", 3), new ItemUse(UseKind.Exchange, 5, "", 3)).Count);

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Two_recipes_of_one_product_stay_apart() => Assert.Equal(4, Rows(Craft(5, 1, 7), Craft(5, 1, 8)).Count);

    [Theory]
    [Trait("Category", "Adversarial")]
    [InlineData(200, 200, false)]
    [InlineData(201, 201, false)]
    [InlineData(202, 200, true)]
    public void A_long_kind_is_cut_and_says_so(int recipes, int lines, bool more)
    {
        var rows = Rows([.. Enumerable.Range(1, recipes).Select(i => Craft(5, 1, (uint)i))]);
        Assert.Equal(2 + lines + (more ? 1 : 0), rows.Count);
        Assert.Equal(more, rows[^1].Value == "et 2 autres");
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_place_is_kept_without_page()
    {
        var place = new QuestPlace(null, "Zone", 1, 0, 2, 134, 15);
        var row = Rows(new ItemUse(UseKind.Delivery, 0, "Zhloe") { Place = place })[^1];
        Assert.Equal((place, null, "Zhloe"), (row.Place, row.Inside, row.Value));
    }

    [Property]
    public bool Every_kind_shown_has_a_heading_and_a_line(byte[] kinds)
    {
        var rows = Rows([.. kinds.Select((k, i) => new ItemUse((UseKind)(k % 11), (uint)(i % 900) + 1, ""))]).Skip(1).ToList();
        return kinds.Length == 0 ? rows.Count == 0 : rows.Count(r => r.IsHeader) == kinds.Select(k => k % 11).Distinct().Count() && !rows[^1].IsHeader && !rows.Zip(rows.Skip(1)).Any(p => p.First.IsHeader && p.Second.IsHeader);
    }
}

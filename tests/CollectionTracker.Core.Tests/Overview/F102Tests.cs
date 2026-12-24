using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F102")]
public sealed class F102Tests
{
    private static readonly InfoTarget Seller = new(InfoKind.Merchant, 1000);

    private static LootItem Item(uint id) => new(id, $"Objet {id}", id + 500, true, id == 1 ? new QuestState(RowStatus.Owned, "Obtenu", new WishLink("Weapon", 0, "x")) : null);

    private static Origin Asks(uint count, uint currency) => new(OriginKind.Exchange, $"{count}x Monnaie {currency}") { Icon = currency, Inside = new InfoTarget(InfoKind.Item, currency), Seller = Seller, Second = "Comptable", Costs = [($"Monnaie {currency}", count)] };

    private static readonly Origin Gils = new(OriginKind.Shop, "120") { Icon = QuestInfo.GilIcon };

    private static IReadOnlyList<QuestInfoRow> Rows(params Shelf[] shelves) => Merchants.Rows("Comptable", shelves, Language.French);

    [Fact]
    [Trait("Spec", "R-1030")]
    public void Each_shop_lists_its_goods_with_their_price()
    {
        var rows = Rows(new Shelf("Armes", [new(Item(1), Asks(5, 28)), new(Item(2), Gils)]), new Shelf("", [new(Item(3), Gils)]));
        Assert.Equal(["Comptable", "Armes", "Articles"], rows.Where(r => r.IsHeader).Select(r => r.Label));
        Assert.Equal(["Objet 1", "5x Monnaie 28"], rows[2].Cells!.Select(c => c.Text));
        Assert.Equal((new InfoTarget(InfoKind.Item, 1), 1u, 501u, RowStatus.Owned), (rows[2].Inside, rows[2].ItemId, rows[2].Icon, rows[2].Status));
        Assert.Null(rows[2].State); // the item, not its tab
    }

    [Fact]
    [Trait("Spec", "R-1030")]
    [Trait("Category", "Adversarial")]
    public void Shops_of_the_same_name_are_one_and_repeat_nothing()
    {
        var rows = Rows(new Shelf("Armes", [new(Item(1), Gils)]), new Shelf("Vide", []), new Shelf(" Armes ", [new(Item(1), Gils), new(Item(1), Asks(5, 28))]));
        Assert.Equal(["Comptable", "Armes"], rows.Where(r => r.IsHeader).Select(r => r.Label));
        Assert.Equal(["120", "5x Monnaie 28"], rows.Where(r => !r.IsHeader).Select(r => r.Cells![1].Text));
    }

    [Fact]
    [Trait("Spec", "R-1030")]
    [Trait("Category", "Adversarial")]
    public void Nothing_sold_is_greyed()
    {
        Assert.False(InfoPages.Useful(Rows(new Shelf("Vide", []))));
        Assert.False(InfoPages.Useful(Rows()));
    }

    [Fact]
    [Trait("Spec", "R-1030")]
    public void His_place_leads_to_the_map()
    {
        var place = new QuestPlace("Comptable", "Mor Dhona", 1f, 0f, 1f, 1, 1);
        var row = Assert.Single(Merchants.Fixed("Mor Dhona", place, Language.French));
        Assert.Equal(("Mor Dhona", place), (row.Value, row.Place));
        Assert.Empty(Merchants.Fixed(null, null, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-1031")]
    public void A_piece_leads_to_who_sells_it()
    {
        Assert.Equal(Seller, Assert.Single(OutfitSources.Rows([new SourcedPiece("Tunique", 1, 1, [Asks(5, 28)])], [], Language.French)).Inside);
        Assert.Equal(Seller, Origins.Rows(Item(1), [Asks(5, 28)], _ => null, Language.French)[^1].Inside);
    }

    [Fact]
    [Trait("Spec", "R-1031")]
    [Trait("Category", "Adversarial")]
    public void Without_seller_the_currency()
    {
        var alone = Asks(5, 28) with { Seller = null, Second = null, SellerUnknown = true };
        Assert.Equal(28u, Assert.Single(OutfitSources.Rows([new SourcedPiece("Tunique", 1, 1, [alone])], [], Language.French)).Inside!.Id);
        Assert.Equal(28u, Origins.Rows(Item(1), [alone], _ => null, Language.French)[^1].Inside!.Id);
    }

    private static readonly (uint Id, string Name)[] Duties = [(1, "Bahamut I"), (2, "Bahamut II"), (3, "Bahamut III"), (4, "Bahamut I")];

    [Theory]
    [Trait("Spec", "R-1040")]
    [Trait("Category", "Adversarial")]
    [InlineData(4u, "Bahamut I", new uint[] { 4 })]
    [InlineData(0u, "Bahamut I", new uint[] { 1, 4 })]
    [InlineData(77u, "Bahamut II", new uint[] { 2 })] // another version of the line
    [InlineData(0u, "bahamut i", new uint[0])]
    [InlineData(0u, null, new uint[0])]
    [InlineData(0u, "", new uint[0])]
    public void A_link_shows_the_very_element(uint item, string? name, uint[] expected)
        => Assert.Equal(expected, new WishLink("Raid", 0, name) { Item = item }.Among(Duties).Order());

    [Property]
    [Trait("Spec", "R-1040")]
    [Trait("Category", "Adversarial")]
    public bool An_element_that_is_there_is_the_only_one(byte[] ids, byte chosen)
    {
        (uint Id, string Name)[] lines = [.. (ids ?? []).Append(chosen).Distinct().Select(i => ((uint)i + 1, $"n{i % 3}"))];
        return new WishLink("x", 0, "n1") { Item = chosen + 1u }.Among(lines).SequenceEqual([chosen + 1u]);
    }
}

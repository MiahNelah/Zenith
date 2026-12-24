using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F113")]
public sealed class F113Tests
{
    private const string Head = "ItemId,ENpcResidentId,Type,Tier,Min,Max,Probability\n";
    private const string Csv = Head + "7,50,KupoOfFortune,SecondPrize,1,1,\n8,50,KupoOfFortune,SecondPrize,1,1,\n7,50,KupoOfFortune,FirstPrize,1,1,\n9,60,CosmicFortune,VeryRare,2,2,\n9,61,CosmicFortune,Common,10,10,\n";
    private const string Coffers = "ItemId,Type,ChestType,Min,Max,Probability\r\n5,Pagos,Bronze,1,1,1.5\r\n7,Pagos,Bronze,1,3,20\r\n7,Pagos,Gold,1,1,0.25\r\n7,Unheard,Gold,1,1,1\r\n";

    private static LootItem? Item(uint id) => id == 8 ? null : new LootItem(id, $"o{id}", 1, false, null);

    [Fact]
    [Trait("Spec", "R-1150")]
    public void The_games()
    {
        var games = Prizes.Parse(Csv);
        Assert.Equal([(1u, 50u), (2u, 60u), (3u, 61u)], games.Select(g => (g.Id, g.Npc)));
        Assert.Equal([1, 2], games[0].Tiers.Select(t => t.Rank));
        Assert.Equal("2", games[1].Tiers[0].Items[0].Quantity);
    }

    [Fact]
    [Trait("Spec", "R-1154")]
    public void The_coffers_of_a_field_operation()
    {
        var game = Assert.Single(Prizes.Parse(null, Coffers)); // a type that is not known is left out
        Assert.Equal((0u, 763u), (game.Npc, game.Field!.Territory));
        Assert.Equal([Prizes.Gold, Prizes.Bronze], game.Tiers.Select(t => t.Rank));
        Assert.Equal([7u, 5u], game.Tiers[1].Items.Select(p => p.Item)); // the most likely first
        Assert.Equal(["1-3", ""], game.Tiers[1].Items.Select(p => p.Quantity));
        Assert.Equal(["20 %", "1,5 %"], game.Tiers[1].Items.Select(p => p.Percent(Language.French)));
        Assert.Equal("Eurêka Pagos - Coffres du lapin du bonheur", Prizes.Name(game, "Eurêka Pagos", Language.French));
        Assert.DoesNotContain(Prizes.Parse(Csv, Coffers).GroupBy(g => g.Id), g => g.Count() > 1);
    }

    [Theory]
    [Trait("Spec", "R-1150")]
    [Trait("Category", "Adversarial")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("ItemId,Type\n1,KupoOfFortune")]
    [InlineData(Head)]
    [InlineData(Head + "0,50,KupoOfFortune,FirstPrize,1,1,")]
    [InlineData(Head + "-1,50,KupoOfFortune,FirstPrize,1,1,")]
    [InlineData(Head + "1,0,KupoOfFortune,FirstPrize,1,1,")]
    [InlineData(Head + "1,50,Roulette,FirstPrize,1,1,")]
    [InlineData(Head + "1,50,KupoOfFortune,SixthPrize,1,1,")]
    [InlineData(Head + "1,50,KupoOfFortune")]
    public void An_invalid_file_gives_nothing(string? csv) => Assert.Empty(Prizes.Parse(csv, csv));

    [Theory]
    [Trait("Spec", "R-1150")]
    [Trait("Category", "Adversarial")]
    [InlineData("1,50,KupoOfFortune,FirstPrize,,,", "", null)]
    [InlineData("1,50,KupoOfFortune,FirstPrize,5,2,x", "5", null)]
    [InlineData("1,50,KupoOfFortune,FirstPrize,0,4,0", "1-4", null)]
    [InlineData("1,50,KupoOfFortune,FirstPrize,10,20,0.6", "10-20", 0.6)]
    public void Counts_and_chances_that_make_no_sense(string line, string quantity, double? chance)
    {
        var prize = Prizes.Parse(Head + line)[0].Tiers[0].Items[0];
        Assert.Equal((quantity, (decimal?)chance), (prize.Quantity, prize.Chance));
    }

    [Fact]
    [Trait("Spec", "R-1151")]
    public void The_names()
    {
        var games = Prizes.Parse(Csv);
        Assert.Equal("Kupo de la fortune", Prizes.Name(games[0], "Azurée", Language.French));
        Assert.Equal("Roue de la fortune cosmique - Phaenna", Prizes.Name(games[1], " Phaenna ", Language.French));
        Assert.Equal("Cosmic Fortune", Prizes.Name(games[1], null, Language.English));
        Assert.Equal(["Lot 1", "Très rare", "Rare", "Peu courant", "Courant", "Or"], new[] { 1, 11, 12, 13, 14, 21 }.Select(r => Prizes.RankLabel(r, Language.French)));
    }

    [Fact]
    [Trait("Spec", "R-1152")]
    [Trait("Category", "Adversarial")]
    public void The_prizes_of_a_rank_without_the_unknown_ones()
    {
        var game = Prizes.Parse(Csv)[0];
        Assert.Equal([7u], Prizes.Rows("g", game, 2, Item, Language.French).Where(r => !r.IsHeader).Select(r => r.Inside!.Id));
        Assert.Equal(2, Prizes.Rows("g", game, null, Item, Language.French).Count); // no headings for names alone
        Assert.False(InfoPages.Useful(Prizes.Rows("g", game, 99, Item, Language.French)));
        var cells = Prizes.Rows("g", Prizes.Parse(null, Coffers)[0], Prizes.Bronze, Item, Language.French)[^1].Cells!;
        Assert.Equal(["o5", "", "1,5 %"], cells.Select(c => c.Text));
    }

    [Fact]
    [Trait("Spec", "R-1153")]
    [Trait("Category", "Adversarial")]
    public void All_the_prizes_of_a_keeper_without_empty_rank()
    {
        var games = Prizes.Parse(Head + "7,50,KupoOfFortune,FirstPrize,1,1,\n8,50,KupoOfFortune,SecondPrize,1,1,\n9,50,CosmicFortune,VeryRare,1,1,\n9,50,CosmicFortune,VeryRare,1,1,\n");
        var rows = Prizes.Kept("Lizbeth", [(games[0], "Kupo"), (games[1], "Phaenna")], Item, Language.French);
        Assert.Equal(["Lizbeth", "Kupo - Lot 1", "Phaenna - Très rare"], rows.Where(r => r.IsHeader).Select(r => r.Label));
        Assert.Equal([7u, 9u], rows.Where(r => !r.IsHeader).Select(r => r.ItemId));
        Assert.False(InfoPages.Useful(Prizes.Kept("x", [], Item, Language.French)));
    }

    [Fact]
    [Trait("Spec", "R-1155")]
    [Trait("Category", "Adversarial")]
    public void More_containers()
    {
        var known = new Supplement { Containers = new Dictionary<uint, IReadOnlyList<uint>> { [1] = [5] } };
        var more = known.Adding("ItemId,SourceItemId,ItemSupplementSource,Min,Max,Probability\n5,1,Coffer,,,\n6,1,Coffer,1,2,3\n7,2,Coffer,,,\nx,2,Coffer,,,\n0,3,Coffer,,,");
        Assert.Equal([(1u, "5,6"), (2u, "7")], more.Containers.Select(c => (c.Key, string.Join(',', c.Value))));
        Assert.Same(known, known.Adding(null));
        Assert.Same(known, known.Adding("nothing"));
    }

    [Property]
    [Trait("Spec", "R-1150")]
    [Trait("Category", "Adversarial")]
    public bool Never_throws(string text) => Prizes.Parse(text, text).Count == 0 && Prizes.Parse(Head + text, Csv[..(Math.Abs((text ?? "").Length * 7) % Csv.Length)]) is not null;
}

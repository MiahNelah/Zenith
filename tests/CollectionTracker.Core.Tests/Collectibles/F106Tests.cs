using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F106")]
public sealed class F106Tests
{
    private static Supplement Read(string? shops) => Supplement.FromCsv("SourceItemId,ItemId,ItemSupplementSource\n", "ItemId,BNpcNameId\n", "BNpcNameId,TerritoryTypeId,Position\n", "FateId,ItemId\n", "ItemId\n", "ItemId\n", shops);

    [Fact]
    [Trait("Spec", "R-1080")]
    public void The_shops_without_person()
    {
        var read = Supplement.Parse(Read("RowId,ENpcResidentId,ShopId\n1,1033921,1770282\n2,1033921,5\n3,7,5\n").Serialize());
        Assert.Equal([5u, 1770282u], read.Shops[1033921]);
        Assert.Equal([5u], read.Shops[7]);
    }

    [Fact]
    [Trait("Spec", "R-1080")]
    [Trait("Category", "Adversarial")]
    public void Empty_and_repeated_pairs()
        => Assert.Equal([5u], Assert.Single(Read("ENpcResidentId,ShopId\n0,5\n7,0\n7,5\n7,5\nx,5\n").Shops).Value);

    [Fact]
    [Trait("Spec", "R-1080")]
    [Trait("Category", "Adversarial")]
    public void A_document_without_them_still_reads()
    {
        const string Old = """{"version":1,"containers":{"1":[2]},"garden":{},"drops":{},"monsters":{},"fates":{},"store":[],"retired":[]}""";
        Assert.Empty(Supplement.Parse(Old).Shops);
        Assert.Single(Supplement.Parse(Old).Containers);
        Assert.Same(Supplement.Empty, Supplement.Parse(Old.Replace("\"store\"", "\"shops\":[3],\"store\"", StringComparison.Ordinal)));
        Assert.Empty(Read(null).Shops);
    }

    private static Origin Leaves(uint coffer, uint count = 250) => new(OriginKind.Exchange, $"{count}x Foliole") { Seller = new InfoTarget(InfoKind.Merchant, 1033921), Second = "Président", Costs = [("Foliole", count)], Coffer = coffer };

    private static SourcedPiece Piece(uint id, params Origin[] origins) => new($"Pièce {id}", id, id, origins);

    private static string[] Told(params SourcedPiece[] pieces) => [.. Overview.F98Tests.Lines(OutfitSources.Rows(pieces, [], [new KnownSource("Exchange", "Aventures imaginaires", "250 folioles irréelles")], Language.French)).Select(l => $"{l.Row.Value} — {Overview.F98Tests.Price(l.Row)}")];

    [Fact]
    [Trait("Spec", "R-1081")]
    public void One_coffer_for_all_its_pieces()
    {
        Assert.Equal(["Président — 250x Foliole"], Told(Piece(1, Leaves(9)), Piece(2, Leaves(9)), Piece(3, Leaves(9))));
        Assert.Equal(new InfoTarget(InfoKind.Merchant, 1033921), OutfitSources.Rows([Piece(1, Leaves(9))], [], [], Language.French)[1].Inside);
    }

    [Fact]
    [Trait("Spec", "R-1081")]
    [Trait("Category", "Adversarial")]
    public void Two_coffers_and_a_piece_on_its_own()
        => Assert.Equal("Président — 600x Foliole", Told(Piece(1, Leaves(9)), Piece(2, Leaves(8)), Piece(3, Leaves(0, 100)))[0]);

    [Fact]
    [Trait("Spec", "R-1081")]
    [Trait("Category", "Adversarial")]
    public void Pieces_sold_alone_are_all_paid()
        => Assert.Equal("Président — 750x Foliole", Told(Piece(1, Leaves(0)), Piece(2, Leaves(0)), Piece(3, Leaves(0)))[0]);

    [Property]
    [Trait("Spec", "R-1081")]
    [Trait("Category", "Adversarial")]
    public bool The_price_is_that_of_the_coffers(byte[] coffers)
    {
        var chosen = (coffers ?? []).Select(c => (uint)(c % 4) + 1).ToList();
        return chosen.Count == 0 || Told([.. chosen.Select((c, i) => Piece((uint)i + 1, Leaves(c, 7)))])[0] == $"Président — {chosen.Distinct().Count() * 7}x Foliole";
    }
}

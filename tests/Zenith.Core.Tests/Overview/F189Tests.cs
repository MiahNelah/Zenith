using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F189")]
public sealed class F189Tests
{
    private static MissingWish Mount(uint id) => new("Mount", "Mount", id);

    private static MissingWish Piece(uint id) => new(Sections.Outfit, Sections.OutfitPiece, id);

    private static IReadOnlyList<WishGroup> Groups(HashSet<string> list, params MissingWish[] missing) => BulkWishes.Groups(missing, (s, i) => list.Contains(Wishlist.Key(s, i)));

    [Fact]
    [Trait("Spec", "R-1790")]
    public void One_action_for_each_type_and_one_for_all()
    {
        var groups = Groups([], Mount(1), Piece(5), Mount(2), Mount(2), Mount(0));
        Assert.Equal([null, Sections.Outfit, "Mount"], groups.Select(g => g.Group));
        Assert.Equal([3, 1, 2], groups.Select(g => g.Count));
    }

    [Fact]
    [Trait("Spec", "R-1790")]
    [Trait("Category", "Adversarial")]
    public void A_single_type_has_no_action_for_all()
    {
        Assert.Equal("Mount", Assert.Single(Groups([], Mount(1))).Group);
        Assert.Empty(Groups([]));
    }

    [Fact]
    [Trait("Spec", "R-1791")]
    public void Adds_what_is_left_then_takes_all_back()
    {
        var list = new HashSet<string> { Wishlist.Key("Mount", 1), Wishlist.Key("Minion", 9) };
        var add = Assert.Single(Groups(list, Mount(1), Mount(2)));
        Assert.True(add is { Removes: false, Count: 1 });
        BulkWishes.Apply(list, add);
        Assert.Equal(3, list.Count);
        var remove = Assert.Single(Groups(list, Mount(1), Mount(2)));
        Assert.True(remove is { Removes: true, Count: 2 });
        BulkWishes.Apply(list, remove);
        Assert.Equal([Wishlist.Key("Minion", 9)], list);
    }

    [Fact]
    [Trait("Spec", "R-1790")]
    public void The_pieces_of_outfits_are_wished_as_pieces()
    {
        var list = new HashSet<string>();
        BulkWishes.Apply(list, Groups(list, Piece(5))[0]);
        Assert.Equal([Wishlist.Key(Sections.OutfitPiece, 5)], list);
    }

    [Theory]
    [Trait("Spec", "R-1792")]
    [InlineData(CollectibleKind.Tribe, true)]
    [InlineData(CollectibleKind.AllianceRaid, true)]
    [InlineData(CollectibleKind.DeepDungeon, true)]
    [InlineData(CollectibleKind.TreasureDungeon, true)]
    [InlineData(CollectibleKind.Mount, false)]
    public void Some_tabs_give_and_others_collect(CollectibleKind kind, bool gives) => Assert.Equal(gives, BulkWishes.Gives(kind));
}

using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F25")]
public sealed class WishlistObtainedTests
{
    [Fact]
    [Trait("Spec", "R-241")]
    public void Obtained_items_cannot_be_added_but_can_be_removed()
    {
        var list = new HashSet<string>();
        Assert.False(Wishlist.Toggle(list, "Mount", 1, obtained: true));
        Assert.Empty(list);
        list.Add("Mount:1");
        Assert.False(Wishlist.Toggle(list, "Mount", 1, obtained: true));
        Assert.Empty(list);
        Assert.True(Wishlist.Toggle(list, "Mount", 1, obtained: false));
    }

    [Fact]
    [Trait("Spec", "R-242")]
    public void Prune_removes_obtained_entries_only()
    {
        var list = new HashSet<string> { "Mount:1", "Mount:2", "Outfit:10" };
        var removed = Wishlist.Prune(list, (section, id) => section == "Outfit" || id == 1);
        Assert.Equal(["Mount:1", "Outfit:10"], removed.Order(StringComparer.Ordinal));
        Assert.Equal(["Mount:2"], list);
    }

    [Fact]
    [Trait("Spec", "R-240")]
    public void Each_character_has_its_own_list()
    {
        var lists = new Dictionary<string, HashSet<string>>();
        var shared = new HashSet<string>();
        Wishlist.ForCharacter(lists, shared, 1)!.Add("Mount:1");
        Assert.Empty(Wishlist.ForCharacter(lists, shared, 2)!);
        Assert.Equal(["Mount:1"], Wishlist.ForCharacter(lists, shared, 1)!);
        Assert.Equal(["0000000000000001", "0000000000000002"], lists.Keys.Order(StringComparer.Ordinal));
    }

    [Property]
    [Trait("Spec", "I-240")]
    public bool Prune_leaves_nothing_obtained_and_is_idempotent(uint[] ids, byte mask)
    {
        bool Obtained(string section, uint id) => (id + mask) % 3 == 0;
        var list = new HashSet<string>((ids ?? []).Where(i => i != 0).Select(i => $"Minion:{i}"));
        Wishlist.Prune(list, Obtained);
        var again = Wishlist.Prune(list, Obtained);
        return again.Count == 0 && list.All(k => !Obtained("Minion", Wishlist.Parse(k)!.Value.Id));
    }
}

[Trait("Feature", "F25")]
[Trait("Category", "Adversarial")]
public sealed class WishlistObtainedAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-242")]
    public void Malformed_entries_survive_pruning_and_the_predicate_never_sees_them()
    {
        var list = new HashSet<string> { "garbage", "Minion:0", "Nope:1", "Minion:1" };
        var seen = new List<(string, uint)>();
        Wishlist.Prune(list, (s, i) => { seen.Add((s, i)); return true; });
        Assert.Equal([("Minion", 1u)], seen);
        Assert.Equal(["Minion:0", "Nope:1", "garbage"], list.Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Spec", "R-240")]
    public void The_shared_list_moves_to_the_first_character_only()
    {
        var lists = new Dictionary<string, HashSet<string>>();
        var shared = new HashSet<string> { "Mount:1" };
        Assert.Equal(["Mount:1"], Wishlist.ForCharacter(lists, shared, 7)!);
        Assert.Empty(shared);
        Assert.Empty(Wishlist.ForCharacter(lists, shared, 8)!);
    }

    [Fact]
    [Trait("Spec", "R-240")]
    public void The_shared_list_is_merged_into_an_existing_character_list()
    {
        var lists = new Dictionary<string, HashSet<string>> { ["0000000000000007"] = ["Mount:2"] };
        var shared = new HashSet<string> { "Mount:1" };
        Assert.Equal(["Mount:1", "Mount:2"], Wishlist.ForCharacter(lists, shared, 7)!.Order(StringComparer.Ordinal));
        Assert.Empty(shared);
    }

    [Fact]
    [Trait("Spec", "R-240")]
    public void No_character_means_no_list_and_no_migration()
    {
        var lists = new Dictionary<string, HashSet<string>>();
        var shared = new HashSet<string> { "Mount:1" };
        Assert.Null(Wishlist.ForCharacter(lists, shared, 0));
        Assert.Single(shared);
        Assert.Empty(lists);
    }

    [Fact]
    [Trait("Spec", "R-240")]
    public void A_null_list_stored_in_the_configuration_is_replaced()
    {
        var lists = new Dictionary<string, HashSet<string>> { ["0000000000000007"] = null! };
        Assert.NotNull(Wishlist.ForCharacter(lists, new HashSet<string>(), 7));
    }

    [Fact]
    [Trait("Spec", "R-241")]
    public void Obtained_toggle_on_unknown_sections_still_throws()
        => Assert.Throws<ArgumentException>(() => Wishlist.Toggle(new HashSet<string>(), "Nope", 1, obtained: true));

    [Fact]
    [Trait("Spec", "R-242")]
    public void Pruning_an_empty_list_never_calls_the_predicate()
        => Assert.Empty(Wishlist.Prune(new HashSet<string>(), (_, _) => throw new InvalidOperationException()));
}

using Zenith.Core.Ownership;

namespace Zenith.Core.Tests.Ownership;

/// <summary>Spec F252: opening a storage announces nothing.</summary>
[Trait("Feature", "F252")]
[Trait("Spec", "R-2410")]
public sealed class F252Tests
{
    private const uint Outfit = 100;
    private readonly Arrivals arrivals = new(id => id == Outfit ? [101, 102] : []);

    private uint[] See(uint[] stored, uint[] carried, ulong character = 7, bool read = true)
    {
        arrivals.Observe(character, read, stored, carried.ToHashSet());
        return [.. arrivals.Latest.Order()];
    }

    [Fact]
    public void What_a_storage_shows_is_not_new_however_late_it_comes()
    {
        Assert.Empty(See([], [1]));
        Assert.Empty(See([2], [1])); // the armoire, in several times
        Assert.Empty(See([2, 3, 4], [1]));
        Assert.Empty(See([], [1]));
        Assert.Empty(See([2, 3, 4], [1]));
        Assert.Empty(arrivals.All);
    }

    [Fact]
    public void What_is_received_is_new_even_while_a_storage_opens()
    {
        See([], [1]);
        Assert.Equal([5u], See([2, 3], [1, 5]));
        Assert.Empty(See([2, 3, 5], [1])); // put away
        Assert.Equal([5u], arrivals.All);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void What_is_taken_out_or_comes_back_is_not_new()
    {
        See([2], [1]);
        Assert.Empty(See([], [1, 2]));
        Assert.Empty(See([], []));
        Assert.Empty(See([], [1, 2]));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Nothing_starts_before_the_bags_are_read_nor_for_another_character()
    {
        Assert.Empty(See([2], [], read: false));
        Assert.Empty(See([2], [1, 3]));
        Assert.Equal([4u], See([2], [1, 3, 4]));
        Assert.Empty(See([8], [9], character: 8));
        Assert.Empty(arrivals.All);
    }

    [Fact]
    public void A_whole_outfit_brings_its_pieces()
    {
        See([], [1]);
        Assert.Equal([Outfit, 101u, 102u], See([], [1, Outfit]));
        Assert.Contains(101u, arrivals.All);
    }
}

using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F207")]
public sealed class F207Tests
{
    private static readonly FittingSets Sets = new(
    [
        new(1, [10, 11], ["Tenue de garde oriental"]),
        new(2, [20, 21], ["", "Tenue de soubrette"]),
        new(3, [30], ["Tenue partagée"]),
        new(4, [40], ["Tenue partagée"]),
        new(5, [], ["Tenue vide"]),
    ]);

    private static bool? State(uint[] set, uint[] counted, uint[] missing, uint[] left, uint[] held)
        => FittingSets.State(set, counted.ToHashSet(), missing.ToHashSet(), left.ToHashSet(), held.Contains);

    [Theory]
    [Trait("Spec", "R-1970")]
    [InlineData("Tenue de garde oriental", true)]
    [InlineData("Tenue de garde ori...", true)]
    [InlineData("Tenue de soubrette", true)] // by its outfit
    [InlineData("Tenue vide", false)]
    [InlineData("Chapeau de garde oriental", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_set_is_known_by_its_name(string? text, bool known) => Assert.Equal(known, Sets.Names(text));

    [Fact]
    [Trait("Spec", "R-1970")]
    [Trait("Category", "Adversarial")]
    public void In_doubt_nothing_is_said()
    {
        Assert.True(Sets.Complete("Tenue de soubrette", p => p.Contains(20u)));
        Assert.False(Sets.Complete("Tenue de soubrette", _ => false));
        Assert.Null(Sets.Complete("Tenue de soubrette", _ => null));
        Assert.Null(Sets.Complete("Acheter", _ => true));
        Assert.True(Sets.Complete("Tenue partagée", _ => true));
        Assert.Null(Sets.Complete("Tenue partagée", p => p.Contains(30u)));
    }

    [Fact]
    [Trait("Spec", "R-1970")]
    public void A_set_is_complete_when_no_piece_is_missing()
    {
        Assert.True(State([1, 2], [1, 2], [], [], []));
        Assert.False(State([1, 2], [1, 2], [2], [], [1]));
        Assert.True(State([1, 2], [1, 2], [2], [], [2])); // kept elsewhere
        Assert.Null(State([1, 2], [3], [3], [], [1, 2])); // not followed
        Assert.False(State([1, 2, 9], [1, 2], [], [], [1, 2])); // more than the outfit
        Assert.True(State([1, 2, 9], [1, 2], [], [], [9]));
        Assert.True(State([1, 2], [1], [], [2], [])); // not counted
        Assert.Null(State([2], [1], [], [2], [2]));
    }
}

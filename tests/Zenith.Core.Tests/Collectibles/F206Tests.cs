using System.Text;
using FsCheck.Xunit;
using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F206")]
public sealed class F206Tests
{
    private static readonly ShopNames Names = new([(1, "Sifflet de chocobo"), (2, "Rouleau d'orchestrion : Répit"), (3, "Rouleau d'orchestrion : Répit"), (4, "Rouleau d'orchestrion : Repos"), (5, ""), (6, "Eis\u00ADbär")]);

    [Theory]
    [Trait("Spec", "R-1960")]
    [InlineData("Sifflet de chocobo", new uint[] { 1 })]
    [InlineData("Sifflet de\nchocobo", new uint[] { 1 })]
    [InlineData("Sifflet de chocobo \uE03C", new uint[] { 1 })]
    [InlineData("Sifflet de cho...", new uint[] { 1 })]
    [InlineData("Sifflet de cho\u2026", new uint[] { 1 })]
    [InlineData("Sifflet de cho", new uint[0])] // not said to be cut
    [InlineData("Rouleau d'orchestrion : Répit", new uint[] { 2, 3 })]
    [InlineData("Rouleau d'orch...", new uint[] { 4, 2, 3 })]
    [InlineData("Eisbär", new uint[] { 6 })]
    [InlineData("Si...", new uint[0])] // may be anything
    [InlineData("...", new uint[0])]
    [InlineData("120", new uint[0])]
    [InlineData("", new uint[0])]
    [InlineData(null, new uint[0])]
    public void A_name_is_known_however_it_is_written(string? text, uint[] items) => Assert.Equal(items, Names.Find(text));

    [Fact]
    [Trait("Spec", "R-1960")]
    [Trait("Category", "Adversarial")]
    public void In_doubt_nothing_is_red()
    {
        Assert.False(Names.Has("Rouleau d'orchestrion : Répit", _ => false));
        Assert.True(Names.Has("Rouleau d'orchestrion : Répit", _ => true));
        Assert.Null(Names.Has("Rouleau d'orchestrion : Répit", i => i == 2));
        Assert.Null(Names.Has("Rouleau d'orchestrion : Répit", i => i == 2 ? false : null));
        Assert.Null(Names.Has("Acheter", _ => false));
        Assert.Null(Names.Has("", _ => false));
    }

    [Fact]
    [Trait("Spec", "R-1960")]
    public void The_colour_of_a_text_is_seen()
    {
        Assert.False(ShopNames.HasColour(Encoding.UTF8.GetBytes("Sifflet")));
        Assert.True(ShopNames.HasColour([2, 0x48, 2, 5, 3, (byte)'a']));
        Assert.True(ShopNames.HasColour([(byte)'a', 2, 0x13, 2, 5, 3]));
        Assert.False(ShopNames.HasColour([2, 0x10, 1, 3])); // a line break
        Assert.False(ShopNames.HasColour([2]));
        Assert.False(ShopNames.HasColour([]));
    }

    [Property]
    [Trait("Spec", "R-1960")]
    [Trait("Category", "Adversarial")]
    public bool Any_text_can_be_read(string? text) => Names.Find(text) is not null && (ShopNames.HasColour(Encoding.UTF8.GetBytes(text ?? string.Empty)) || true);
}

using FsCheck.Xunit;
using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F209")]
public sealed class F209Tests
{
    // As the game writes them: fill, edge, "AB", then both back.
    private const string White = "024804F2022503" + "024904F2022603" + "4142" + "0249020103" + "0248020103";
    private const string Blue = "024804F2022903" + "024904F2022A03" + "4142" + "0249020103" + "0248020103";

    [Theory]
    [Trait("Spec", "R-1990")]
    [InlineData(White, false)]
    [InlineData(Blue, true)]
    [InlineData("024804F202270341420248020103", true)] // green
    [InlineData("024804F2022B0341420248020103", true)] // relic
    [InlineData("4142", false)]
    [InlineData("0210010341", false)] // a line break
    [InlineData("0248", false)]
    [InlineData("", false)]
    public void The_rarity_of_a_name_is_seen(string hex, bool rare) => Assert.Equal(rare, ShopNames.HasRarity(Convert.FromHexString(hex)));

    [Theory]
    [Trait("Spec", "R-1990")]
    [InlineData(White, false, false, "024804F201FC03" + "024904F2022603" + "4142" + "0249020103" + "0248020103")]
    [InlineData(White, false, true, "0248022C03" + "024904F2022603" + "4142" + "0249020103" + "0248020103")]
    [InlineData(Blue, true, false, "024804F2022903" + "024904F2020603" + "4142" + "0249020103" + "0248020103")] // still blue
    [InlineData(Blue, true, true, "024804F2022903" + "024904F2023A03" + "4142" + "0249020103" + "0248020103")]
    [InlineData("4142", true, false, "024904F2020603" + "4142" + "0249020103")] // its node has the colour
    public void Only_the_code_of_the_colour_changes(string hex, bool rare, bool has, string expected)
        => Assert.Equal(expected, Convert.ToHexString(NameColours.Of(Convert.FromHexString(hex), rare, has)!));

    [Theory]
    [Trait("Spec", "R-1990")]
    [Trait("Category", "Adversarial")]
    [InlineData("4142")] // nothing to change
    [InlineData("")]
    [InlineData("024804F202")] // cut
    [InlineData("024804F202254142")] // not closed
    [InlineData("0248FF22")]
    public void What_cannot_be_read_is_left(string hex) => Assert.Null(NameColours.Of(Convert.FromHexString(hex), false, false));

    [Property]
    [Trait("Spec", "R-1991")]
    [Trait("Category", "Adversarial")]
    public bool The_letters_never_change(byte[]? raw, bool rare, bool has)
        => NameColours.Of(raw, rare, has) is not { } made || NameColours.Letters(made).SequenceEqual(NameColours.Letters(raw));
}

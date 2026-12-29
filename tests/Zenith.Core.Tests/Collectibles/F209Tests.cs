using FsCheck.Xunit;
using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F209")]
public sealed class F209Tests
{
    // As the game writes a blue name: fill, edge, "AB", then both back.
    private const string Blue = "024804F2022903" + "024904F2022A03" + "4142" + "0249020103" + "0248020103";

    private const string Empty = "024804F201FC03" + "E29886" + "0248020103"; // red
    private const string Full = "0248022C03" + "E29885" + "0248020103"; // green

    [Theory]
    [Trait("Spec", "R-1990")]
    [InlineData(Blue, false, Empty + Blue)] // then the very same name
    [InlineData(Blue, true, Full + Blue)]
    [InlineData("4142", false, Empty + "4142")]
    [InlineData("4142", true, Full + "4142")]
    [InlineData(Empty + "4142", false, Empty + "4142")] // never two of them
    [InlineData(Empty + Full + Empty + Blue, true, Full + Blue)]
    [InlineData(Full + "4C756E2E2E2E", true, Full + "4C756E2E2E2E")] // cut by the game, the star kept
    [InlineData("0212024403" + "4142", false, Empty + "0212024403" + "4142")] // a symbol of the game stays
    public void A_symbol_comes_before_the_same_name(string hex, bool has, string expected) => Assert.Equal(expected, Convert.ToHexString(NameMarks.Of(Convert.FromHexString(hex), has ? NameMark.Obtained : NameMark.Missing)!));

    [Theory]
    [Trait("Spec", "R-1990")]
    [Trait("Category", "Adversarial")]
    [InlineData("")]
    [InlineData(Empty)]
    [InlineData("024804F202")] // cut
    [InlineData("024804F202254142")] // not closed
    [InlineData("0248FF22")]
    [InlineData("414202")]
    public void What_cannot_be_read_is_left(string hex) => Assert.Null(NameMarks.Of(Convert.FromHexString(hex), NameMark.Missing));

    [Property]
    [Trait("Spec", "R-1991")]
    [Trait("Category", "Adversarial")]
    public bool The_name_never_changes(byte[]? raw, NameMark mark)
        => NameMarks.Of(raw, mark) is not { } made || made.AsSpan().EndsWith(NameMarks.Bare(raw));
}

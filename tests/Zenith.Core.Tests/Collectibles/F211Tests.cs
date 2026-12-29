using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F211")]
public sealed class F211Tests
{
    private const string Red = "024804F201FC03" + "E29886" + "0248020103";
    private const string Yellow = "024804F2022F03" + "E29885" + "0248020103";

    [Theory]
    [Trait("Spec", "R-2010")]
    [InlineData(false, true, NameMark.Wished)]
    [InlineData(null, true, NameMark.Wished)] // a weapon is never said to be missing
    [InlineData(true, true, NameMark.Obtained)] // obtained, not yet out of the list
    [InlineData(false, false, NameMark.Missing)]
    [InlineData(null, false, NameMark.None)]
    [InlineData(true, false, NameMark.Obtained)]
    public void A_wish_comes_before_what_is_missing(bool? has, bool wished, NameMark expected) => Assert.Equal(expected, ShopStates.Mark(has, wished));

    [Theory]
    [Trait("Spec", "R-2030")]
    [InlineData(NameMark.Wished, false, false, NameMark.Wished)]
    [InlineData(NameMark.Missing, false, true, NameMark.None)]
    [InlineData(NameMark.Missing, true, false, NameMark.Missing)]
    [InlineData(NameMark.Obtained, true, false, NameMark.None)]
    [InlineData(NameMark.Obtained, false, true, NameMark.Obtained)]
    [InlineData(NameMark.None, true, true, NameMark.None)]
    public void Each_star_has_its_setting(NameMark mark, bool missing, bool obtained, NameMark expected) => Assert.Equal(expected, ShopStates.Shown(mark, missing, obtained));

    [Fact]
    [Trait("Spec", "R-2010")]
    public void The_star_is_yellow_and_replaces_the_other_one()
    {
        Assert.Equal(Yellow + "4142", Convert.ToHexString(NameMarks.Of("AB"u8, NameMark.Wished)!));
        Assert.Equal(Yellow + "4142", Convert.ToHexString(NameMarks.Of(Convert.FromHexString(Red + "4142"), NameMark.Wished)!));
        Assert.Equal(Red + "4142", Convert.ToHexString(NameMarks.Of(Convert.FromHexString(Yellow + "4142"), NameMark.Missing)!)); // no longer wished
        Assert.Null(NameMarks.Of("AB"u8, NameMark.None));
    }

    [Fact]
    [Trait("Spec", "R-2010")]
    [Trait("Category", "Adversarial")]
    public void A_cut_name_is_wished_when_all_it_may_be_is()
    {
        var names = new ShopNames([(1, "Lunettes rondes"), (2, "Lunettes carrées"), (3, "Sifflet"), (4, "Sifflet")]);
        Assert.True(names.Wished("Sifflet", i => i == 3));
        Assert.True(names.Wished("Lunettes...", i => i < 3));
        Assert.False(names.Wished("Lunettes...", i => i == 1)); // cut: one or the other
        Assert.False(names.Wished("Acheter", _ => true));
        Assert.False(names.Wished(null, _ => true));
    }

    [Theory]
    [Trait("Spec", "R-2010")]
    [InlineData("Lunettes ron...", "Lunettes rondes", true)]
    [InlineData("Lunettes ron...", "Lunettes carrées", false)] // the line shows another item
    [InlineData("Lunettes rondes", "Lunettes rondes", false)] // whole
    [InlineData("...", "Lunettes rondes", false)]
    [InlineData("", "Lunettes rondes", false)]
    public void A_cut_name_is_still_the_same_item(string name, string full, bool expected)
        => Assert.Equal(expected, NameMarks.IsCut(System.Text.Encoding.UTF8.GetBytes(name), System.Text.Encoding.UTF8.GetBytes(full)));

    [Fact]
    [Trait("Spec", "R-2010")]
    public void A_set_is_wished_with_one_of_its_pieces()
    {
        var sets = new FittingSets([new(1, [10, 11], ["Tenue de plage"])]);
        Assert.True(sets.Wished("Tenue de plage", i => i == 11));
        Assert.False(sets.Wished("Tenue de plage", i => i == 12));
        Assert.False(sets.Wished("Autre tenue", _ => true));
    }
}

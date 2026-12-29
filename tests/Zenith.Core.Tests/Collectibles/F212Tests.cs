using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F212")]
public sealed class F212Tests
{
    [Fact]
    [Trait("Spec", "R-2020")]
    public void The_star_of_a_duty_says_what_it_still_gives()
    {
        Assert.Equal(NameMark.Missing, ShopStates.Duty([(RowStatus.Owned, false), (RowStatus.Missing, false)], false));
        Assert.Equal(NameMark.Missing, ShopStates.Duty([(RowStatus.Available, false)], false));
        Assert.Equal(NameMark.None, ShopStates.Duty([(RowStatus.Owned, false), (RowStatus.Owned, false)], false)); // all is obtained
        Assert.Equal(NameMark.None, ShopStates.Duty([(RowStatus.Owned, false), (RowStatus.Missing, true)], false)); // won, not used yet
        Assert.Equal(NameMark.Wished, ShopStates.Duty([(RowStatus.Missing, false)], true));
        Assert.Equal(NameMark.Wished, ShopStates.Duty([(RowStatus.Owned, false)], true)); // a wished weapon
    }

    [Fact]
    [Trait("Spec", "R-2020")]
    [Trait("Category", "Adversarial")]
    public void Nothing_is_said_of_what_is_not_followed()
    {
        Assert.Equal(NameMark.None, ShopStates.Duty([], false));
        Assert.Equal(NameMark.None, ShopStates.Duty([(null, false), (RowStatus.Unknown, true)], false));
        Assert.Equal(NameMark.None, ShopStates.Duty([(RowStatus.Unknown, false), (RowStatus.Owned, false)], false));
    }

    [Fact]
    [Trait("Spec", "R-2020")]
    public void A_duty_is_known_by_its_name()
    {
        var names = new ShopNames([(1, "Hurloil"), (2, "Hurloil (brutal)"), (3, "Le temple"), (4, "Le temple"), (5, "Le Diadème"), (6, "Le Diadème")]);
        NameMark Of(uint id) => id switch { 1 => NameMark.Wished, 2 or 3 or 4 => NameMark.Missing, 5 => NameMark.Wished, _ => NameMark.None };
        Assert.Equal(NameMark.Wished, names.Mark("Hurloil", Of));
        Assert.Equal(NameMark.Missing, names.Mark("Hurloil (brutal)", Of));
        Assert.Equal(NameMark.None, names.Mark("Hurloil...", Of)); // one or the other
        Assert.Equal(NameMark.Missing, names.Mark("Le temple", Of));
        Assert.Equal(NameMark.None, names.Mark("Le Diadème", Of)); // they do not agree
        Assert.Equal(NameMark.None, names.Mark("???", Of));
    }
}

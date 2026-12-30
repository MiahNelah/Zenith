using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

/// <summary>Spec F257: the player chooses what the shortcut opens under the mouse.</summary>
[Trait("Feature", "F257")]
public sealed class F257Tests
{
    [Fact]
    [Trait("Spec", "R-2460")]
    public void All_is_on_at_first_and_each_goes_off_alone()
    {
        Assert.All(HoverKinds.All, k => Assert.True(HoverKinds.Has(new HashSet<string>(), k)));
        Assert.All(HoverKinds.All, k => Assert.Equal([k], HoverKinds.All.Where(o => !HoverKinds.Has(new HashSet<string> { k.ToString(), "Unknown" }, o))));
    }

    [Theory]
    [Trait("Spec", "R-2461")]
    [InlineData(true, true, true, HoverKind.Monster)] // its sheet leads to the beast
    [InlineData(true, true, false, HoverKind.Monster)]
    [InlineData(true, false, true, HoverKind.Monster)]
    [InlineData(false, true, true, HoverKind.Beast)]
    [InlineData(false, true, false, null)]
    [InlineData(false, false, true, null)]
    public void A_monster_opens_its_sheet_or_that_of_the_beast(bool monsters, bool beasts, bool beast, HoverKind? sheet)
    {
        var off = new HashSet<string>();
        if (!monsters)
        {
            off.Add(nameof(HoverKind.Monster));
        }

        if (!beasts)
        {
            off.Add(nameof(HoverKind.Beast));
        }

        Assert.Equal(sheet, HoverKinds.OfMonster(off, beast));
    }
}

using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F225: a red star for the chosen types only.</summary>
[Trait("Spec", "R-2150")]
public sealed class F225Tests
{
    [Theory]
    [InlineData(nameof(CollectibleKind.Mount), true)]
    [InlineData(nameof(CollectibleKind.PortraitKit), true)] // with the frames
    [InlineData(nameof(CollectibleKind.PortraitFrame), true)]
    [InlineData(nameof(CollectibleKind.Minion), false)]
    [InlineData(nameof(CollectibleKind.Weapon), false)]
    [InlineData(nameof(CollectibleKind.Coffer), false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_the_chosen_types_have_it(string? section, bool expected)
        => Assert.Equal(expected, StarTypes.Has(new HashSet<string> { nameof(CollectibleKind.Mount), nameof(CollectibleKind.PortraitFrame) }, section));

    [Theory]
    [InlineData(nameof(CollectibleKind.Armour))]
    [InlineData(nameof(CollectibleKind.Weapon))]
    [InlineData(nameof(CollectibleKind.Tool))]
    public void All_the_equipment_is_one_type(string section) => Assert.Equal(Sections.Outfit, StarTypes.Of(section));

    [Fact]
    public void Each_type_is_its_own_and_can_be_followed()
    {
        Assert.All(StarTypes.All, s => Assert.Equal(s, StarTypes.Of(s)));
        Assert.All(StarTypes.All, s => Assert.False(Sections.IsInformation(s)));
        Assert.Equal(StarTypes.All.Count, StarTypes.All.Distinct().Count());
    }

    [Fact]
    public void None_is_chosen_at_first() => Assert.DoesNotContain(StarTypes.All, s => StarTypes.Has(new HashSet<string>(), s));
}

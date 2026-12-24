using CollectionTracker.Core.Collectibles;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F126")]
[Trait("Spec", "R-1280")]
[Trait("Category", "Adversarial")]
public sealed class SalvagePagesTests
{
    private static (bool Desynthesis, bool Reduction) Pages(uint type, bool spots = false, bool coffer = false)
        => InfoPages.Of(InfoKind.Item, type, spots, coffer: coffer) is var pages ? (pages.Contains(InfoPage.Desynthesis), pages.Contains(InfoPage.Reduction)) : default;

    [Theory]
    [InlineData(100u, false, false)] // currency
    [InlineData(62u, false, false)] // soul crystal
    [InlineData(82u, false, false)] // gardening
    [InlineData(55u, false, false)] // dye
    [InlineData(58u, false, false)] // materia
    [InlineData(83u, true, false)] // demimateria
    [InlineData(95u, false, false)] // painting
    [InlineData(57u, true, false)]
    [InlineData(64u, true, false)]
    [InlineData(73u, true, false)]
    [InlineData(76u, true, false)]
    [InlineData(78u, true, false)]
    [InlineData(79u, true, false)]
    [InlineData(44u, true, false)] // medicine
    [InlineData(46u, true, false)] // meal
    [InlineData(48u, true, true)] // stone
    [InlineData(61u, true, true)] // miscellany
    [InlineData(34u, true, true)] // gear
    public void By_type(uint type, bool desynthesis, bool reduction)
    {
        Assert.Equal((desynthesis, reduction), Pages(type));
        Assert.Equal((desynthesis, reduction), Pages(type, spots: true));
    }

    [Property]
    public bool The_parts_of_ships_have_neither(byte type) => MiscItems.KindOf(type) != CollectibleKind.Vessel || Pages(type) == (false, false);

    [Property]
    public bool A_coffer_has_neither_whatever_its_type(byte type, bool spots) => Pages(type, spots, true) == (false, false);

    [Property]
    public bool The_sources_are_always_first(byte type, bool spots, bool coffer) => MiscItems.KindOf(type) == CollectibleKind.Vessel ? InfoPages.Of(InfoKind.Item, type, spots, coffer: coffer).Count == 0 : InfoPages.Of(InfoKind.Item, type, spots, coffer: coffer)[0] == InfoPage.Sources; // R-1295

    [Fact]
    public void A_fish_keeps_both() => Assert.Equal([InfoPage.Uses, InfoPage.Desynthesis, InfoPage.Reduction], InfoPages.Of(InfoKind.Fish, 100));
}

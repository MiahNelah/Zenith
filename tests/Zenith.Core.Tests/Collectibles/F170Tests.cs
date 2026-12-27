using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F170")]
[Trait("Spec", "R-1600")]
public sealed class F170Tests
{
    private static readonly StandingRow Tribe = new(6, "Vanu Vanu", 1, 5, [new(1, "Neutre", 150), new(2, "Reconnu", 0)]) { Currency = (21074, "Pièce d'os blanc", 9) };

    private static QuestInfoRow? Line(StandingRow row, int? held, Language language = Language.French)
        => Standings.Fixed(row, null, _ => null, language, held).SingleOrDefault(r => r.ItemId == 21074);

    [Fact]
    public void The_currency_says_how_much_is_held() => Assert.Equal(("42x", "Pièce d'os blanc"), (Line(Tribe, 42)!.Quantity, Line(Tribe, 42)!.Value));

    [Fact]
    [Trait("Category", "Adversarial")]
    public void None_is_told_too() => Assert.Equal("0x", Line(Tribe, 0)!.Quantity);

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Without_character_nothing_is_told() => Assert.Null(Line(Tribe, null)!.Quantity);

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_negative_count_is_none() => Assert.Equal("0x", Line(Tribe, -3)!.Quantity);

    [Fact]
    [Trait("Category", "Adversarial")]
    public void No_currency_no_line()
    {
        Assert.Null(Line(Tribe with { Currency = null }, 42));
        Assert.Null(Line(Tribe with { Currency = (0, "", 0) }, 42));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void The_line_still_leads_to_the_item() => Assert.Equal(new InfoTarget(InfoKind.Item, 21074), Line(Tribe, 42)!.Inside);

    [Property]
    [Trait("Category", "Adversarial")]
    public bool Only_the_currency_line_changes(int held, bool english)
    {
        var language = english ? Language.English : Language.French;
        var with = Standings.Fixed(Tribe, null, _ => null, language, held);
        var without = Standings.Fixed(Tribe, null, _ => null, language);
        return with.Count == without.Count && with.Zip(without).All(p => p.First.ItemId == 21074 || p.First.Equals(p.Second));
    }
}

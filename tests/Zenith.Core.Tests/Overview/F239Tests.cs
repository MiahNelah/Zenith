using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F239")]
public sealed class F239Tests
{
    private static readonly IReadOnlyList<string> Usual = TabFamilies.Order([], Sections.DefaultOrder);

    private static HashSet<string> Hidden(params string[] ids) => new(ids, StringComparer.Ordinal);

    [Fact]
    [Trait("Spec", "R-2282")]
    public void Families_follow_the_order_of_the_player()
    {
        var order = TabFamilies.Order(["Minion", "Mount"], Sections.DefaultOrder, [TabFamilies.Items, "?", TabFamilies.Equipment]).ToList();
        Assert.Equal(Usual.Count, order.Count);
        Assert.True(order.IndexOf("Material") < order.IndexOf("Outfit"));
        Assert.True(order.IndexOf("Minion") < order.IndexOf("Mount"));
        Assert.Equal(TabFamilies.All, TabFamilies.InOrder(null));
    }

    [Fact]
    [Trait("Spec", "R-2282")]
    public void A_tab_moves_among_those_of_its_line()
    {
        var order = TabFamilies.Move(Usual, "Minion", -1);
        Assert.Equal(["Minion", "Mount"], order.Where(s => s is "Mount" or "Minion"));
        Assert.Equal(["Misc", "Currency", "OtherMisc"], TabFamilies.Move(Usual, "Currency", -1).Where(s => s is "Misc" or "Currency" or "OtherMisc"));
    }

    [Theory]
    [Trait("Spec", "R-2282")]
    [Trait("Category", "Adversarial")]
    [InlineData("Outfit", -1)]
    [InlineData("Mount", -1)] // first of its family, not of the list
    [InlineData("OtherMisc", -1)] // never before the tab it is under
    [InlineData("FadedRoll", 1)]
    [InlineData("Minion", 2)]
    [InlineData("?", 1)]
    public void Nothing_moves_past_an_end(string section, int step) => Assert.Equal(Usual, TabFamilies.Move(Usual, section, step));

    [Property]
    [Trait("Spec", "R-2282")]
    [Trait("Category", "Adversarial")]
    public bool Moving_back_undoes_a_move(byte which, bool up)
    {
        var section = Usual[which % Usual.Count];
        var step = up ? -1 : 1;
        var moved = TabFamilies.Move(Usual, section, step);
        return moved.SequenceEqual(Usual) || TabFamilies.Move(moved, section, -step).SequenceEqual(Usual);
    }

    [Fact]
    [Trait("Spec", "R-2283")]
    public void What_is_hidden()
    {
        Assert.False(TabVisibility.Shows(Hidden("Mount"), "Mount"));
        Assert.True(TabVisibility.Shows(Hidden("Mount"), "Minion"));
        Assert.False(TabVisibility.Shows(Hidden(TabFamilies.Collections), "Minion"));
        Assert.False(TabVisibility.Shows(Hidden("PortraitFrame"), "PortraitKit")); // under it
        Assert.True(TabVisibility.Shows(Hidden("PortraitKit"), "PortraitFrame"));
        Assert.True(TabVisibility.Shows(Hidden("Instance"), "Raid")); // on the first line, each for itself
        Assert.False(TabVisibility.Shows(Hidden("SideContent"), "Eureka")); // R-1646
    }

    [Theory]
    [InlineData("OtherMisc", "Misc / OtherMisc")]
    [InlineData("Eureka", "SideContent / Eureka")]
    [InlineData("Misc", "Misc")]
    [InlineData("Mount", "Mount")]
    [InlineData("Dungeon", "Dungeon")] // on the first line of its family
    [Trait("Spec", "R-2323")]
    public void The_name_of_a_tab_with_the_one_above(string section, string expected) => Assert.Equal(expected, TabFamilies.PathOf(section, s => s));

    [Fact]
    [Trait("Spec", "R-2284")]
    public void The_tab_displayed_is_listed()
    {
        Assert.Equal(["Minion"], TabVisibility.Listed(Hidden("Mount"), ["Mount", "Minion"], null));
        Assert.Equal(["Mount", "Minion"], TabVisibility.Listed(Hidden("Mount"), ["Mount", "Minion"], "Mount"));
        Assert.Equal(["PortraitFrame", "PortraitKit"], TabVisibility.Listed(Hidden(TabFamilies.Collections), ["Mount", "PortraitFrame", "PortraitKit"], "PortraitKit"));
        Assert.Equal(["Raid"], TabVisibility.Listed(Hidden(TabFamilies.Duties), ["Instance", "Raid", "Trial"], "Raid"));
        Assert.Empty(TabVisibility.Listed(Hidden([.. TabFamilies.All.Select(f => f.Id)]), Usual, "Recap"));
    }

    [Fact]
    [Trait("Spec", "R-2287")]
    public void Every_rule_is_set_in_one_place()
    {
        Assert.Equal(TrackingRules.All, TrackingRules.OfGear.Concat(TrackingRules.OfAll));
        Assert.Equal([TrackingRule.LockedClass, TrackingRule.NewExpansion, TrackingRule.OpenExpansion], TrackingRules.OfAll);
    }

    [Fact]
    [Trait("Spec", "R-2286")]
    public void Side_contents_are_hidden_one_by_one()
    {
        string[] ids = [.. SideContents.All.Select(s => SideContents.IdOf(s.Id))];
        Assert.Equal(["Eureka", "Bozja", "SideIshgard", "SideIsland", "OccultCrescent", "CosmicExploration"], ids);
        Assert.DoesNotContain(SideContent.Island, SideContents.Listed(Hidden("SideIsland")));
        Assert.Equal(5, SideContents.Listed(Hidden("SideIsland")).Count);
        Assert.False(TabVisibility.ShowsCard(Hidden("SideIsland"), "SideIsland"));
        Assert.True(TabVisibility.ShowsCard(Hidden("SideIsland"), "Eureka"));
        Assert.False(TabVisibility.ShowsCard(Hidden("SideContent"), "Eureka"));
        Assert.True(TabVisibility.Shows(Hidden("SideIsland"), "SideContent"));
    }

    [Fact]
    [Trait("Spec", "R-2286")]
    [Trait("Category", "Adversarial")]
    public void Without_any_card_the_tab_goes_too()
    {
        var all = Hidden([.. SideContents.All.Select(s => SideContents.IdOf(s.Id))]);
        Assert.False(TabVisibility.Shows(all, "SideContent"));
        Assert.Equal(SideContents.All.Count, SideContents.Listed(all).Count); // a link still finds them
    }

    [Property]
    [Trait("Spec", "R-2283")]
    public bool Nothing_is_hidden_at_first(byte which) => TabVisibility.Shows(Hidden(), Usual[which % Usual.Count]);
}

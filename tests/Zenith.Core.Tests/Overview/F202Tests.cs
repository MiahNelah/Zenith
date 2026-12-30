using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F202")]
public sealed class F202Tests
{
    private static SectionProgress Tab(string id, int owned, int total, bool known = true) => new(id, new Progress(owned, total), known);

    [Fact]
    [Trait("Spec", "R-1920")]
    public void Every_tab_is_in_one_family()
        => Assert.Equal(Sections.DefaultOrder.Order(StringComparer.Ordinal), TabFamilies.All.SelectMany(f => f.Members).Order(StringComparer.Ordinal));

    [Fact]
    [Trait("Spec", "R-1920")]
    [Trait("Category", "Adversarial")]
    public void What_is_not_a_tab_has_no_family()
    {
        Assert.Null(TabFamilies.Of(null));
        Assert.Null(TabFamilies.Of("Recap"));
        Assert.Null(TabFamilies.Of("mount"));
        Assert.DoesNotContain(TabFamilies.All, f => Sections.DefaultOrder.Contains(f.Id)); // an entry of the rail is never taken for a tab
    }

    [Fact]
    [Trait("Spec", "R-1923")]
    public void The_usual_order_is_that_of_the_families()
        => Assert.Equal(TabFamilies.All.SelectMany(f => f.Members), TabFamilies.Order([], Sections.DefaultOrder));

    [Fact]
    [Trait("Spec", "R-1923")]
    [Trait("Category", "Adversarial")]
    public void An_order_saved_before_holds_inside_each_family()
    {
        var order = TabFamilies.Order(["Title", "Minion", "Mount", "?", "Quest"], Sections.DefaultOrder).ToList();
        Assert.True(order.IndexOf("Minion") < order.IndexOf("Mount"));
        Assert.True(order.IndexOf("Title") < order.IndexOf("Quest"));
        Assert.True(order.IndexOf("Mount") < order.IndexOf("Title")); // the families do not move
    }

    [Property]
    [Trait("Spec", "R-1923")]
    public bool Families_stay_whole_after_any_move(byte[] saved)
    {
        var order = TabFamilies.Order([.. saved.Select(b => Sections.DefaultOrder[b % Sections.DefaultOrder.Count])], Sections.DefaultOrder);
        return order.Count == Sections.DefaultOrder.Count && order.Select(t => TabFamilies.Of(t)!.Id).Aggregate(new List<string>(), (seen, f) => seen.LastOrDefault() == f ? seen : [.. seen, f]).SequenceEqual(TabFamilies.All.Select(f => f.Id))
            && TabFamilies.Order(order, Sections.DefaultOrder).SequenceEqual(order);
    }

    [Fact]
    [Trait("Spec", "R-1924")]
    public void A_family_is_finished_with_all_its_tabs()
    {
        Assert.Equal([TabFamilies.Collections], TabFamilies.Finished([Tab("Mount", 2, 2), Tab("Minion", 3, 3), Tab("Emote", 0, 0), Tab("Quest", 1, 2)]));
        Assert.Empty(TabFamilies.Finished([Tab("Mount", 2, 2), Tab("Minion", 2, 3)]));
        Assert.Empty(TabFamilies.Finished([Tab("Mount", 2, 2, false)]));
        Assert.Empty(TabFamilies.Finished([]));
    }

    [Fact]
    [Trait("Spec", "R-1922")]
    public void Lines_are_even_and_full()
    {
        Assert.Equal([(0f, 50f, 0), (50f, 50f, 0)], TabFamilies.Lines([40f, 20f], 100f));
        Assert.Equal([(0f, 80f, 0), (80f, 20f, 0)], TabFamilies.Lines([75f, 15f], 100f)); // half is not enough for the first one
        Assert.Equal([(0f, 50f, 0), (50f, 50f, 0), (0f, 100f, 1)], TabFamilies.Lines([40f, 40f, 40f], 100f));
        Assert.Empty(TabFamilies.Lines([], 100f));
    }

    [Property]
    [Trait("Spec", "R-1922")]
    [Trait("Category", "Adversarial")]
    public bool Every_tab_has_its_place(byte[] needs)
    {
        const float Room = 300f;
        var places = TabFamilies.Lines([.. needs.Select(n => 1f + n)], Room);
        return places.Count == needs.Length && places.GroupBy(p => p.Line).All(l => Math.Abs(l.Sum(p => p.Width) - Room) < 0.1f)
            && places.Zip(needs).All(p => p.First.Width > p.Second + 0.9f);
    }

    [Theory]
    [Trait("Spec", "R-1925")]
    [InlineData("PortraitKit", new[] { "PortraitFrame", "PortraitKit" })]
    [InlineData("PortraitFrame", new[] { "PortraitFrame", "PortraitKit" })]
    [InlineData("Currency", new[] { "Misc", "OtherMisc", "Currency" })]
    [InlineData("Coffer", new string[0])] // R-2200
    [InlineData("Gardening", new string[0])]
    [InlineData("Mount", new string[0])]
    [InlineData("Raid", new string[0])] // the duties are a family
    [InlineData("SideContent", new string[0])] // R-1646
    [InlineData("Recap", new string[0])]
    public void Tabs_under_another(string current, string[] under)
        => Assert.Equal(under, TabFamilies.Under(TabFamilies.Order([], Sections.DefaultOrder).Where(s => !SideContents.Replaced(s)), current));

    [Fact]
    [Trait("Spec", "R-1925")]
    public void The_first_line_leaves_them_out()
    {
        Assert.All(["PortraitFrame", "Misc", "Coffer", "TreasureMap", "Gardening", "Vessel", "Mount", "Raid", "Painting", "Outfit"], s => Assert.True(TabFamilies.IsFirstLevel(s)));
        Assert.All(["PortraitKit", "Currency", "FadedRoll", "Tackle"], s => Assert.False(TabFamilies.IsFirstLevel(s)));
    }

    [Theory]
    [Trait("Spec", "R-2200")]
    [InlineData("Gardening", TabFamilies.Housing)]
    [InlineData("Vessel", TabFamilies.Housing)]
    [InlineData("Coffer", TabFamilies.Items)]
    [InlineData("TreasureMap", TabFamilies.Items)]
    public void Where_the_player_looks_for_them(string tab, string family) => Assert.Equal(family, TabFamilies.Of(tab)!.Id);

    [Property]
    [Trait("Spec", "R-1925")]
    [Trait("Category", "Adversarial")]
    public bool A_group_stays_behind_its_tab(byte[] saved)
    {
        var order = TabFamilies.Order([.. saved.Select(b => Sections.DefaultOrder[b % Sections.DefaultOrder.Count])], Sections.DefaultOrder).ToList();
        return order.Where(s => !TabFamilies.IsFirstLevel(s)).All(s => SubTabs.LeaderOf(order[order.IndexOf(s) - 1]) == SubTabs.LeaderOf(s));
    }

    [Fact]
    [Trait("Spec", "R-1925")]
    [Trait("Category", "Adversarial")]
    public void A_tab_left_without_its_own_keeps_its_place()
        => Assert.Equal(["Mount", "FadedRoll", "PortraitKit"], TabFamilies.Order([], ["PortraitKit", "FadedRoll", "Mount"]));
}

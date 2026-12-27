using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F120")]
public sealed class SubTabsTests
{
    private static MiscRow Row(uint id, uint type) => new(id, $"i{id}", 1, type, $"t{type}", 1, 1);

    [Fact]
    [Trait("Spec", "R-1220")]
    [Trait("Category", "Adversarial")]
    public void A_tab_is_in_one_group_at_most_and_exists()
    {
        var members = SubTabs.Groups.SelectMany(g => g.Members).ToList();
        Assert.Equal(members.Count, members.Distinct().Count());
        Assert.All(members, m => Assert.Contains(m, Sections.DefaultOrder));
        Assert.All(SubTabs.Groups, g => Assert.True(g.Members.Count > 1));
    }

    [Fact]
    [Trait("Spec", "R-1220")]
    [Trait("Category", "Adversarial")]
    public void The_members_follow_their_leader_in_the_default_order()
        => Assert.All(SubTabs.Groups, g => Assert.Equal(g.Members, Sections.DefaultOrder.SkipWhile(s => s != g.Leader).Take(g.Members.Count)));

    [Property]
    [Trait("Spec", "R-1220")]
    [Trait("Category", "Adversarial")]
    public bool Every_tab_can_be_reached_from_the_side_bar(byte index)
    {
        var tab = Sections.DefaultOrder[index % Sections.DefaultOrder.Count];
        var leader = SubTabs.LeaderOf(tab);
        return SubTabs.Leaders(Sections.DefaultOrder).Contains(leader) && SubTabs.LeaderOf(leader) == leader && (leader == tab || SubTabs.GroupOf(leader)!.Members.Contains(tab));
    }

    [Fact]
    [Trait("Spec", "R-1220")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_tab_is_alone()
    {
        Assert.Null(SubTabs.GroupOf(null));
        Assert.Null(SubTabs.GroupOf("fish"));
        Assert.Equal("Mount", SubTabs.LeaderOf("Mount"));
    }

    [Fact]
    [Trait("Spec", "R-1221")]
    [Trait("Category", "Adversarial")]
    public void The_tab_told_wins_over_the_category()
    {
        var tabs = MiscItems.BuildAll([Row(1, 61), Row(2, 61) with { Tab = CollectibleKind.Coffer }, Row(3, 63) with { Tab = CollectibleKind.Coffer }, Row(4, 33)], new HashSet<uint> { 9 }, _ => [], Language.French);
        Assert.Equal([1u], tabs[CollectibleKind.Misc].Rows.Select(r => r.Id));
        Assert.Equal([2u, 3u], tabs[CollectibleKind.Coffer].Rows.Select(r => r.Id));
        Assert.Equal([4u], tabs[CollectibleKind.Tackle].Rows.Select(r => r.Id));
        Assert.Empty(tabs[CollectibleKind.OtherMisc].Rows);
    }

    [Fact]
    [Trait("Spec", "R-1220")]
    [Trait("Category", "Adversarial")]
    public void Each_content_has_its_tab()
    {
        Assert.All(Areas.Kinds, k => Assert.Contains(Areas.All, a => a.Tab == k));
        Assert.All(Areas.Kinds.Where(k => k != CollectibleKind.SideContent), k => Assert.True(Areas.All.Count(a => a.Tab == k) > 1)); // R-1250
        Assert.All(Areas.All.Where(a => a.Tab == CollectibleKind.SideContent).GroupBy(a => a.Group), g => Assert.Single(g));
        Assert.Null(Areas.GroupOf(CollectibleKind.SideContent));
        Assert.Equal(Areas.Eureka, Areas.GroupOf(CollectibleKind.Eureka));
        Assert.Null(Areas.GroupOf(CollectibleKind.Mount));
    }

    [Fact]
    [Trait("Spec", "R-1250")]
    [Trait("Category", "Adversarial")]
    public void The_side_bar_has_every_tab_once_under_its_own()
    {
        var tree = SubTabs.Tree(Sections.DefaultOrder.Reverse());
        Assert.Equal(Sections.DefaultOrder.Where(s => !SideContents.Replaced(s)).Order() /* R-1646 */, tree.Select(t => t.Section).Order());
        for (var i = 0; i < tree.Count; i++)
        {
            Assert.Equal(tree[i].Under, SubTabs.LeaderOf(tree[i].Section) != tree[i].Section);
            Assert.True(!tree[i].Under || SubTabs.LeaderOf(tree[i - 1].Section) == SubTabs.LeaderOf(tree[i].Section));
        }
    }

    [Property]
    [Trait("Spec", "R-1261")]
    [Trait("Category", "Adversarial")]
    public bool The_entry_of_a_tab_is_always_in_the_side_bar(byte index, byte closed)
    {
        var folded = SubTabs.Groups.Where((_, i) => (closed >> i & 1) != 0).Select(g => g.Leader).ToHashSet();
        var tree = SubTabs.Tree(Sections.DefaultOrder, folded).Select(t => t.Section).ToList();
        return tree.Count(s => s == SubTabs.EntryOf(Sections.DefaultOrder[index % Sections.DefaultOrder.Count], folded)) == 1
               && !SubTabs.Groups.Where(g => folded.Contains(g.Leader)).SelectMany(g => g.Members.Skip(1)).Any(tree.Contains);
    }

    [Fact]
    [Trait("Spec", "R-1261")]
    [Trait("Category", "Adversarial")]
    public void A_name_that_folds_nothing_changes_nothing()
        => Assert.Equal(SubTabs.Tree(Sections.DefaultOrder), SubTabs.Tree(Sections.DefaultOrder, new HashSet<string> { "Mount", "Tackle", "?" }));

    [Fact]
    [Trait("Spec", "R-1260")]
    [Trait("Category", "Adversarial")]
    public void No_furnishing_has_a_page_of_uses() => Assert.All([57u, 64u, 73u, 76u, 77u, 78u, 79u, 80u, 95u], t => Assert.False(MiscItems.HasUses(t)));
}

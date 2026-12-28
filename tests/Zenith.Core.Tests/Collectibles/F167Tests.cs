using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F167")]
public sealed class F167Tests
{
    private static readonly CollectibleKind[] Own = [CollectibleKind.Dungeon, CollectibleKind.VariantDungeon, CollectibleKind.DeepDungeon, CollectibleKind.Trial, CollectibleKind.Raid, CollectibleKind.AllianceRaid];

    private static IEnumerable<uint> Ids(CollectibleKind kind, params DutyRow[] rows) => Duties.Build(kind, rows, Language.French).Rows.Select(r => r.Id);

    [Fact]
    [Trait("Spec", "R-1570")]
    public void It_lists_the_three_kinds()
        => Assert.Equal([1u, 2u, 3u], Ids(CollectibleKind.Instance, F45Data.Duty(1, 2, ""), F45Data.Duty(2, 4, "Trials (Endwalker)"), F45Data.Duty(3, 5, "")).Order());

    [Fact]
    [Trait("Spec", "R-1570")]
    [Trait("Category", "Adversarial")]
    public void What_no_tab_has_stays_out()
        => Assert.Equal([1u], Ids(CollectibleKind.Instance, F45Data.Duty(1, 2, ""), F45Data.Duty(2, 3, ""), F45Data.Duty(3, 5, "") with { Name = " " }, F45Data.Duty(4, 2, "") with { Instance = 0 }));

    [Fact]
    [Trait("Spec", "R-1570")]
    [Trait("Category", "Adversarial")]
    public void The_three_tabs_go_under_it()
    {
        Assert.All(Own, k => Assert.Equal("Instance", SubTabs.LeaderOf(k.ToString())));
        Assert.Equal(["Instance"], SubTabs.Tree(Sections.DefaultOrder, new HashSet<string> { "Instance" }).Select(t => t.Section).Where(s => s is "Instance" or "Dungeon" or "VariantDungeon" or "DeepDungeon" or "Trial" or "Raid" or "AllianceRaid"));
        Assert.Equal("SideContent", SubTabs.LeaderOf("Eureka")); // the side contents did not move
    }

    [Fact]
    [Trait("Spec", "R-1570")]
    [Trait("Category", "Adversarial")]
    public void An_order_saved_before_keeps_them_together()
    {
        var tree = SubTabs.Tree(TabOrder.Apply(["Raid", "Mount", "Dungeon", "Trial"], Sections.DefaultOrder)).Select(t => t.Section).ToList();
        var at = tree.IndexOf("Instance");
        Assert.Equal(["Instance", "Dungeon", "VariantDungeon", "DeepDungeon", "Trial", "Raid", "AllianceRaid"], tree.Skip(at).Take(7));
        Assert.Equal(Sections.DefaultOrder.Count(s => !SideContents.Replaced(s)) /* R-1646 */, tree.Count);
    }

    [Fact]
    [Trait("Spec", "R-1571")]
    [Trait("Category", "Adversarial")]
    public void It_has_the_states_of_a_duty()
    {
        Assert.Equal(StateFilters.For(CollectibleKind.Dungeon, false, false), StateFilters.For(CollectibleKind.Instance, false, false));
        Assert.All(Enum.GetValues<RowStatus>(), s => Assert.Equal(DisplayRows.StatusLabel(CollectibleKind.Raid, s), DisplayRows.StatusLabel(CollectibleKind.Instance, s)));
        Assert.Equal([ItemAction.OpenDuty], ItemMenus.KindActions(CollectibleKind.Instance, RowStatus.Available));
        Assert.Equal(NameKeys.Of(CollectibleKind.Raid, 5), NameKeys.Of(CollectibleKind.Instance, 5));
    }

    [Fact]
    [Trait("Spec", "R-1571")]
    [Trait("Category", "Adversarial")]
    public void Only_it_repeats_the_lines_of_others() => Assert.Equal([CollectibleKind.Instance], Enum.GetValues<CollectibleKind>().Where(Duties.Repeats));

    [Property]
    [Trait("Spec", "I-1570")]
    [Trait("Category", "Adversarial")]
    public bool Each_duty_is_in_one_tab_and_in_the_whole(byte[] types)
    {
        DutyRow[] rows = [.. (types ?? []).Select((t, i) => F45Data.Duty((uint)i + 1, (uint)(t % 40), ""))];
        return Own.SelectMany(k => Ids(k, rows)).Order().SequenceEqual(Ids(CollectibleKind.Instance, rows).Order());
    }
}

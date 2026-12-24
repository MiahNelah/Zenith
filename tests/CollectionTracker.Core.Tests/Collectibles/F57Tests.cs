using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F57Data
{
    public static ItemRow Head(string name) => new(0, 0, name, RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true };

    public static ItemRow Line(uint id) => new(id, 0, $"n{id}", RowStatus.Missing, string.Empty, string.Empty);

    public static readonly ItemRow[] Rows = [Head("A (2)"), Line(1), Line(2), Head("B (2025) (1)"), Line(3)];
}

[Trait("Feature", "F57")]
public sealed class F57Tests
{
    [Fact]
    [Trait("Spec", "R-610")]
    public void Groups_start_open_and_close()
    {
        Assert.Equal(["- A (2)", "n1", "n2", "- B (2025) (1)", "n3"], GroupFolds.Fold(F57Data.Rows, new HashSet<string>(), false).Select(r => r.Name));
        Assert.Equal(["+ A (2)", "- B (2025) (1)", "n3"], GroupFolds.Fold(F57Data.Rows, new HashSet<string> { "A" }, false).Select(r => r.Name));
        Assert.All(GroupFolds.Fold(F57Data.Rows, new HashSet<string>(), false).Where(r => r.IsHeader), r => Assert.True(r.Expandable));
    }

    [Property]
    [Trait("Spec", "R-610")]
    public bool Clicking_every_title_twice_changes_nothing(byte[] seeds)
    {
        var rows = (seeds ?? []).SelectMany((n, i) => new[] { F57Data.Head($"g{i} ({n % 4})") }.Concat(Enumerable.Range(0, n % 4).Select(k => F57Data.Line((uint)((i * 10) + k + 1))))).ToList();
        var closed = new HashSet<string>();
        var before = GroupFolds.Fold(rows, closed, false);
        closed.UnionWith(before.Where(r => r.IsHeader).Select(GroupFolds.Key));
        var folded = GroupFolds.Fold(rows, closed, false);
        closed.ExceptWith(folded.Select(GroupFolds.Key));
        return folded.All(r => r.IsHeader) && closed.Count == 0 && before.Count == rows.Count && GroupFolds.Fold(rows, closed, false).SequenceEqual(before);
    }

    [Fact]
    [Trait("Spec", "R-611")]
    public void What_the_game_says_wins_then_the_announcement_then_the_level()
    {
        DutyHint[] hints = [new(10, 50, false), new(11, 60, true), new(12, 55, true)];
        Assert.Equal(7u, Duties.UnlockQuest([0, 7, 8], hints));
        Assert.Equal(12u, Duties.UnlockQuest([0], hints));
        Assert.Equal(10u, Duties.UnlockQuest([], [new(9, 60, false), new(10, 50, false)]));
    }

    [Fact]
    [Trait("Spec", "R-612")]
    public void A_duty_leads_to_its_quest_whatever_its_state()
    {
        Assert.Equal([ItemAction.UnlockQuest], ItemMenus.KindActions(CollectibleKind.Raid, RowStatus.Missing, true, true));
        Assert.Equal([ItemAction.OpenDuty, ItemAction.UnlockQuest], ItemMenus.KindActions(CollectibleKind.Raid, RowStatus.Available, true, true));
        Assert.Equal([ItemAction.OpenDuty, ItemAction.UnlockQuest], ItemMenus.KindActions(CollectibleKind.Raid, RowStatus.Owned, true, true));
        Assert.Equal([ItemAction.UnlockQuest], ItemMenus.KindActions(CollectibleKind.Raid, RowStatus.Unknown, true, true));
        Assert.Equal([ItemAction.OpenDuty], ItemMenus.KindActions(CollectibleKind.Raid, RowStatus.Owned));
    }

    [Fact]
    [Trait("Spec", "R-612")]
    public void A_variant_leads_to_its_line()
    {
        var c = F55Tests.Build(F55Tests.Companies());
        Assert.Equal("En bonne compagnie", c.LineOf(3)?.Name);
        Assert.Equal(20u, c.LineOf(20)?.Id);
    }
}

[Trait("Feature", "F57")]
[Trait("Category", "Adversarial")]
public sealed class F57AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-610")]
    public void A_search_opens_everything()
        => Assert.Equal(5, GroupFolds.Fold(F57Data.Rows, new HashSet<string> { "A", "B (2025)" }, true).Count);

    [Fact]
    [Trait("Spec", "R-610")]
    public void Lines_without_a_title_stay()
        => Assert.Equal([1u], GroupFolds.Fold([F57Data.Line(1)], new HashSet<string> { "A" }, false).Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-610")]
    public void An_unknown_closed_group_changes_nothing()
        => Assert.Equal(5, GroupFolds.Fold(F57Data.Rows, new HashSet<string> { "Z" }, false).Count(r => r.Expandable == r.IsHeader));

    [Fact]
    [Trait("Spec", "R-611")]
    public void Nothing_known_no_quest() => Assert.Equal(0u, Duties.UnlockQuest([0, 0], []));

    [Fact]
    [Trait("Spec", "R-611")]
    public void Same_level_the_first_quest_whatever_the_order()
        => Assert.Equal(4u, Duties.UnlockQuest([], [new(5, 50, true), new(4, 50, true)]));

    [Fact]
    [Trait("Spec", "R-612")]
    public void No_quest_or_no_duty_no_action()
    {
        Assert.Empty(ItemMenus.KindActions(CollectibleKind.Dungeon, RowStatus.Missing));
        Assert.Empty(ItemMenus.KindActions(CollectibleKind.Emote, RowStatus.Missing, true, true));
    }

    [Fact]
    [Trait("Spec", "R-612")]
    public void A_duty_outside_the_finder_still_has_its_quest()
        => Assert.Equal([ItemAction.UnlockQuest], ItemMenus.KindActions(CollectibleKind.Dungeon, RowStatus.Owned, false, true));

    [Fact]
    [Trait("Spec", "R-612")]
    public void An_unknown_quest_has_no_line() => Assert.Null(F55Tests.Build(F55Tests.Companies()).LineOf(999));
}

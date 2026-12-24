using CollectionTracker.Core.Collectibles;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class PriorData
{
    public static DutyRow Raid(uint id, int sort, string name, uint quest = 0, int expansion = 3)
        => new(id, id, name, 0, 80, 5, name.Contains("(Savage)", StringComparison.Ordinal) ? "Savage Raids" : "Normal Raids", sort, expansion, name) { UnlockedBy = quest };

    public static DutyRow Trial(uint id, string name, uint quest = 0, uint type = 4)
        => new(id, id, name, 0, 80, type, "High-end Trials", (int)id, 3, name) { UnlockedBy = quest };

    public static DutyRow[] Tier(uint savageQuest = 0) =>
    [
        Raid(1, 1, "Gate: A", 11), Raid(2, 2, "Gate: B", 12), Raid(3, 3, "Gate: C", 13), Raid(4, 4, "Gate: D", 14),
        Raid(5, 5, "Gate: A (Savage)", savageQuest), Raid(6, 6, "Gate: B (Savage)"), Raid(7, 7, "Gate: C (Savage)"), Raid(8, 8, "Gate: D (Savage)"),
    ];

    public static uint QuestOf(this IEnumerable<DutyRow> rows, uint id) => Duties.WithPriorQuests([.. rows]).Single(d => d.Id == id).UnlockedBy;
}

[Trait("Feature", "F57")]
[Trait("Spec", "R-613")]
public sealed class F57PriorTests
{
    [Fact]
    public void A_savage_tier_follows_the_last_normal_quest()
        => Assert.Equal([14u, 14u, 14u, 14u], Duties.WithPriorQuests(PriorData.Tier()).Skip(4).Select(d => d.UnlockedBy));

    [Fact]
    public void A_savage_tier_with_a_quest_keeps_it()
    {
        var rows = Duties.WithPriorQuests(PriorData.Tier(99));
        Assert.Equal([99u, 99u, 99u, 99u], rows.Skip(4).Select(d => d.UnlockedBy));
        Assert.Equal([false, true, true, true], rows.Skip(4).Select(d => d.Prior));
    }

    [Fact]
    public void An_extreme_trial_follows_its_normal_version()
        => Assert.Equal(21u, new[] { PriorData.Trial(9001, "Cinder", 21), PriorData.Trial(9002, "Cinder (Extreme)") }.QuestOf(9002));

    [Fact]
    public void Later_turns_follow_the_first()
        => Assert.Equal(31u, new[] { PriorData.Raid(1, 1, "Coil 1", 31, 0), PriorData.Raid(2, 2, "Coil 2", 0, 0), PriorData.Raid(3, 3, "Coil 3", 0, 0) }.QuestOf(3));

    [Fact]
    public void An_ultimate_goes_through_its_savage_raid_to_a_quest()
    {
        var tier = PriorData.Tier().Select(d => d.Id == 8 ? d with { Id = 690 } : d);
        Assert.Equal(14u, tier.Append(PriorData.Trial(694, "Epic (Ultimate)", 0, 28)).QuestOf(694));
    }

    [Theory]
    [InlineData(725u, 69372u)]
    [InlineData(761u, 69562u)]
    public void Two_duties_follow_a_quest_outright(uint duty, uint quest)
        => Assert.Equal(quest, new[] { PriorData.Trial(duty, "x") }.QuestOf(duty));

    [Property]
    public bool A_quest_of_the_game_is_never_replaced(ushort[] quests)
    {
        var rows = (quests ?? []).Select((q, i) => PriorData.Raid((uint)i + 1, i, $"R{i}", q)).ToList();
        return Duties.WithPriorQuests(rows).Zip(rows).All(p => p.First.Id == p.Second.Id && (p.Second.UnlockedBy == 0 || p.First == p.Second));
    }
}

[Trait("Feature", "F57")]
[Trait("Spec", "R-613")]
[Trait("Category", "Adversarial")]
public sealed class F57PriorAdversarialTests
{
    [Fact]
    public void No_duty_no_error() => Assert.Empty(Duties.WithPriorQuests([]));

    [Fact]
    public void Nothing_to_follow_no_quest_and_no_mark()
    {
        var row = Duties.WithPriorQuests([PriorData.Trial(9002, "Alone (Extreme)")]).Single();
        Assert.Equal((0u, false), (row.UnlockedBy, row.Prior));
    }

    [Fact]
    public void An_ultimate_without_its_raid_has_no_quest() => Assert.Equal(0u, new[] { PriorData.Trial(694, "Epic (Ultimate)", 0, 28) }.QuestOf(694));

    [Fact]
    public void Another_expansion_is_never_followed()
        => Assert.Equal(0u, new[] { PriorData.Raid(1, 1, "Old", 31, 0), PriorData.Raid(2, 2, "New", 0, 1) }.QuestOf(2));

    [Fact]
    public void The_order_of_the_rows_does_not_matter()
        => Assert.Equal(14u, PriorData.Tier().Reverse().QuestOf(5));

    [Fact]
    public void Missing_english_names_are_harmless()
        => Assert.Equal(0u, new[] { PriorData.Trial(9001, "x", 5) with { EnglishName = null }, PriorData.Trial(9002, "y") with { EnglishName = null } }.QuestOf(9002));

    [Fact]
    public void The_three_parts_of_Alexander_are_three_tiers()
    {
        DutyRow[] rows =
        [
            PriorData.Raid(1, 1, "Alexander - The Fist of the Father (Savage)", 51), PriorData.Raid(2, 2, "Alexander - The Cuff of the Father (Savage)"),
            PriorData.Raid(3, 3, "Alexander - The Fist of the Son (Savage)", 52), PriorData.Raid(4, 4, "Alexander - The Cuff of the Son (Savage)"),
        ];
        Assert.Equal([51u, 51u, 52u, 52u], Duties.WithPriorQuests(rows).Select(d => d.UnlockedBy));
    }

    [Fact]
    public void A_missing_floor_does_not_mix_two_tiers()
    {
        var other = new[] { PriorData.Raid(11, 11, "Verse: A", 41), PriorData.Raid(12, 12, "Verse: A (Savage)") };
        Assert.Equal(41u, PriorData.Tier().Where(d => d.Id != 8).Concat(other).QuestOf(12));
    }
}

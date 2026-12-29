using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F221: the reminders.</summary>
public sealed class F221Tests
{
    private const long Now = 1_800_000_000;
    private const ReminderKinds Every = ReminderKinds.Retainers | ReminderKinds.Squadron | ReminderKinds.Map;

    private static IReadOnlyList<QuestInfoRow> Rows(RemindersSeen seen, ReminderKinds shown = Every, bool folded = false) => Reminders.Rows(seen, shown, folded, Now, task => task == 0 ? 0 : 3600, Language.French);

    private static IReadOnlyList<RowReminder?> Lines(RemindersSeen seen, ReminderKinds shown = Every) => [.. Rows(seen, shown).Skip(1).Select(r => r.Reminder)];

    [Fact]
    [Trait("Spec", "R-2110")]
    public void Each_retainer_has_its_line_those_that_are_back_first()
    {
        var seen = new RemindersSeen([new("Cy", Now + 90), new("Ana", Now - 5), new("Bo", 0)], Now + 3900, Now);
        Assert.Equal("- Rappels (3 à faire)", Rows(seen)[0].Label);
        Assert.Equal(["Ana", "Bo", "Cy", "Escouade", "Carte au trésor"], Lines(seen).Select(l => l?.Name));
        Assert.Equal(["À relancer", "À relancer", "dans 2 min", "dans 1 h 05", "À récolter"], Lines(seen).Select(l => l?.State));
        Assert.Equal([true, true, false, false, true], Lines(seen).Select(l => l?.Ready == true));
        Assert.Equal("- Rappels", Rows(seen, ReminderKinds.Squadron)[0].Label);
    }

    [Fact]
    [Trait("Spec", "R-2113")]
    public void The_bar_is_the_part_of_the_wait_that_is_over()
    {
        var seen = new RemindersSeen([new("Ana", Now + 900) { Job = 16, Task = 1 }, new("Bo", Now + 1000)], Now + (9 * 3600), 1) { Company = 2 };
        Assert.Equal([0.75f, null, 0.5f, 1f], Lines(seen).Select(l => l?.Share));
        Assert.Equal([62116u, 60425u, 60872u, 61808u], Lines(seen).Select(l => l?.Icon ?? 0));
        Assert.Equal(0f, Lines(new RemindersSeen([new("Ana", Now + 9000) { Task = 1 }], null, 1), ReminderKinds.Retainers)[0]?.Share);
        Assert.Equal(InfoHeights.Row + (4 * InfoHeights.Reminder), InfoHeights.Plan(Rows(seen)).Total);
    }

    [Fact]
    [Trait("Spec", "R-2111")]
    public void What_is_not_known_yet_is_said_but_not_a_squadron_that_may_not_exist()
    {
        Assert.Equal(["Servants", "Carte au trésor"], Lines(RemindersSeen.Empty).Select(l => l?.Name));
        Assert.All(Lines(RemindersSeen.Empty), l => Assert.Equal(("Pas encore connu", false, null), (l?.State, l?.Ready, l?.Share)));
        Assert.Empty(Rows(RemindersSeen.Empty, ReminderKinds.Squadron));
    }

    [Fact]
    [Trait("Spec", "R-2112")]
    public void Each_one_can_be_hidden_and_the_section_folded()
    {
        var seen = new RemindersSeen([new("Ana", 0)], 0, 1);
        Assert.Equal(Enum.GetValues<ReminderKinds>().Where(k => k != ReminderKinds.None), Reminders.All.Order());
        Assert.All(Reminders.All, k => Assert.Equal(2, Rows(seen, k).Count));
        Assert.Empty(Rows(seen, ReminderKinds.None));
        Assert.Equal("+ Rappels (3 à faire)", Assert.Single(Rows(seen, folded: true)).Label);
        Assert.False(Enum.TryParse<LogbookSections>(Reminders.Key, out _));
    }

    [Fact]
    [Trait("Spec", "R-2111")]
    public void The_last_dates_are_kept_when_the_game_says_nothing()
    {
        var seen = RemindersSeen.Empty.With([new("Ana", 5)], 7, 9);
        Assert.Same(seen, seen.With([], 7, 0));
        Assert.Same(seen, seen.With([new("Ana", 5)], 7, 9));
        Assert.Equal(0, seen.With([], 0, 0).Squadron); // back, and seen by the player
        Assert.Null(RemindersSeen.Empty.With([], 0, 0).Squadron);
        Assert.Equal(6, Assert.Single(seen.With([new("Ana", 6)], 7, 9).Retainers).Ends);
    }

    [Fact]
    [Trait("Spec", "R-2111")]
    public void They_are_saved()
    {
        var seen = RemindersSeen.Empty.With([new("Ana", 5) { Job = 16, Task = 3 }, new("Bo", 0)], 7, 9, 2);
        var back = RemindersSeen.TryRead(seen.Serialize());
        Assert.Equal(seen.Retainers, back?.Retainers);
        Assert.Equal((7L, 9L), (back?.Squadron, back?.Map ?? 0));
        Assert.Equal(2u, back?.Company);
        Assert.Equal(2u, seen.With([], 7, 0).Company);
        Assert.Null(RemindersSeen.TryRead("not json"));
        Assert.Empty(RemindersSeen.TryRead("{}")!.Retainers);
    }
}

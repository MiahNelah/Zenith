using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>Spec F220: one window for the loot and for the zone.</summary>
public sealed class F220Tests
{
    private static LootItem Item(uint id, RowStatus status) => new(id, $"Item {id}", 0, false, new QuestState(status, string.Empty, new WishLink(string.Empty, 0, null)));

    private static readonly LootSection Loot = new("Loot", true, [Item(1, RowStatus.Owned), Item(2, RowStatus.Missing)]);
    private static readonly LogbookGroup Fish = new(LogbookSections.Fish, (1, 4), [new LogbookSpot("carp", 0, null)]);

    [Fact]
    [Trait("Spec", "R-2100")]
    public void The_loot_comes_before_the_zone_and_both_are_counted()
    {
        var icons = DutyLoots.Rows([Loot], false, new HashSet<string>(), 9, Language.French);
        Assert.Equal(["- Loot (1 / 2)", "- Pêche (1 / 4)"], LogbookInfo.Page(icons, [Fish], LogbookSections.None, Language.French).Where(r => r.IsHeader).Select(r => r.Label));
        Assert.Equal("2 / 6", LogbookInfo.Overall([Loot], [Fish], Language.French)?.Value);
        Assert.Equal(icons, LogbookInfo.Page(icons, [], LogbookSections.None, Language.French)); // nothing says that the zone is done
        Assert.Single(LogbookInfo.Page([], [], LogbookSections.None, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-2100")]
    public void A_section_of_loot_closes_too()
    {
        var key = DutyLoots.Rows([Loot], false, new HashSet<string>(), 9, Language.French)[0].Fold!;
        Assert.Equal("+ Loot (1 / 2)", Assert.Single(DutyLoots.Rows([Loot], false, new HashSet<string> { key }, 9, Language.French)).Label);
        Assert.False(Enum.TryParse<LogbookSections>(key, out _));
    }

    [Fact]
    [Trait("Spec", "R-2100")]
    public void A_line_of_icons_has_its_height()
        => Assert.Equal(InfoHeights.Row + InfoHeights.Slots, InfoHeights.Plan(DutyLoots.Rows([Loot], false, new HashSet<string>(), 9, Language.French)).Total);

    private static long? HiddenAt(int seconds, Func<long, bool> used, long step = 100)
    {
        var timer = new IdleTimer();
        for (var now = 0L; now <= 60_000; now += step)
        {
            if (timer.Next(used(now), now, seconds))
            {
                return now;
            }
        }

        return null;
    }

    [Fact]
    [Trait("Spec", "R-2101")]
    public void It_is_hidden_once_left_alone()
    {
        Assert.Equal(10_000, HiddenAt(10, _ => false));
        Assert.Equal(15_000, HiddenAt(10, now => now <= 5_000)); // the mouse starts it again
        Assert.Null(HiddenAt(10, _ => true));
        Assert.Null(HiddenAt(0, _ => false));
        Assert.Null(HiddenAt(-5, _ => false));
    }

    [Fact]
    [Trait("Spec", "R-2101")]
    public void The_time_when_the_game_hides_it_does_not_count()
    {
        var timer = new IdleTimer();
        Assert.False(timer.Next(false, 0, 5));
        Assert.False(timer.Next(false, 600_000, 5));
    }
}

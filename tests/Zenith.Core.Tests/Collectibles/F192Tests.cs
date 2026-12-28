using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F192")]
public sealed class F192Tests
{
    private static LootItem Loot(uint id, RowStatus? status) => new(id, $"i{id}", 1, false, status is { } known ? new QuestState(known, string.Empty, new WishLink("Mount", 0, null)) : null);

    private static EventRow Run(uint id, int year) => new(id, "Fête des étoiles", GameEvents.Seasonal, 1, new EventPeriod(id, $"Starlight Celebration ({year})", new DateOnly(year, 12, 16), new DateOnly(year, 12, 31)));

    private static readonly EventLine Line = new(10, "Fête des étoiles", GameEvents.Seasonal, 1, [Run(12, 2026), Run(11, 2025), Run(10, 2024)]);

    private static readonly Dictionary<uint, FestivalQuests> Festivals = new()
    {
        [10] = new FestivalQuests(null, 0, [new NpcQuest(1, "a", 1)]) { Pictures = [100] },
        [11] = new FestivalQuests(null, 0, [new NpcQuest(2, "b", 1), new NpcQuest(3, "c", 1)]) { Pictures = [101, 102] },
    };

    /// <summary>What the other runs give; one of them is obtained.</summary>
    private const int Old = 1;

    private static EventCard Card(DateOnly today, (int, int)? edition, bool masked = false, params LootItem[] loot)
        => EventCards.Card(Line, today, masked, Festivals, runs => runs.Count == 1 ? edition : edition is { } own ? (own.Item1 + 1, own.Item2 + Old) : null, q => q == 2 ? RowStatus.Owned : RowStatus.Missing, loot, Language.French);

    [Theory]
    [Trait("Spec", "R-1820")]
    [InlineData(2025, 12, 20, 11u)] // held
    [InlineData(2025, 6, 1, 11u)] // the next one, not the farthest
    [InlineData(2027, 6, 1, 12u)] // all over
    public void The_run_that_matters(int year, int month, int day, uint run) => Assert.Equal(run, EventCards.RunOf(Line, new DateOnly(year, month, day)).Id);

    [Fact]
    [Trait("Spec", "R-1820")]
    public void What_a_card_tells()
    {
        var card = Card(new DateOnly(2025, 12, 20), (2, 5), false, Loot(1, RowStatus.Owned), Loot(2, null), Loot(3, RowStatus.Missing), Loot(3, RowStatus.Missing));
        Assert.Equal(["Édition 2025", "Toutes les éditions", "Quêtes"], card.Counts.Select(c => c.Label));
        Assert.Equal([(2, 5), (3, 6), (1, 2)], card.Counts.Select(c => (c.Owned, c.Total)));
        Assert.Equal([3u, 2u, 1u], card.Loot.Select(l => l.Id));
        Assert.Equal((Text.EventNow, 102u, 2), (card.State, card.Image, card.More));
    }

    [Fact]
    [Trait("Spec", "R-1820")]
    [Trait("Category", "Adversarial")]
    public void A_run_without_picture_takes_the_last_known_one_and_a_hidden_event_tells_nothing()
    {
        Assert.Equal(102u, Card(new DateOnly(2026, 12, 20), null).Image);
        var hidden = Card(new DateOnly(2025, 12, 20), (2, 5), true, Loot(1, RowStatus.Missing));
        Assert.True(hidden is { Masked: true, Image: 0, Loot.Count: 0, More: 0 });
        Assert.DoesNotContain("étoiles", hidden.Title, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Spec", "R-1821")]
    public void The_filters()
    {
        var (held, over) = (new DateOnly(2025, 12, 20), new DateOnly(2027, 6, 1));
        IReadOnlyList<EventCard> all = [Card(held, null), Card(held, (1, 2)), Card(held, (2, 2)), Card(over, (1, 2)), Card(over, (2, 2)), Card(new DateOnly(2025, 6, 1), (1, 2))];
        int[] Kept(EventFilter filter) => [.. EventCards.Filter(all, filter).Select(c => all.ToList().FindIndex(o => ReferenceEquals(o, c)))];
        Assert.Equal([0, 1, 2, 3, 4, 5], Kept(EventFilter.All));
        Assert.Equal([0, 1, 2], Kept(EventFilter.Ongoing));
        Assert.Equal([1], Kept(EventFilter.ToDo)); // neither what is over nor what is to come
        Assert.Equal([2, 4], Kept(EventFilter.Finished));
    }

    [Fact]
    [Trait("Spec", "R-1822")]
    public void What_was_missed()
    {
        var today = new DateOnly(2026, 6, 1);
        var over = new SetSource("Event", "The Rising (2024)") { Event = 1, LastDay = new DateOnly(2024, 9, 1) };
        var coming = new SetSource("Event", "The Rising (2026)") { Event = 2, LastDay = new DateOnly(2026, 9, 1) };
        Assert.True(EventCards.Missed([over], today));
        Assert.True(EventCards.Missed([over, new SetSource(SourceCategories.Premium, "x")], today));
        Assert.False(EventCards.Missed([over, coming], today));
        Assert.False(EventCards.Missed([over, new SetSource("Trial", "x")], today));
    }

    [Fact]
    [Trait("Spec", "R-1822")]
    [Trait("Category", "Adversarial")]
    public void An_end_that_is_not_known_is_not_missed_and_the_missed_ones_come_after()
    {
        Assert.False(EventCards.Missed([], new DateOnly(2026, 6, 1)));
        Assert.False(EventCards.Missed([new SetSource("Event", "x") { Event = 1 }], new DateOnly(2026, 6, 1)));
        var card = Card(new DateOnly(2025, 12, 20), (1, 4), false, Loot(1, RowStatus.Owned), Loot(2, null), Loot(3, RowStatus.Missing) with { Missed = true }, Loot(4, RowStatus.Missing));
        Assert.Equal([4u, 3u, 2u, 1u], card.Loot.Select(l => l.Id));
    }

    [Fact]
    [Trait("Spec", "R-1823")]
    public void A_card_is_as_high_as_what_it_shows()
    {
        const float Highest = 180f;
        static float HeightOf(EventCard c) => EventCards.HeightOf(c.Counts.Count, c.Loot.Count, c.More > 0, Highest);
        var empty = Card(new DateOnly(2026, 12, 20), null);
        var full = Card(new DateOnly(2025, 12, 20), (2, 60), false, [.. Enumerable.Range(1, 60).Select(i => Loot((uint)i, RowStatus.Missing))]);
        Assert.Empty(empty.Counts);
        Assert.Equal(EventCards.BarsTop + EventCards.Foot, HeightOf(empty));
        Assert.Equal(Highest, HeightOf(full));
        var plan = EventCards.Plan([HeightOf(empty), HeightOf(full), HeightOf(empty)], 6f);
        Assert.Equal([0f, 91f, 277f], plan.Tops);
        Assert.Equal(362f, plan.Total);
        Assert.Equal((0, 0), InfoHeights.Window(EventCards.Plan([], 6f), 0f, 600f));
    }

    [Fact]
    [Trait("Spec", "R-1823")]
    public void A_run_without_an_end_has_no_dates_unless_it_is_to_come()
    {
        var endless = new EventRow(1, "x", GameEvents.Collaboration, 1, new EventPeriod(0, "GARO (2022)", new DateOnly(2022, 4, 11), null));
        var line = new EventLine(1, "x", GameEvents.Collaboration, 1, [endless]);
        EventCard On(DateOnly day) => EventCards.Card(line, day, false, Festivals, _ => null, _ => null, [], Language.French);
        Assert.True(On(new DateOnly(2025, 1, 1)) is { Dated: false, State: Text.EventLasting });
        Assert.True(On(new DateOnly(2022, 1, 1)) is { Dated: true, State: Text.EventComing });
        Assert.True(Card(new DateOnly(2027, 1, 5), null).Dated);
    }
}

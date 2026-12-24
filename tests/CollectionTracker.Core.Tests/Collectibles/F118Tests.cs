using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F118")]
public sealed class F118Tests
{
    private static readonly TrackingState Hero = new(new HashSet<uint> { 1 }, 5, 5);

    private static QuestState State(RowStatus status) => new(status, "x", new WishLink("Mount", 0, "x"));

    private static NpcCatalog Build(params NpcRow[] people) => Npcs.Build(people, Language.French);

    private static string PrizesOf(NpcCatalog c, uint id) => c.Facets.Single(f => f.Id == Npcs.PrizesFacet).Of(id)[0];

    [Theory]
    [Trait("Spec", "R-1128")]
    [Trait("Category", "Adversarial")]
    [InlineData(0u, TrackingRule.None)] // a whistle, a roll, a card, a fish
    [InlineData(38u, TrackingRule.White)] // worn
    public void White_says_something_of_gear_alone(uint jobs, TrackingRule expected)
        => Assert.Equal(expected, TrackingRules.Why(TrackingRule.White, new TrackedSubject(TrackingRules.ColourOf(new ItemProperties(default, 1) { Jobs = jobs }), null, null), Hero));

    [Property]
    [Trait("Spec", "R-1128")]
    [Trait("Category", "Adversarial")]
    public bool No_colour_rule_ever_touches_what_is_not_worn(byte rarity)
        => TrackingRules.All.Aggregate((a, b) => a | b) is var every
           && TrackingRules.Why(every, new TrackedSubject(TrackingRules.ColourOf(new ItemProperties(default, rarity)), null, null), Hero) == TrackingRule.None;

    [Fact]
    [Trait("Spec", "R-1200")]
    public void Who_keeps_a_game_has_the_mark()
    {
        var c = Build(new NpcRow(1, "Lizbeth") { Prizes = true }, new NpcRow(2, "Autre"));
        Assert.Equal((ItemFilters.Yes, ItemFilters.No), (PrizesOf(c, 1), PrizesOf(c, 2)));
        Assert.Contains(Npcs.PrizesFacet, Npcs.Columns);
    }

    [Fact]
    [Trait("Spec", "R-1200")]
    [Trait("Category", "Adversarial")]
    public void One_number_of_a_person_is_enough()
    {
        var body = new NpcBody(true, 0, "1 1 1", "x");
        var c = Build(new NpcRow(1, "Lizbeth") { Body = body }, new NpcRow(2, "Lizbeth") { Body = body, Prizes = true });
        Assert.Equal(ItemFilters.Yes, PrizesOf(c, Assert.Single(c.Rows).Id));
    }

    [Theory]
    [Trait("Spec", "R-1201")]
    [InlineData(0, 3, RowStatus.Missing)]
    [InlineData(1, 3, RowStatus.Available)]
    [InlineData(3, 3, RowStatus.Owned)]
    public void The_state_of_a_coffer(int owned, int total, RowStatus expected) => Assert.Equal(expected, CraftRecipes.StatusOf((owned, total)));

    [Fact]
    [Trait("Spec", "R-1201")]
    [Trait("Category", "Adversarial")]
    public void What_is_not_followed_does_not_count()
    {
        Assert.Equal((1, 2), CraftRecipes.Opened([State(RowStatus.Owned), null, State(RowStatus.Unknown), State(RowStatus.Missing)]));
        Assert.Null(CraftRecipes.Opened([null, State(RowStatus.Unknown)]));
        Assert.Null(CraftRecipes.Opened([]));
    }

    [Property]
    [Trait("Spec", "R-1201")]
    [Trait("Category", "Adversarial")]
    public bool Obtained_only_when_everything_followed_is(byte[] seeds)
    {
        var states = (seeds ?? []).Select(s => (RowStatus)(s % 4)).ToList();
        var opened = CraftRecipes.Opened(states.Select(State));
        var known = states.Where(s => s != RowStatus.Unknown).ToList();
        return opened is { } o ? (CraftRecipes.StatusOf(o) == RowStatus.Owned) == known.TrueForAll(s => s == RowStatus.Owned) : known.Count == 0;
    }
}

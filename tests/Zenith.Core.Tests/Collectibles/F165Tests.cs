using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F165")]
public sealed class F165Tests
{
    private static readonly string[] Ranks = ["Neutre", "Reconnu", "Ami", "Estimé", "Respecté", "Émérite", "Assermenté", "Allié"];
    private static readonly int[] Needs = [150, 360, 510, 720, 990, 1320, 1730, 0];

    private static StandingRow Tribe(uint id, int last, params StandingQuest[] quests)
        => new(id, $"Tribu {id}", 61900 + id, (int)id - 1, [.. Enumerable.Range(1, last).Select(r => new StandingRank(r, Ranks[r - 1], Needs[r - 1]))])
        {
            Quests = quests, Currency = (21076, "Amalj'ok d'acier", 65016), Place = new QuestPlace(null, "Thanalan méridional", 1, 0, 1, 146, 23),
        };

    private static readonly StandingRow Amaljaa = Tribe(1, 4);

    private static readonly StandingRow Vanu = Tribe(6, 8, new(new NpcQuest(30, "Balayer", 50), 1, true), new(new NpcQuest(12, "Le signe de l'amitié", 50), 2, false), new(new NpcQuest(11, "À plumes", 50), 0, false), new(new NpcQuest(31, "Chasser", 50), 1, true));

    private static readonly StandingCatalog Catalog = Standings.Build([Amaljaa, Vanu]);

    [Fact]
    [Trait("Spec", "R-1550")]
    public void The_tab_works_as_the_other_ranks()
    {
        Assert.Contains(nameof(CollectibleKind.Tribe), Sections.DefaultOrder);
        Assert.True(Standings.IsRanked(CollectibleKind.Tribe));
        Assert.Equal(StateFilters.For(CollectibleKind.Delivery, false, false), StateFilters.For(CollectibleKind.Tribe, false, false));
        Assert.Equal(RowCells.Of(CollectibleKind.Delivery), RowCells.Of(CollectibleKind.Tribe));
        Assert.Equal(new NameKey(NameKeys.Tribe, 6), NameKeys.Of(new InfoTarget(InfoKind.Standing, 6, CollectibleKind.Tribe)));
    }

    [Theory]
    [Trait("Spec", "R-1550")]
    [Trait("Category", "Adversarial")]
    [InlineData(4)]
    [InlineData(8)] // the first tribes once their last story is told
    public void Each_tribe_has_its_own_last_rank(int rank)
    {
        var (done, begun) = Standings.States(Catalog, new Dictionary<int, Standing> { [0] = new(rank, 0), [5] = new(4, 100) });
        Assert.Equal([1u], done);
        Assert.Equal([6u], begun);
        Assert.Equal("4 / 4", Standings.Note(Amaljaa, new Standing(rank, 0)));
    }

    [Fact]
    [Trait("Spec", "R-1550")]
    [Trait("Category", "Adversarial")]
    public void The_last_rank_asks_for_nothing_more()
    {
        Assert.Null(Standings.Next(Amaljaa, new Standing(4, 300))); // though the sheet has a number for it
        Assert.Equal((300, 720), Standings.Next(Vanu, new Standing(4, 300)));
    }

    [Fact]
    [Trait("Spec", "R-1551")]
    public void The_top_names_the_rank_and_the_currency()
    {
        var rows = Standings.Fixed(Vanu, new Standing(2, 60), _ => null, Language.French);
        Assert.Equal(["Reconnu (2 / 8)", "60 / 360", "Amalj'ok d'acier", "Thanalan méridional"], rows.Select(r => r.Value));
        Assert.Equal((21076u, new InfoTarget(InfoKind.Item, 21076)), (rows[2].ItemId, rows[2].Inside));
        Assert.DoesNotContain(rows, r => r.Label == Loc.Get(Language.French, Text.StandingWeekly));
    }

    [Fact]
    [Trait("Spec", "R-1551")]
    [Trait("Category", "Adversarial")]
    public void No_currency_no_line()
        => Assert.DoesNotContain(Standings.Fixed(Vanu with { Currency = null }, null, _ => null, Language.French), r => r.ItemId != 0 || r.Inside is not null);

    [Fact]
    [Trait("Spec", "R-1552")]
    public void The_story_first_then_the_daily_quests()
    {
        var rows = Standings.Quests(Vanu, _ => null, Language.French);
        Assert.Equal([11u, 12u, 30u, 31u], rows.Where(r => !r.IsHeader).Select(r => r.Quest));
        Assert.Equal([string.Empty, "2 - Reconnu", "1 - Neutre", "1 - Neutre"], rows.Where(r => !r.IsHeader).Select(r => r.Cells![1].Text));
        Assert.Equal(["Tribu 6", "Quêtes", "Quêtes quotidiennes"], rows.Where(r => r.IsHeader).Select(r => r.Label));
    }

    [Fact]
    [Trait("Spec", "R-1552")]
    public void The_daily_quests_have_no_state()
        => Assert.Equal([RowStatus.Owned, RowStatus.Owned, null, null], Standings.Quests(Vanu, _ => new QuestState(RowStatus.Owned, "Terminée", new WishLink("Quest", 0, null)), Language.French).Where(r => !r.IsHeader).Select(r => r.State?.Status));

    [Fact]
    [Trait("Spec", "R-1552")]
    [Trait("Category", "Adversarial")]
    public void A_quest_is_told_once_and_none_leaves_no_title()
    {
        var twice = Vanu with { Quests = [Vanu.Quests[0], Vanu.Quests[0]] };
        Assert.Equal(["Tribu 6", "Quêtes quotidiennes"], Standings.Quests(twice, _ => null, Language.French).Where(r => r.IsHeader).Select(r => r.Label));
        Assert.Single(Standings.Quests(twice, _ => null, Language.French), r => !r.IsHeader);
        Assert.Single(Standings.Quests(Amaljaa, _ => null, Language.French)); // its name alone
    }

    [Fact]
    [Trait("Spec", "R-1552")]
    [Trait("Category", "Adversarial")]
    public void A_rank_the_tribe_does_not_have_is_a_number()
        => Assert.Equal("7", Standings.Quests(Amaljaa with { Quests = [new(new NpcQuest(1, "X", 1), 7, false)] }, _ => null, Language.French)[^1].Cells![1].Text);

    [Property]
    [Trait("Spec", "I-1540")]
    [Trait("Category", "Adversarial")]
    public bool What_is_left_is_within_what_is_asked(int rank, int points)
        => Standings.Next(Vanu, new Standing(rank, points)) is not { } next || (next.Points >= 0 && next.Points <= next.Required && rank is > 0 and < 8);
}

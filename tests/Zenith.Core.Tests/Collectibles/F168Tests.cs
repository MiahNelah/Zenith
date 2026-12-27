using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F168")]
public sealed class F168Tests
{
    private static readonly StandingRow Row = new(6, "Vanu Vanu", 1, 5, [new(1, "Neutre", 150), new(2, "Reconnu", 360), new(3, "Ami", 0)]);

    private static LootItem? Item(uint id) => id is 0 or 99 ? null : new LootItem(id, $"i{id}", id, false, null);

    private static Shelf Shop(params uint[] items) => new("Pièces", [.. items.Select(i => new Good(Item(i)!, new Origin(OriginKind.Exchange, $"{i}x") { Paid = [new PriceTag(7, "Os", 1, "3")] }))]);

    private static List<QuestInfoRow> Lines(IReadOnlyList<QuestInfoRow> rows) => [.. rows.Where(r => !r.IsHeader)];

    private static StandingRequest Asked(int rank, uint item, int low = 94, int high = 140) => new(rank, item, RequestKind.Craft, new(10, 20), new(100, 100), [(33913, new(low, high)), (99, new(1, 2))]);

    [Fact]
    [Trait("Spec", "R-1580")]
    public void Each_article_has_its_condition_and_its_price()
    {
        var row = Row with { Goods = [new(100, 1, 2, null), new(100, 2, 0, new NpcQuest(50, "Autre quête", 60)), new(100, 3, 0, null)] };
        var lines = Lines(Standings.Goods(row, _ => Shop(1, 2, 3), _ => false, Language.French));
        Assert.Equal(["2 - Reconnu", "Autre quête", ""], lines.Select(l => l.Cells![1].Text));
        Assert.All(lines, l => Assert.Equal("3", Assert.Single(l.Cells![2].Tags).Count));
        Assert.Equal(new InfoTarget(InfoKind.Item, 1), lines[0].Inside);
    }

    [Fact]
    [Trait("Spec", "R-1580")]
    [Trait("Category", "Adversarial")]
    public void A_hidden_quest_is_not_told()
    {
        var row = Row with { Goods = [new(100, 1, 0, new NpcQuest(50, "Secret", 60)), new(100, 2, 1, null)] };
        Assert.DoesNotContain(Lines(Standings.Goods(row, _ => Shop(1, 2), q => q == 50, Language.French)), l => l.Cells!.Any(c => c.Text == "Secret"));
    }

    [Fact]
    [Trait("Spec", "R-1580")]
    [Trait("Category", "Adversarial")]
    public void A_rank_past_the_last_one_is_the_last_and_an_empty_shop_is_not_shown()
    {
        var row = Row with { Goods = [new(100, 1, 9, null), new(200, 2, 1, null)] };
        var rows = Standings.Goods(row, s => s == 100 ? Shop(1) : new Shelf("Vide", []), _ => false, Language.French);
        Assert.Equal("3 - Ami", Assert.Single(Lines(rows)).Cells![1].Text);
        Assert.DoesNotContain(rows, r => r.Label == "Vide");
    }

    [Fact]
    [Trait("Spec", "R-1581")]
    [Trait("Category", "Adversarial")]
    public void A_quest_tells_each_reward_once()
    {
        var gain = new QuestGain(QuestGainKind.Item, 7, "Os", 1, 0);
        var row = Row with { Quests = [new(new NpcQuest(1, "Q", 50), 1, true) { Reputation = 50, Gains = [gain, gain, new QuestGain(QuestGainKind.Emote, 120, "Danse", 2)] }] };
        var cells = Assert.Single(Lines(Standings.Quests(row, _ => null, Language.French))).Cells!;
        Assert.Equal("+50", cells[2].Text);
        Assert.Equal([(7u, ""), (0u, "")], cells[3].Tags.Select(t => (t.Item, t.Count))); // a count that varies is not told; an emote is no item
    }

    [Fact]
    [Trait("Spec", "R-1582")]
    public void Requests_go_rank_by_rank()
    {
        var rows = Standings.Requests(Row with { Requests = [Asked(2, 5), Asked(1, 4), Asked(2, 5)] }, Item, Language.French);
        Assert.Equal(["Vanu Vanu", "Rang 1", "Rang 2"], rows.Where(r => r.IsHeader).Select(r => r.Label));
        var line = Lines(rows)[0];
        Assert.Equal(["i4", "Fabrication", "10-20"], line.Cells!.Take(3).Select(c => c.Text));
        Assert.Equal(["94-140", "100"], line.Cells![3].Tags.Select(t => t.Count)); // the unknown currency is left out
        Assert.Equal(2, Lines(rows).Count);
    }

    [Fact]
    [Trait("Spec", "R-1582")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_item_or_rank_is_not_asked_for()
        => Assert.Empty(Lines(Standings.Requests(Row with { Requests = [Asked(1, 99), Asked(0, 4)] }, Item, Language.French)));

    [Fact]
    [Trait("Spec", "R-1583")]
    [Trait("Category", "Adversarial")]
    public void A_crystal_leads_to_its_job_and_nothing_else_does()
    {
        var jobs = Jobs.Build([new(1, "Gladiateur", 1, JobRole.Tank, 100), new(19, "Paladin", 1, JobRole.Tank, 100, 1) { Crystal = (4542, "Cristal", 1) }], new Dictionary<int, int>(), Language.French);
        Assert.Equal(new InfoTarget(InfoKind.Job, 19, CollectibleKind.Job), Assert.Single(Jobs.OfCrystal(jobs, 4542, Language.French)).Inside);
        Assert.Empty(Jobs.OfCrystal(jobs, 0, Language.French)); // a class has no crystal
        Assert.Empty(Jobs.OfCrystal(jobs, 4543, Language.French));
    }

    [Property]
    [Trait("Spec", "R-1582")]
    [Trait("Category", "Adversarial")]
    public bool No_reward_is_told_without_a_count(int low, int high)
        => Lines(Standings.Requests(Row with { Requests = [Asked(1, 4, low, high)] }, Item, Language.French)).Single().Cells![^1].Tags.All(t => t.Count.Length > 0)
           && Lines(Standings.Requests(Row with { Requests = [Asked(1, 4, low, high)] }, Item, Language.French)).Single().Cells![^1].Tags.Any(t => t.Item == 33913) == (high > 0);
}

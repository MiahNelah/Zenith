using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F166")]
public sealed class F166Tests
{
    private static readonly Dictionary<int, int> Experience = new() { [30] = 1000, [49] = 5000, [99] = 9000 };

    private static readonly JobRow Gladiator = new(1, "Gladiateur", 62101, JobRole.Tank, 100) { Unlock = new NpcQuest(10, "La voie du gladiateur", 1) };

    private static readonly JobRow Paladin = new(19, "Paladin", 62119, JobRole.Tank, 100, 1)
    {
        ByQuest = true,
        Unlock = new NpcQuest(66591, "Le serment", 30),
        Crystal = (4542, "Âme de paladin", 26000),
        Quests = [new(3, "Plus tard", 50), new(66591, "Le serment", 30), new(3, "Plus tard", 50)],
        People = [(1000, "Jenlyns", new QuestPlace(null, "Ul'dah", 1, 0, 1, 10, 10))],
        Outfits = [500, 501, 500],
        Actions =
        [
            new("Éclat", 3, 58, JobActionKind.Own, 30, 77), new("Lame rapide", 1, 1, JobActionKind.Own, 9), new("Rempart", 2, 8, JobActionKind.Role, 7531), new("Maîtrise", 4, 1, JobActionKind.Trait), new(" ", 4, 1, JobActionKind.Trait),
        ],
    };

    private static readonly JobRow Miner = new(16, "Mineur", 62116, JobRole.Gatherer, 100);
    private static readonly JobRow Blue = new(36, "Mage bleu", 62136, JobRole.Caster, 80) { ByQuest = true, Limited = true };

    private static readonly JobCatalog Catalog = Jobs.Build([Gladiator, Paladin, Miner, Blue], Experience, Language.French);

    private static Dictionary<uint, JobLevel> Read(int level, bool quest) => new() { [1] = new(level, 100, false), [19] = new(level, 100, quest), [16] = new(0, 0, false), [36] = new(0, 0, false) };

    [Fact]
    [Trait("Spec", "R-1560")]
    public void The_tab_is_followed_with_three_states()
    {
        Assert.Contains(nameof(CollectibleKind.Job), Sections.DefaultOrder);
        Assert.False(Sections.IsInformation(nameof(CollectibleKind.Job)));
        Assert.Equal(StateFilters.For(CollectibleKind.Delivery, false, false), StateFilters.For(CollectibleKind.Job, false, false));
        Assert.Equal(new NameKey(NameKeys.Job, 19), NameKeys.Of(new InfoTarget(InfoKind.Job, 19, CollectibleKind.Job)));
        Assert.Equal([1u, 19u, 16u, 36u], Catalog.Rows.Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "R-1561")]
    public void The_note_has_the_level_and_the_experience()
    {
        Assert.Equal("49 / 100 · 100 / 5000", Jobs.Note(Paladin, new JobLevel(49, 100, true), Experience));
        Assert.Equal("100 / 100", Jobs.Note(Paladin, new JobLevel(100, 100, true), Experience));
        Assert.Null(Jobs.Note(Paladin, null, Experience));
    }

    [Fact]
    [Trait("Spec", "R-1562")]
    [Trait("Category", "Adversarial")]
    public void A_job_does_not_have_the_level_of_its_class_before_its_quest()
    {
        var (done, begun) = Jobs.States(Catalog, Read(100, false));
        Assert.Equal([1u], done);
        Assert.Empty(begun);
        Assert.Equal("0 / 100", Jobs.Note(Paladin, new JobLevel(100, 5, false), Experience));
    }

    [Fact]
    [Trait("Spec", "R-1562")]
    [Trait("Category", "Adversarial")]
    public void A_limited_job_ends_at_its_own_level()
        => Assert.Equal([36u], Jobs.States(Catalog, new Dictionary<uint, JobLevel> { [36] = new(80, 0, true) }).Done);

    [Fact]
    [Trait("Spec", "R-1562")]
    [Trait("Category", "Adversarial")]
    public void Nothing_is_read_before_the_levels()
    {
        Assert.False(Jobs.IsRead(new Dictionary<uint, JobLevel>()));
        Assert.False(Jobs.IsRead(Read(0, true)));
        Assert.True(Jobs.IsRead(Read(1, false)));
    }

    [Theory]
    [Trait("Spec", "R-1563")]
    [Trait("Category", "Adversarial")]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_class_counts_until_its_job_is_unlocked(bool quest, bool counts)
    {
        Assert.Equal(counts, Jobs.Counts(Catalog, 1, Read(40, quest)));
        Assert.True(Jobs.Counts(Catalog, 19, Read(40, quest)));
        Assert.True(Jobs.Counts(Catalog, 16, Read(40, quest))); // without job
    }

    [Fact]
    [Trait("Spec", "R-1563")]
    [Trait("Category", "Adversarial")]
    public void Any_of_two_jobs_is_enough()
    {
        var arcanist = Jobs.Build([new(26, "Arcaniste", 1, JobRole.Caster, 100), new(27, "Invocateur", 1, JobRole.Caster, 100, 26) { ByQuest = true }, new(28, "Érudit", 1, JobRole.Healer, 100, 26) { ByQuest = true }], Experience, Language.French);
        Assert.False(Jobs.Counts(arcanist, 26, new Dictionary<uint, JobLevel> { [26] = new(50, 0, false), [27] = new(50, 0, false), [28] = new(50, 0, true) }));
    }

    [Fact]
    [Trait("Spec", "R-1564")]
    public void The_sheet_links_both_ways()
    {
        Assert.Equal(new InfoTarget(InfoKind.Job, 1, CollectibleKind.Job), Jobs.Rows(Paladin, Catalog, _ => null, Language.French).First(r => r.Inside is not null).Inside);
        Assert.Contains(Jobs.Rows(Gladiator, Catalog, _ => null, Language.French), r => r.Inside == new InfoTarget(InfoKind.Job, 19, CollectibleKind.Job));
        Assert.Contains(Jobs.Rows(Paladin, Catalog, _ => null, Language.French), r => r.Inside == new InfoTarget(InfoKind.Merchant, 1000));
        var top = Jobs.Fixed(Paladin, null, Experience, _ => null, Language.French);
        Assert.Equal(["Tank", "Le serment", "Âme de paladin"], top.Select(r => r.Value)); // no level without a character
        Assert.Contains("restreint", Jobs.Fixed(Blue, null, Experience, _ => null, Language.French)[0].Value, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Spec", "R-1565")]
    [Trait("Category", "Adversarial")]
    public void Quests_are_told_once_by_level()
    {
        Assert.Equal([66591u, 3u], Jobs.Quests(Paladin, _ => null, Language.French).Where(r => r.Quest != 0).Select(r => r.Quest));
        Assert.All(Jobs.Quests(Miner, _ => null, Language.French), r => Assert.True(r.IsHeader));
    }

    [Fact]
    [Trait("Spec", "R-1566")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_outfit_is_left_out()
        => Assert.Equal(["500"], Jobs.OutfitRows(Paladin, id => id == 501 ? null : new QuestInfoRow(string.Empty, $"{id}")).Where(r => !r.IsHeader).Select(r => r.Value));

    [Fact]
    [Trait("Spec", "R-1567")]
    public void Actions_are_by_part_then_by_level()
    {
        var rows = Jobs.Actions(Paladin, new JobLevel(60, 0, true), _ => false, Language.French).Where(r => !r.IsHeader).ToList();
        Assert.Equal(["Lame rapide", "Éclat", "Rempart", "Maîtrise"], rows.Select(r => r.Value));
        Assert.Equal([RowStatus.Owned, null, RowStatus.Owned, RowStatus.Owned], rows.Select(r => r.Tint)); // the quest of the second is not done
    }

    [Fact]
    [Trait("Spec", "R-1567")]
    [Trait("Category", "Adversarial")]
    public void A_locked_job_has_none_of_its_actions()
        => Assert.All(Jobs.Actions(Paladin, new JobLevel(60, 0, false), _ => true, Language.French), r => Assert.Null(r.Tint));

    [Property]
    [Trait("Spec", "I-1560")]
    [Trait("Category", "Adversarial")]
    public bool One_state_and_never_a_class_with_its_job(int level, int experience, bool quest)
    {
        var read = new Dictionary<uint, JobLevel> { [1] = new(level, experience, false), [19] = new(level, experience, quest) };
        var (done, begun) = Jobs.States(Catalog, read);
        var both = Jobs.Counts(Catalog, 1, read) && (done.Contains(19) || begun.Contains(19));
        return !done.Overlaps(begun) && !both && Jobs.Next(Paladin, read[19], Experience) is null or { Points: >= 0 };
    }
}

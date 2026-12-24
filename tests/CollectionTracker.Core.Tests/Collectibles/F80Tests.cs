using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F80")]
public sealed class F80Tests
{
    /// <summary>A row, then its second column.</summary>
    internal static IEnumerable<QuestInfoRow> Both(QuestInfoRow row) => row.Beside is { } beside ? [row, beside] : [row];

    private static IReadOnlyList<QuestInfoRow> Recipe(long durability, long quality)
        => RecipeInfo.Rows(new RecipeFacts(F63Data.Item(1), 1, "Forgeron", []) { Difficulty = 5, Durability = durability, Quality = quality }, null, Language.French);

    private static IReadOnlyList<QuestInfoRow> Leve(long experience, long gil) => [.. LeveInfo.Rows(new LeveFacts("x", 1, null) { Experience = experience, Gil = gil }, LevePage.Rewards, Language.French).Skip(1)];

    [Fact]
    [Trait("Spec", "R-820")]
    public void The_quality_faces_the_durability()
    {
        var row = Recipe(80, 2750).Single(r => r.Label == "Solidité");
        Assert.Equal(("80", "Qualité", "2 750"), (row.Value, row.Beside?.Label, row.Beside?.Value));
        Assert.DoesNotContain(Recipe(80, 2750), r => r.Label == "Qualité");
    }

    [Fact]
    [Trait("Spec", "R-820")]
    public void The_gil_faces_the_experience()
    {
        var row = Assert.Single(Leve(28820, 1377));
        Assert.Equal((QuestInfo.ExperienceIcon, "28 820", QuestInfo.GilIcon, "1 377"), (row.Icon, row.Value, row.Beside?.Icon ?? 0, row.Beside?.Value));
    }

    [Fact]
    [Trait("Spec", "R-820")]
    [Trait("Category", "Adversarial")]
    public void Alone_the_second_has_its_own_line()
    {
        Assert.Null(Recipe(0, 2750).Single(r => r.Label == "Qualité").Beside);
        Assert.Equal((QuestInfo.GilIcon, null), (Assert.Single(Leve(0, 5)).Icon, Leve(0, 5)[0].Beside));
        Assert.Null(Recipe(80, 0).Single(r => r.Label == "Solidité").Beside);
        Assert.Null(Assert.Single(Leve(5, 0)).Beside);
    }

    [Fact]
    [Trait("Spec", "R-825")]
    public void The_figures_of_a_part_are_compact()
        => Assert.All(WorkshopInfo.Rows(new VesselPart("Rang", 1, [("Exploration", 60)], "Capacité", 9, 2), Language.French), r => Assert.True(r.Compact));

    [Fact]
    [Trait("Spec", "R-821")]
    public void A_line_that_lost_a_rank_is_gone()
        => Assert.Equal([1u, 2u, 3u], MiscItems.GoneMateria([[(1, true), (2, true), (3, false)], [(4, false), (5, false)]]).Order());

    [Fact]
    [Trait("Spec", "R-821")]
    [Trait("Category", "Adversarial")]
    public void Empty_ranks_say_nothing() => Assert.Empty(MiscItems.GoneMateria([[], [(0, true), (4, false)], [(0, true)]]));

    [Property]
    [Trait("Spec", "R-821")]
    public bool A_whole_line_stays_or_goes(bool[][] lines)
    {
        var id = 0u;
        var all = lines.Select(l => (IReadOnlyList<(uint Id, bool Lost)>)[.. (l ?? []).Select(lost => (++id, lost))]).ToList();
        var gone = MiscItems.GoneMateria(all);
        return all.All(l => l.All(r => gone.Contains(r.Id) == l.Any(o => o.Lost)));
    }

    [Theory]
    [Trait("Spec", "R-822")]
    [InlineData(5730u, 55u, 60u, true)]
    [InlineData(5814u, 55u, 16u, true)]
    [InlineData(5820u, 55u, 16u, true)]
    public void Former_dyes_and_pigments_are_gone(uint id, uint type, uint group, bool gone) => Assert.Equal(gone, MiscItems.IsGoneDye(id, type, group));

    [Theory]
    [Trait("Spec", "R-822")]
    [Trait("Category", "Adversarial")]
    [InlineData(52254u, 55u, 15u)]
    [InlineData(5821u, 55u, 16u)]
    [InlineData(5813u, 55u, 15u)]
    [InlineData(9000u, 61u, 60u)]
    public void Current_dyes_and_other_types_stay(uint id, uint type, uint group) => Assert.False(MiscItems.IsGoneDye(id, type, group));

    [Fact]
    [Trait("Spec", "R-822")]
    [Trait("Category", "Adversarial")]
    public void What_is_gone_is_in_no_tab()
    {
        MiscRow Row(uint id, uint type) => new(id, $"o{id}", 1, type, "t", 1, 1);
        var tabs = MiscItems.BuildAll([Row(1, 55) with { Gone = true }, Row(2, 55), Row(3, 58) with { Gone = true, Retired = true }], new HashSet<uint>(), _ => [], Language.French);
        Assert.Equal([2u], tabs.Values.SelectMany(t => t.Rows).Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "R-823")]
    public void A_dye_has_no_uses_nor_reduction()
    {
        Assert.Equal([InfoPage.Sources], InfoPages.Of(InfoKind.Item, 55)); // R-1280
        Assert.Equal(4, InfoPages.Of(InfoKind.Item, 48).Count);
        Assert.Equal(3, InfoPages.Of(InfoKind.Fish, 47).Count);
    }

    private static readonly Dictionary<uint, IReadOnlyList<uint>> Containers = new() { [1] = [11, 12, 11], [2] = [11, 50], [3] = [] };

    private static uint CardOf(uint item) => item is 11 or 12 ? item - 10 : 0;

    [Fact]
    [Trait("Spec", "R-826")]
    public void A_pack_counts_its_cards()
    {
        var packs = Cards.Packs(Containers, CardOf);
        Assert.Equal([1u, 2u], packs[1]);
        Assert.Equal((1, 2), Cards.Count(packs[1], c => c == 2));
        Assert.Equal("1 / 2 cartes", Loc.Format(Language.French, Text.PackCount, 1, 2));
    }

    [Fact]
    [Trait("Spec", "R-826")]
    [Trait("Category", "Adversarial")]
    public void A_treasure_with_other_items_or_an_empty_one_is_no_pack() => Assert.Equal([1u], Cards.Packs(Containers, CardOf).Keys);

    [Fact]
    [Trait("Spec", "R-826")]
    [Trait("Category", "Adversarial")]
    public void Without_character_or_cards_there_is_no_count()
    {
        Assert.Null(Cards.Count([1], null));
        Assert.Null(Cards.Count(null, _ => true));
        Assert.Null(Cards.Count([], _ => true));
        Assert.Equal((0, 1), Cards.Count([1], _ => false));
    }
}

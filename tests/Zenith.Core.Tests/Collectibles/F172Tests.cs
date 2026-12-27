using FsCheck.Xunit;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F172")]
public sealed class F172Tests
{
    private static (PortraitCondition Condition, string Name) Kit(uint number) => (new(PortraitKits.ByKit, number), string.Empty);

    private static (PortraitCondition Condition, string Name) Rank(uint number, string name) => (new(PortraitKits.ByRank, number), name);

    [Fact]
    [Trait("Spec", "R-1620")]
    public void A_condition_finds_its_item_by_the_kit()
    {
        var links = PortraitKits.Link([(46767, 251, "Yok Huy Framer's Kit"), (43957, 167, "Amalj'aa Framer's Kit")], [Kit(251), Kit(251), Kit(300)]);
        Assert.Equal(46767u, Assert.Single(links).Value);
    }

    [Fact]
    [Trait("Spec", "R-1620")]
    [Trait("Category", "Adversarial")]
    public void Kit_zero_is_a_kit() => Assert.Equal(37247u, PortraitKits.Link([(37247, 0, "Paladin Framer's Kit")], [Kit(0)])[Kit(0).Condition]);

    [Fact]
    [Trait("Spec", "R-1620")]
    [Trait("Category", "Adversarial")]
    public void The_same_number_of_another_type_is_not_the_kit()
        => Assert.Empty(PortraitKits.Link([(46767, 251, "Yok Huy Framer's Kit")], [(new PortraitCondition(5, 251), "Yok Huy"), Rank(251, "Bronze Conflict 1")]));

    [Fact]
    [Trait("Spec", "R-1620")]
    [Trait("Category", "Adversarial")]
    public void The_ranks_of_a_season_may_be_in_another_order()
    {
        // As in the seasons 6 to 12: from the highest to the lowest for the items, the other way for the frames.
        (uint, uint, string)[] items = [(1, 24, "Bronze Framer's Kit"), (2, 25, "Diamond Framer's Kit"), (3, 90, "Season Six Diamond Framer's Kit"), (4, 91, "Season Six Bronze Framer's Kit")];
        var links = PortraitKits.Link(items, [Rank(1, "Bronze Conflict 1"), Rank(2, "Diamond Conflict 1"), Rank(3, "Bronze Conflict 6"), Rank(4, "Diamond Conflict 6")]);
        Assert.Equal([1u, 2u, 4u, 3u], new uint[] { 1, 2, 3, 4 }.Select(r => links[new PortraitCondition(PortraitKits.ByRank, r)]));
    }

    [Fact]
    [Trait("Spec", "R-1620")]
    [Trait("Category", "Adversarial")]
    public void The_longer_names_find_their_grade()
        => Assert.Equal(7u, Assert.Single(PortraitKits.Link([(7, 33, "Season Two Endless Conflict Framer's Kit")], [Rank(8, "Endless Conflict 2")])).Value);

    [Fact]
    [Trait("Spec", "R-1620")]
    [Trait("Category", "Adversarial")]
    public void Seasons_that_do_not_match_are_not_guessed()
        => Assert.Empty(PortraitKits.Link([(1, 24, "Bronze Framer's Kit"), (2, 35, "Season Two Bronze Framer's Kit")], [Rank(1, "Bronze Conflict 1"), Rank(2, string.Empty)]));

    [Fact]
    [Trait("Spec", "R-1621")]
    public void The_page_says_what_is_unlocked()
    {
        var rows = PortraitKits.Rows([new(PortraitPart.Plate, 140, "Quêtes"), new(PortraitPart.Accent, 293, "Quêtes", 82093), new(PortraitPart.Background, 338, "Quêtes", 82091), new(PortraitPart.Plate, 630, "Quêtes ")], Language.French);
        Assert.Equal(["Arrière-plan", "Décoration", "Carte de personnage"], rows.Select(r => r.Label));
        Assert.All(rows, r => Assert.Null(r.Inside)); // no frame, so no page
    }

    [Fact]
    [Trait("Spec", "R-1621")]
    [Trait("Category", "Adversarial")]
    public void Each_frame_leads_to_its_own_page()
    {
        var rows = PortraitKits.Rows([new(PortraitPart.Frame, 346, "Jeuno"), new(PortraitPart.Frame, 347, "San d'Oria"), new(PortraitPart.Frame, 348, " ")], Language.French);
        Assert.Equal([346u, 347u], rows.Select(r => r.Inside!.Id));
        Assert.All(rows, r => Assert.Equal(CollectibleKind.PortraitFrame, r.Inside!.Tab));
    }

    [Property]
    [Trait("Spec", "I-1620")]
    [Trait("Category", "Adversarial")]
    public bool Two_ranks_never_share_an_item(byte[] kits, byte[] ranks, byte[] named)
    {
        static string Grade(byte n) => n % 2 == 0 ? "Bronze" : "Silver";
        var links = PortraitKits.Link((kits ?? []).Select(k => (1000u + k, (uint)k, $"{Grade(k)} Framer's Kit")), [.. (ranks ?? []).Select(r => Rank(r, $"{Grade(r)} Conflict {r}")), .. (named ?? []).Select(n => Kit(n))]);
        return links.Values.Distinct().Count() == links.Count && links.Where(l => l.Key.Type == PortraitKits.ByKit).All(l => l.Value == 1000 + l.Key.Number);
    }
}

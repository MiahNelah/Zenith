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
    [Trait("Spec", "R-1623")]
    [Trait("Category", "Adversarial")]
    public void A_portrait_without_frame_has_its_line_too()
    {
        PortraitGift[] yokHuy = [new(PortraitPart.Plate, 140, "Quêtes"), new(PortraitPart.Accent, 293, "Quêtes"), new(PortraitPart.Background, 338, "Quêtes")];
        Assert.Equal([100338u], PortraitKits.Lines(yokHuy));
        var row = Assert.Single(PortraitKits.Rows(yokHuy, Language.French));
        Assert.Equal(("Portrait", "Quêtes", new InfoTarget(InfoKind.Sources, 100338, CollectibleKind.PortraitFrame)), (row.Label, row.Value, row.Inside));
        Assert.Equal([300097u], PortraitKits.Lines([new(PortraitPart.Plate, 97, "Tarufacture")]));
        Assert.Empty(PortraitKits.Rows([], Language.French)); // another item
    }

    [Fact]
    [Trait("Spec", "R-1623")]
    [Trait("Category", "Adversarial")]
    public void A_line_is_named_by_the_sheet_of_its_part()
    {
        Assert.Equal(new NameKey("BannerFrame", 12), NameKeys.Of(CollectibleKind.PortraitFrame, 12));
        Assert.Equal(new NameKey("BannerBg", 338), NameKeys.Of(CollectibleKind.PortraitFrame, 100338));
        Assert.Equal(new NameKey("CharaCardBase", 97), NameKeys.Of(CollectibleKind.PortraitFrame, 300097));
        Assert.Null(NameKeys.Of(CollectibleKind.PortraitFrame, 0));
    }

    [Property]
    [Trait("Spec", "I-1623")]
    [Trait("Category", "Adversarial")]
    public bool Every_item_that_gives_something_has_a_line(ushort row, bool frame, bool background, bool accent)
    {
        var gifts = new List<PortraitGift> { new(PortraitPart.Plate, row, "p") };
        gifts.AddRange(new[] { (frame, PortraitPart.Frame), (background, PortraitPart.Background), (accent, PortraitPart.Accent) }.Where(p => p.Item1).Select(p => new PortraitGift(p.Item2, row, "x")));
        var line = PortraitKits.Lines(gifts).Single();
        return PortraitKits.PartOf(line) is var (part, back) && back == row && part == gifts.Min(g => g.Part);
    }

    [Fact]
    [Trait("Spec", "R-1622")]
    [Trait("Category", "Adversarial")]
    public void The_images_go_from_the_back_to_the_front()
    {
        Assert.Equal([1u, 2u, 3u], PortraitKits.Layers([new(PortraitPart.Accent, 1, "a", 0, 3), new(PortraitPart.Frame, 1, "f", 0, 2), new(PortraitPart.Frame, 2, "g", 0, 9), new(PortraitPart.Background, 1, "b", 0, 1)]));
        Assert.Equal([3u], PortraitKits.Layers([new(PortraitPart.Accent, 1, "a", 0, 3), new(PortraitPart.Background, 1, "b"), new(PortraitPart.Plate, 1, "p", 0, 8)])); // no image, no layer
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

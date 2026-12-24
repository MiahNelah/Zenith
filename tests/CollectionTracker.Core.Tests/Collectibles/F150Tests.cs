using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F150")]
public sealed class F150Tests
{
    [Fact]
    [Trait("Spec", "R-1420")]
    [Trait("Category", "Adversarial")]
    public void The_rewards_have_their_title_once_and_before_everything()
    {
        LootGroup[] groups = [new(0, [], [1]), new(1, [], [2]), new(Loot.Coffers, [], [3])];
        foreach (int? part in new int?[] { null, 0, 1, Loot.Coffers })
        {
            var rows = Loot.Rows("x", groups, _ => null, id => F63Data.Item(id, RowStatus.Owned), Language.French, part);
            Assert.Equal(("Récompenses", true), (rows[1].Label, rows[1].IsHeader));
            Assert.Single(rows, r => r.Label == "Récompenses");
        }
    }

    [Fact]
    [Trait("Spec", "R-1420")]
    [Trait("Category", "Adversarial")]
    public void Nothing_to_win_has_no_title() => Assert.Single(Loot.Rows("x", [new(0, [], [1])], _ => null, _ => null, Language.French));

    [Fact]
    [Trait("Spec", "R-1421")]
    [Trait("Category", "Adversarial")]
    public void The_prizes_of_eureka_and_bozja_are_their_fates()
    {
        Assert.All(new[] { Areas.Eureka, Areas.Bozja }, g => Assert.Equal(Text.TabFates, Areas.LabelOf(AreaPage.Prizes, g)));
        Assert.Equal(Text.PagePrizes, Areas.LabelOf(AreaPage.Prizes, Areas.Diadem));
        Assert.Equal(Text.PagePrizes, Areas.LabelOf(AreaPage.Prizes, null));
        Assert.Equal(Text.PageGoods, Areas.LabelOf(AreaPage.Goods, Areas.Eureka));
    }

    [Fact]
    [Trait("Spec", "R-1422")]
    [Trait("Category", "Adversarial")]
    public void Each_kind_of_mark_has_its_own_icon()
    {
        Assert.Equal((60403u, 60401u), (SpotMap.Person, SpotMap.Monster));
        uint[] all = [SpotMap.Person, SpotMap.Monster, SpotMap.Merchant, SpotMap.Spot, SpotMap.Fishing, SpotMap.Fate, SpotMap.Quest, SpotMap.Current, SpotMap.Done];
        Assert.Equal(all.Length, all.Distinct().Count());
    }

    [Fact]
    [Trait("Spec", "R-1424")]
    [Trait("Category", "Adversarial")]
    public void Every_known_source_of_an_outfit_has_a_name_to_copy()
    {
        KnownSource[] known =
        [
            new("Event", "Événement", "Noces de Valention"),
            new("Event", "Événement", "Avec sa page") { Line = new QuestInfoRow(string.Empty, "x") { Inside = GameEvents.Page(4) } },
            new("Tribal", "Tribus", " Pixies ") { Line = new QuestInfoRow(string.Empty, "x") { Name = "Autre nom", ItemId = 5 } },
        ];
        var rows = OutfitSources.Rows([], [], known, Language.French).Where(r => !r.IsHeader && (r.Value.Length > 0 || r.Cells is not null)).ToList();
        Assert.Equal(["Noces de Valention", "Avec sa page", "Autre nom"], rows.Select(r => r.Name));
        Assert.Equal(GameEvents.Page(4), rows[1].Inside);
    }

    [Theory]
    [Trait("Spec", "R-1425")]
    [Trait("Category", "Adversarial")]
    [InlineData(true, Gender.Female, GenderRestriction.MaleOnly, GenderRestriction.MaleOnly)]
    [InlineData(false, Gender.Male, GenderRestriction.MaleOnly, GenderRestriction.MaleOnly)]
    [InlineData(false, Gender.Female, GenderRestriction.MaleOnly, GenderRestriction.Unisex)]
    [InlineData(false, Gender.Female, GenderRestriction.MaleOnly, GenderRestriction.FemaleOnly)]
    [InlineData(false, null, GenderRestriction.MaleOnly, GenderRestriction.MaleOnly)]
    [InlineData(false, Gender.Male)]
    public void Only_what_is_wholly_for_the_other_gender_is_left_out(bool left, Gender? character, params GenderRestriction[] pieces) => Assert.Equal(left, GenderRules.IsForOther(pieces, character));

    [Fact]
    [Trait("Spec", "R-1425")]
    [Trait("Category", "Adversarial")]
    public void What_is_left_out_does_not_count()
    {
        var rows = Loot.Rows("x", [new(0, [], [1, 2])], _ => null, id => id == 2 ? null : F63Data.Item(id, RowStatus.Owned), Language.French);
        Assert.Equal("1 / 1", rows[2].Value);
        Assert.DoesNotContain(rows, r => r.ItemId == 2);
    }
}

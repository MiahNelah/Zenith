using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F142")]
public sealed class F142Tests
{
    private static OutfitSet Set(uint id, params uint[] pieces) => new(id, $"Tenue {id}", [.. pieces.Select(p => new OutfitPiece(p, $"p{p}", EquipSlot.Body, GenderRestriction.Unisex))]);

    private static readonly OutfitSet[] Sets = [Set(100, 1, 2), Set(101, 1, 2, 3), Set(102, 7), Set(103, 8, 9)];

    private static QuestGain Piece(uint id, QuestGainRule rule = QuestGainRule.Given, string? job = null, int count = 1) => new(QuestGainKind.Item, id, $"p{id}", id, count, rule) { Job = job };

    private static List<(QuestGainKind Kind, uint Id)> Group(params QuestGain[] gains) => [.. QuestOutfits.Group(gains, Sets, id => id + 1).Select(g => (g.Kind, g.Id))];

    [Fact]
    [Trait("Spec", "R-1371")]
    public void A_whole_outfit_is_one_gain_in_the_place_of_its_first_piece()
    {
        var gains = QuestOutfits.Group([Piece(50), Piece(9), Piece(51), Piece(8)], Sets, id => id + 1);
        Assert.Equal([50u, 103u, 51u], gains.Select(g => g.Id));
        Assert.Equal((QuestGainKind.Outfit, "Tenue 103", 104u), (gains[1].Kind, gains[1].Name, gains[1].Icon));
    }

    [Fact]
    [Trait("Spec", "R-1371")]
    [Trait("Category", "Adversarial")]
    public void One_missing_piece_leaves_the_others() => Assert.Equal([(QuestGainKind.Item, 8u)], Group(Piece(8)));

    [Fact]
    [Trait("Spec", "I-1371")]
    [Trait("Category", "Adversarial")]
    public void The_larger_outfit_wins_and_a_piece_is_in_one_only() => Assert.Equal([(QuestGainKind.Outfit, 101u)], Group(Piece(1), Piece(2), Piece(3)));

    [Theory]
    [InlineData(QuestGainRule.Choice)]
    [InlineData(QuestGainRule.ByGender)]
    [InlineData(QuestGainRule.ByCase)]
    [Trait("Spec", "R-1372")]
    [Trait("Category", "Adversarial")]
    public void What_is_not_sure_makes_no_outfit(QuestGainRule rule)
    {
        Assert.Equal([(QuestGainKind.Item, 8u), (QuestGainKind.Item, 9u)], Group(Piece(8, rule), Piece(9, rule)));
        Assert.Equal([(QuestGainKind.Item, 8u), (QuestGainKind.Item, 9u)], Group(Piece(8), Piece(9, rule))); // half of it is
    }

    [Fact]
    [Trait("Spec", "R-1372")]
    [Trait("Category", "Adversarial")]
    public void Each_job_has_its_own()
    {
        var gains = QuestOutfits.Group([Piece(8, job: "Moine"), Piece(1, job: "Mage"), Piece(9, job: "Moine"), Piece(2, job: "Barde")], Sets, _ => 0);
        Assert.Equal([103u, 1u, 2u], gains.Select(g => g.Id)); // the pieces of 100 are for two jobs
        Assert.Equal("Moine", gains[0].Job);
    }

    [Fact]
    [Trait("Spec", "R-1373")]
    [Trait("Category", "Adversarial")]
    public void Neither_one_piece_nor_several_copies()
    {
        Assert.Equal([(QuestGainKind.Item, 7u)], Group(Piece(7)));
        Assert.Equal([(QuestGainKind.Item, 8u), (QuestGainKind.Item, 9u)], Group(Piece(8, count: 2), Piece(9)));
    }

    [Fact]
    [Trait("Spec", "I-1371")]
    [Trait("Category", "Adversarial")]
    public void An_emote_with_the_number_of_a_piece_is_no_piece()
        => Assert.Equal([(QuestGainKind.Item, 8u), (QuestGainKind.Emote, 9u)], Group(Piece(8), new QuestGain(QuestGainKind.Emote, 9, "Danse")));

    [Property]
    [Trait("Spec", "I-1371")]
    [Trait("Category", "Adversarial")]
    public bool Every_piece_is_told_once(byte[] ids)
    {
        var gains = (ids ?? []).Select(i => Piece((uint)(i % 10) + 1)).ToList();
        var told = QuestOutfits.Group(gains, Sets, _ => 0).SelectMany(g => g.Kind == QuestGainKind.Outfit ? Sets.Single(s => s.SetId == g.Id).Pieces.Select(p => p.ItemId) : [g.Id]);
        return told.Order().SequenceEqual(gains.Select(g => g.Id).Order());
    }

    [Fact]
    [Trait("Spec", "R-1371")]
    public void The_sheet_says_outfit_and_leads_to_it()
    {
        var link = new WishLink(Sections.Outfit, 103, null);
        var facts = new QuestFacts { Gains = QuestOutfits.Group([Piece(8), Piece(9)], Sets, _ => 5) };
        var card = QuestInfo.Build(new QuestRow(1, "q", 0, 0, 0, null), facts, QuestNeeds.None, null, [], _ => null, g => g.Kind == QuestGainKind.Outfit ? new QuestState(RowStatus.Missing, "Manquant", link) : null, Core.Localization.Language.French);
        var row = Assert.Single(card.On(QuestPage.Rewards), r => !r.IsHeader);
        Assert.Equal(("Tenue", "Tenue 103", 103u), (row.Label, row.Value, row.ItemId));
        Assert.Equal(link, row.State!.Link);
    }
}

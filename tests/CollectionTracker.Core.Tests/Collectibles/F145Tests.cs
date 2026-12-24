using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F145")]
public sealed class F145Tests
{
    private const string Whole = "0";
    private const string Boxed = "1";

    private static readonly OutfitSet[] Sets = [Set(100, 11, 12, 13), Set(200, 21, 22), Set(300, 31)];
    private static readonly Dictionary<uint, IReadOnlyList<uint>> Boxes = new() { [90] = [11, 12, 13], [91] = [11, 12], [92] = [31], [93] = [] };

    private static OutfitSet Set(uint id, params uint[] items) => new(id, $"set{id}", [.. items.Select((item, i) => new OutfitPiece(item, $"piece{item}", (EquipSlot)(2 + i), GenderRestriction.Unisex))]);

    private static QuestGain Gain(uint id, QuestGainRule rule = QuestGainRule.Given, string? job = null) => new(QuestGainKind.Item, id, $"item{id}", 1, 1, rule) { Job = job };

    private static IReadOnlyList<string> Of(params QuestGain[] gains) => QuestOutfits.Rewards([(7, gains)], Sets, Boxes, Language.French).Of(7);

    [Fact]
    [Trait("Spec", "R-1395")]
    public void The_two_answers()
    {
        Assert.Equal([Whole], Of(Gain(11), Gain(12), Gain(13)));
        Assert.Equal([Boxed], Of(Gain(5), Gain(90)));
        var facet = QuestOutfits.Rewards([(7, [Gain(21), Gain(22)])], Sets, Boxes, Language.French);
        Assert.Equal(["Tenue entière", "Tenue dans un coffre"], facet.Options.Select(o => o.Label));
        Assert.Equal(Text.InfoRewards, facet.Label);
    }

    [Fact]
    [Trait("Spec", "R-1395")]
    [Trait("Category", "Adversarial")]
    public void Both_at_once() => Assert.Equal([Whole, Boxed], Of(Gain(90), Gain(21), Gain(22)));

    [Fact]
    [Trait("Spec", "R-1396")]
    [Trait("Category", "Adversarial")]
    public void A_part_of_an_outfit_is_not_one()
    {
        Assert.Empty(Of(Gain(11), Gain(12)));
        Assert.Empty(Of(Gain(91), Gain(13))); // half in the coffer
        Assert.Empty(Of(Gain(93)));
        Assert.Empty(Of());
    }

    [Fact]
    [Trait("Spec", "R-1396")]
    [Trait("Category", "Adversarial")]
    public void A_single_piece_is_not_an_outfit()
    {
        Assert.Empty(Of(Gain(31)));
        Assert.Empty(Of(Gain(92)));
    }

    [Fact]
    [Trait("Spec", "R-1396")]
    [Trait("Category", "Adversarial")]
    public void What_is_not_sure_does_not_count()
    {
        Assert.Empty(Of(Gain(90, QuestGainRule.Choice)));
        Assert.Empty(Of(Gain(21), Gain(22, QuestGainRule.Choice)));
    }

    [Fact]
    [Trait("Spec", "R-1396")]
    [Trait("Category", "Adversarial")]
    public void The_versions_of_a_quest_answer_together()
    {
        var facet = QuestOutfits.Rewards([(7, [Gain(5)]), (7, [Gain(90)]), (7, [Gain(21), Gain(22)]), (8, [Gain(5)])], Sets, Boxes, Language.English);
        Assert.Equal([Whole, Boxed], facet.Of(7));
        Assert.Empty(facet.Of(8));
        Assert.DoesNotContain(8u, facet.Values.Keys);
    }

    [Property]
    [Trait("Spec", "R-1395")]
    [Trait("Category", "Adversarial")]
    public bool Agrees_with_the_sheet_of_the_quest(byte[] items)
    {
        QuestGain[] gains = [.. (items ?? []).Select(i => Gain((uint)(i % 33)))];
        return Of(gains).Contains(Whole) == QuestOutfits.Group(gains, Sets, _ => 0).Any(g => g.Kind == QuestGainKind.Outfit);
    }
}

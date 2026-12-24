using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F122")]
public sealed class QuestAdviceTests
{
    private static QuestOffer Offer(uint id, params uint[] items) => new(id, $"q{id}", 3, items.ToHashSet());

    private static SetProgress Progress(CompletionState completion, params (uint Item, PieceState State, PieceCounting Counting)[] pieces)
        => new(AdviceData.Set(100, [.. pieces.Select(p => p.Item)]), [.. AdviceData.Set(100, [.. pieces.Select(p => p.Item)]).Pieces.Zip(pieces, (piece, p) => new PieceProgress(piece, p.State, p.Counting, p.State != PieceState.Missing))], pieces.Length, 0, 0, completion);

    private static SetProgress Missing(params uint[] items) => Progress(default(CompletionState) == CompletionState.Complete ? (CompletionState)1 : default, [.. items.Select(i => (i, PieceState.Missing, PieceCounting.Counted))]);

    private static readonly string[] Maps = ["Vieille carte en peau de gagana", "Vieille carte en peau de smilodon", "Vieille carte en peau de glaucus", "Vieille carte en peau de br'aax"];

    [Fact]
    [Trait("Spec", "R-1240")]
    public void A_quest_that_gives_the_whole_outfit()
    {
        var advice = Assert.Single(Advisor.Quests([Offer(5, 1, 2, 9)], [Missing(1, 2)], _ => true));
        Assert.Equal((AdviceKind.DoQuest, 5u, 100u, true), (advice.Kind, advice.Quest!.Id, advice.Set!.SetId, advice.Advances));
        var row = AdviceRows.Rows([advice], _ => "?", _ => 0, _ => "?", Language.French)[1];
        Assert.Equal((5u, "q5", 0u, "Quête"), (row.Quest, row.Name, row.ItemId, row.Cells[0]));
    }

    [Fact]
    [Trait("Spec", "R-1240")]
    [Trait("Category", "Adversarial")]
    public void Not_when_a_piece_would_still_be_missing() => Assert.Empty(Advisor.Quests([Offer(5, 1), Offer(6, 2)], [Missing(1, 2)], _ => true));

    [Fact]
    [Trait("Spec", "R-1240")]
    [Trait("Category", "Adversarial")]
    public void Not_when_the_quest_is_done_or_locked() => Assert.Empty(Advisor.Quests([Offer(5, 1, 2)], [Missing(1, 2)], _ => false));

    [Fact]
    [Trait("Spec", "R-1240")]
    [Trait("Category", "Adversarial")]
    public void Not_when_nothing_is_missing()
    {
        Assert.Empty(Advisor.Quests([Offer(5, 1)], [Progress(CompletionState.Complete, (1, PieceState.Missing, PieceCounting.Counted))], _ => true));
        Assert.Empty(Advisor.Quests([Offer(5, 1)], [Missing()], _ => true));
    }

    [Fact]
    [Trait("Spec", "R-1240")]
    [Trait("Category", "Adversarial")]
    public void The_two_versions_of_a_quest_are_told_once() => Assert.Single(Advisor.Quests([Offer(5, 1), Offer(5, 1)], [Missing(1)], _ => true));

    [Property]
    [Trait("Spec", "R-1240")]
    [Trait("Category", "Adversarial")]
    public bool Told_only_when_all_that_lacks_is_given(byte lacks, byte gives)
    {
        uint[] Bits(byte b) => [.. Enumerable.Range(0, 8).Where(i => (b >> i & 1) != 0).Select(i => (uint)i + 1)];
        return Advisor.Quests([Offer(5, Bits(gives))], [Missing(Bits(lacks))], _ => true).Count == (lacks != 0 && (lacks & ~gives) == 0 ? 1 : 0);
    }

    [Theory]
    [Trait("Spec", "R-1242")]
    [Trait("Category", "Adversarial")]
    [InlineData("Vieille carte en peau de smilodon/glaucus", 1, true)]
    [InlineData("Vieille carte en peau de smilodon/glaucus", 2, true)]
    [InlineData("Vieille carte en peau de smilodon/glaucus", 0, false)]
    [InlineData("Vieille carte en peau de br'aax", 3, true)]
    [InlineData("Vieille carte", 0, false)]
    [InlineData("", 0, false)]
    [InlineData(null, 0, false)]
    public void The_map_a_source_names(string? source, int map, bool named) => Assert.Equal(named, TreasureMaps.Names(source, Maps[map], Maps));
}

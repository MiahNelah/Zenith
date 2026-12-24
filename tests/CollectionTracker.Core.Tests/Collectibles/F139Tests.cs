using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F139")]
public sealed class F139Tests
{
    private static ListColumn Column(CollectibleKind kind, Facet facet, uint line)
        => Assert.Single(ColumnChoices.Optional(kind, [], new OptionalFacts([facet], _ => null, _ => null, _ => null, CultureInfo.InvariantCulture), [line])).Column;

    [Fact]
    [Trait("Spec", "R-1357")]
    public void The_type_of_a_card_has_its_symbol()
    {
        var types = Cards.Types([new CardFacts(1, 1, 1, 1, 1, 2, "Héros"), new CardFacts(2, 1, 1, 1, 1), new CardFacts(3, 1, 1, 1, 1, 9, "Nouveau")], "Normale");
        Assert.Equal(60u, types.Pictures![1].Symbol);
        Assert.Equal([1u], types.Pictures.Keys); // neither the normal ones nor a type that the drawing does not have
        Assert.Same(types.Pictures, Column(CollectibleKind.TripleTriadCard, types, 1).Pictures);
    }

    [Theory]
    [InlineData(0u, 5u, 3, true)] // Scruter
    [InlineData(9u, 5u, 3, false)] // bought
    [InlineData(0u, 0u, 3, false)] // standing up again
    [InlineData(0u, 5u, 0, false)] // out of the list of the game
    [Trait("Spec", "R-1358")]
    [Trait("Category", "Adversarial")]
    public void A_base_emote_is_in_the_list_of_the_game(uint link, uint command, int order, bool expected) => Assert.Equal(expected, Emotes.IsBase(link, command, order));

    [Fact]
    [Trait("Spec", "R-1358")]
    [Trait("Category", "Adversarial")]
    public void What_was_listed_still_is()
    {
        Assert.True(Emotes.IsListed(9, 5, 0));
        Assert.True(Emotes.IsListed(0, 5, 3));
        Assert.False(Emotes.IsListed(9, 0, 3));
    }

    [Fact]
    [Trait("Spec", "R-1358")]
    [Trait("Category", "Adversarial")]
    public void A_known_source_is_kept()
    {
        var known = new SourceMetadata(new Dictionary<uint, IReadOnlyList<SetSource>> { [1] = [new SetSource("Quest", "a")], [7] = [new SetSource("Event", "b")] });
        var told = Emotes.WithBase(known, [1, 2, 2]);
        Assert.Equal("Quest", Assert.Single(told.For(1)).Category);
        Assert.Equal(Emotes.Base, Assert.Single(told.For(2)).Category);
        Assert.Equal("Event", Assert.Single(told.For(7)).Category);
        Assert.Empty(known.For(2));
    }

    [Fact]
    [Trait("Spec", "R-1360")]
    [Trait("Category", "Adversarial")]
    public void What_is_worn_is_never_reduced()
    {
        const uint Sword = 2; // ItemUICategory
        Assert.DoesNotContain(InfoPage.Reduction, InfoPages.Of(InfoKind.Item, Sword, worn: true));
        Assert.Contains(InfoPage.Desynthesis, InfoPages.Of(InfoKind.Item, Sword, worn: true));
        Assert.DoesNotContain(InfoPage.Reduction, InfoPages.Of(InfoKind.Item, Sword, spots: true, worn: true)); // the other branch
        Assert.Contains(InfoPage.Reduction, InfoPages.Of(InfoKind.Item, 48)); // a stone
        Assert.Contains(InfoPage.Reduction, InfoPages.Of(InfoKind.Fish));
    }

    [Theory]
    [InlineData(5214u, 1u, true)]
    [InlineData(12971u, 19u, false)] // Origan: marked, without any result
    [InlineData(5214u, 0u, false)] // a result, but not marked
    [InlineData(7u, 1u, false)] // an empty list
    [Trait("Spec", "R-1361")]
    [Trait("Category", "Adversarial")]
    public void Reducible_only_with_a_result(uint item, uint mark, bool expected)
    {
        var salvage = new Salvage { Reduction = new Dictionary<uint, IReadOnlyList<SalvageResult>> { [5214] = [new SalvageResult(8, 1000, 1, 62)], [7] = [] } };
        Assert.Equal(expected, salvage.Reduces(item, mark));
        Assert.False(Salvage.Empty.Reduces(item, mark));
    }
}

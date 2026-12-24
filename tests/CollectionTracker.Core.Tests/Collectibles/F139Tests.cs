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
}

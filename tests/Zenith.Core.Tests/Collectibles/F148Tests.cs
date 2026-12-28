using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F148")]
public sealed class F148Tests
{
    private static IReadOnlyList<(uint Id, int Order)> Of(params (uint Id, string? Name, uint Icon, int Order)[] rows) => [.. Mementos.Rows(rows).Select(r => (r.Id, r.Order))];

    [Fact]
    [Trait("Spec", "R-1410")]
    public void In_the_order_of_the_menu() => Assert.Equal([(5u, 1), (1u, 2)], Of((1, "Enregistreur", 26595, 5), (5, "Compendium", 26066, 1)));

    [Fact]
    [Trait("Spec", "R-1410")]
    [Trait("Category", "Adversarial")]
    public void Empty_rows_are_left_out() => Assert.Empty(Of((0, "x", 1, 1), (8, "", 0, 0), (9, null, 0, 0), (10, " ", 3, 3)));

    [Fact]
    [Trait("Spec", "R-1410")]
    [Trait("Category", "Adversarial")]
    public void The_same_place_twice_loses_nothing() => Assert.Equal([(2u, 1), (3u, 2)], Of((3, "b", 1, 4), (2, "a", 1, 4), (3, "b", 1, 4)));

    [Fact]
    [Trait("Spec", "R-1410")]
    [Trait("Category", "Adversarial")]
    public void Names_are_trimmed() => Assert.Equal("Compendium", Assert.Single(Mementos.Rows([(5u, " Compendium ", 26066u, 1)])).Name);

    [Fact]
    [Trait("Spec", "R-1410")]
    [Trait("Category", "Adversarial")]
    public void It_informs_without_being_followed()
    {
        Assert.False(Fates.HasState(CollectibleKind.Memento));
        Assert.True(Sections.IsInformation(nameof(CollectibleKind.Memento)));
        Assert.False(Tracking.Follows(nameof(CollectibleKind.Memento), false, null));
        Assert.Equal("Objets précieux", Loc.Get(Language.French, Text.TabMementos));
    }

    [Fact]
    [Trait("Spec", "R-1411")]
    [Trait("Category", "Adversarial")]
    public void No_source_is_invented() => Assert.All(RowCells.Of(CollectibleKind.Memento), c => Assert.True(c.Column.Optional)); // no empty column at first

    [Property]
    [Trait("Spec", "R-1410")]
    [Trait("Category", "Adversarial")]
    public bool Numbered_from_one(byte[] orders)
        => Mementos.Rows((orders ?? []).Select((o, i) => ((uint)i + 1, (string?)"n", 1u, (int)o))).Select(r => r.Order).SequenceEqual(Enumerable.Range(1, (orders ?? []).Length));
}

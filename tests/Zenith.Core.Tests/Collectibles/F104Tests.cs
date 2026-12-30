using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F104")]
public sealed class F104Tests
{
    private static readonly DutyRow Aquapole = new(179, 55001, "l'Aquapole", 61808, 60, 9, null, 0, 1, "The Aquapolis");

    [Fact]
    [Trait("Spec", "R-1060")]
    public void They_have_their_own_tab_and_source()
    {
        var catalog = Duties.Build(CollectibleKind.TreasureDungeon, [Aquapole, new DutyRow(4, 1, "Sastasha", 5, 15, 2, null, 1, 0)], Language.French);
        Assert.Equal([179u], catalog.Rows.Select(r => r.Id)); // R-2210
        Assert.Equal(Duties.TreasureDungeon, Assert.Single(catalog.Sources.For(179)).Category);
        Assert.Contains(catalog.Facets.Single(f => f.Id == FacetBuilder.TypeFacet).Options, o => o.Label == "Chasse aux trésors");
    }

    [Theory]
    [Trait("Spec", "R-1060")]
    [Trait("Category", "Adversarial")]
    [InlineData(CollectibleKind.Dungeon)] // R-2210
    [InlineData(CollectibleKind.Trial)]
    [InlineData(CollectibleKind.Raid)]
    public void They_are_in_no_other_tab(CollectibleKind kind) => Assert.Empty(Duties.Build(kind, [Aquapole], Language.French).Rows);

    [Fact]
    [Trait("Spec", "R-1061")]
    [Trait("Category", "Adversarial")]
    public void They_are_never_done_even_when_the_game_seems_to_say_so()
    {
        Assert.False(Duties.IsDone(Aquapole, _ => true, _ => true, _ => true));
        Assert.False(Duties.IsDone(Aquapole with { ProofQuest = 5 }, _ => true, _ => true, _ => true));
        Assert.False(Duties.Counted(Aquapole));
    }

    [Fact]
    [Trait("Spec", "R-1061")]
    [Trait("Category", "Adversarial")]
    public void Nothing_opens_them()
    {
        Assert.False(Duties.InDutyFinder(Aquapole));
        Assert.True(Duties.AlwaysOpen(Aquapole));
        Assert.False(Duties.AlwaysOpen(Aquapole with { ContentType = 2 }));
        Assert.Equal(0u, Duties.WithPriorQuests([Aquapole, new DutyRow(4, 1, "Sastasha", 5, 15, 2, null, 1, 0, "Sastasha") { UnlockedBy = 9 }])[0].UnlockedBy);
    }

    [Theory]
    [Trait("Spec", "R-1062")]
    [Trait("Category", "Adversarial")]
    [InlineData(60, 1)]
    [InlineData(70, 2)]
    [InlineData(100, 5)]
    [InlineData(1, null)]
    [InlineData(0, null)]
    [InlineData(-10, null)]
    [InlineData(int.MaxValue, null)]
    public void Their_level_tells_the_expansion(int level, int? expansion) => Assert.Equal(expansion, Duties.TreasureExpansion(level));

    [Property]
    [Trait("Spec", "R-1061")]
    [Trait("Category", "Adversarial")]
    public bool Whatever_their_row_says(int level, string? category, int sort, bool done) => !Duties.IsDone(Aquapole with { Level = level, UiCategory = category, SortKey = sort }, _ => done, _ => done, _ => done)
        && Duties.Category(9, category) == Duties.TreasureDungeon;
}

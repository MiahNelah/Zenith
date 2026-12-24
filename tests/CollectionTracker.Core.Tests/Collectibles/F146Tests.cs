using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F146")]
public sealed class F146Tests
{
    private static readonly DutyRow Sastasha = new(4, 1, "Sastasha", 5, 15, 2, null, 1, 0) { Support = true };
    private static readonly DutyRow Halatali = new(7, 7, "Halatali", 5, 20, 2, null, 2, 0);
    private static readonly DutyRow Exercise = new(151, 15001, "Éviter les attaques à aire d'effet", 61823, 15, 20, null, 0, 0, "Avoid Area of Effect Attacks");

    private static DutyCatalog Dungeons(params DutyRow[] rows) => Duties.Build(CollectibleKind.Dungeon, rows, Language.French);

    [Fact]
    [Trait("Spec", "R-1400")]
    public void The_support_is_answered_by_yes_or_no()
    {
        var facet = Dungeons(Sastasha, Halatali).Facets.Single(f => f.Id == Duties.SupportFacet);
        Assert.True(facet.YesNo);
        Assert.Equal(Text.DutySupport, facet.Label);
        Assert.Equal([ItemFilters.Yes], facet.Of(4));
        Assert.Equal([ItemFilters.No], facet.Of(7));
    }

    [Fact]
    [Trait("Spec", "R-1400")]
    [Trait("Category", "Adversarial")]
    public void Without_any_there_is_no_filter()
    {
        Assert.DoesNotContain(Dungeons(Halatali).Facets, f => f.Id == Duties.SupportFacet);
        Assert.DoesNotContain(Dungeons().Facets, f => f.Id == Duties.SupportFacet);
    }

    [Fact]
    [Trait("Spec", "R-1400")]
    [Trait("Category", "Adversarial")]
    public void The_sheet_only_says_yes()
    {
        var row = Assert.Single(Duties.Fixed(Sastasha, Language.French));
        Assert.Equal(("Renforts", "Oui"), (row.Label, row.Value));
        Assert.Empty(Duties.Fixed(Halatali, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-1401")]
    public void The_exercises_are_dungeons_of_their_own_type()
    {
        var catalog = Dungeons(Sastasha, Exercise);
        Assert.Contains(catalog.Rows, r => r.Id == 151);
        Assert.Equal(Duties.Novice, Assert.Single(catalog.Sources.For(151)).Category);
        Assert.Contains(catalog.Facets.Single(f => f.Id == FacetBuilder.TypeFacet).Options, o => o.Label == "Salle des novices");
    }

    [Theory]
    [Trait("Spec", "R-1401")]
    [Trait("Category", "Adversarial")]
    [InlineData(CollectibleKind.Trial)]
    [InlineData(CollectibleKind.Raid)]
    public void The_exercises_are_in_no_other_tab(CollectibleKind kind) => Assert.Empty(Duties.Build(kind, [Exercise], Language.French).Rows);

    [Fact]
    [Trait("Spec", "R-1401")]
    [Trait("Category", "Adversarial")]
    public void Open_counted_and_not_in_the_duty_finder()
    {
        Assert.True(Duties.AlwaysOpen(Exercise));
        Assert.True(Duties.Counted(Exercise));
        Assert.False(Duties.InDutyFinder(Exercise));
        Assert.True(Duties.IsDone(Exercise, i => i == 15001, _ => false, _ => false));
        Assert.False(Duties.IsDone(Exercise, i => i == 151, _ => true, _ => true)); // its instance, not its line
        Assert.False(Duties.AlwaysOpen(Sastasha));
    }

    [Fact]
    [Trait("Spec", "R-1401")]
    [Trait("Category", "Adversarial")]
    public void Two_exercises_of_the_same_name_stay_apart()
        => Assert.Equal(2, Dungeons(Exercise with { Id = 160, Instance = 15010 }, Exercise with { Id = 165, Instance = 15015 }).Rows.Count);

    [Property]
    [Trait("Spec", "R-1400")]
    [Trait("Category", "Adversarial")]
    public bool Every_line_has_one_answer(bool[] support)
    {
        DutyRow[] rows = [.. (support ?? []).Select((s, i) => Sastasha with { Id = (uint)i + 1, Support = s })];
        var facet = Dungeons(rows).Facets.SingleOrDefault(f => f.Id == Duties.SupportFacet);
        return facet is null ? !rows.Any(r => r.Support) : rows.All(r => facet.Of(r.Id).Single() == (r.Support ? ItemFilters.Yes : ItemFilters.No));
    }
}

using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Collectibles;

internal static class F53Data
{
    public static readonly DutyRow Variant = F45Data.Duty(868, 30, expansion: 4, instance: 36001, name: "les Canalisations") with
    {
        Versions = [new(37001, "les Canalisations annexes"), new(37002, "les Canalisations annexes (sadique)")], Routes = [new(1, "C'est du propre"), new(2, "Une question"), new(3, "À deux")],
    };

    public static readonly DutyRow Deep = F45Data.Duty(174, 21, instance: 60001, name: "Palais des morts") with { Quest = 67092, Floors = [new(50, 1580), new(10, 1576), new(200, 1657)] };

    public static readonly DutyRow Delubrum = F45Data.Duty(760, 29, expansion: 3, instance: 30, name: "Delubrum Reginae") with { Public = true };

    public static readonly DutyRow Castrum = F45Data.Duty(2_000_016, 29, expansion: 3, instance: 27, name: "Castrum") with { Public = true, ProofQuest = 69487, Place = "Front sud" };

    public static Func<uint, bool> In(params uint[] ids) => ids.Contains;

    public static bool Done(DutyRow d, uint[] instances, uint[] publics, uint[] quests) => Duties.IsDone(d, In(instances), In(publics), In(quests));
}

[Trait("Feature", "F53")]
public sealed class F53Tests
{
    [Fact]
    [Trait("Spec", "R-570")]
    public void Each_goes_to_its_tab_and_category()
    {
        DutyRow[] rows = [F53Data.Variant, F53Data.Deep, F53Data.Delubrum, F53Data.Castrum, F45Data.Duty(1)];
        var dungeons = Duties.Build(CollectibleKind.Instance, rows.Take(2).Append(rows[4]), Language.French); // R-1780: a tab for each sort, this one has them all
        var raids = Duties.Build(CollectibleKind.Raid, rows, Language.French);
        string Category(DutyCatalog c, uint id) => c.Sources.For(id).Single().Category;
        Assert.Equal([1u, 174u, 868u], dungeons.Rows.Select(r => r.Id));
        Assert.Equal([Duties.Dungeon, Duties.DeepDungeon, Duties.VariantDungeon], dungeons.Rows.Select(r => Category(dungeons, r.Id)));
        Assert.Equal([760u, 2_000_016u], raids.Rows.Select(r => r.Id));
        Assert.All(raids.Rows, r => Assert.Equal(Duties.BozjaRaid, Category(raids, r.Id)));
        Assert.Equal(raids.Rows.Select(r => r.Id), raids.Details.Keys);
    }

    [Fact]
    [Trait("Spec", "R-571")]
    public void Each_has_its_own_proof()
    {
        Assert.True(F53Data.Done(F53Data.Variant, [36001], [], []));
        Assert.True(F53Data.Done(F53Data.Delubrum, [], [30], []));
        Assert.True(F53Data.Done(F53Data.Castrum, [], [], [69487]));
        Assert.False(Duties.Counted(F53Data.Deep));
        Assert.True(Duties.Counted(F53Data.Castrum));
    }

    [Fact]
    [Trait("Spec", "R-573")]
    public void Routes_found_out_of_all()
    {
        var extra = Duties.Extra(F53Data.Variant, F53Data.In(2, 9), null, Language.French)!;
        Assert.Equal("Voies : 1 / 3", extra.Detail);
        Assert.Equal("○ C'est du propre\n● Une question\n○ À deux", extra.Tooltip);
        Assert.Null(Duties.Extra(F45Data.Duty(1), F53Data.In(2), null, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-574")]
    public void Highest_proven_floor()
    {
        Assert.Equal("Étages : 50 / 200", Duties.Extra(F53Data.Deep, null, F53Data.In(1576, 1580), Language.French)!.Detail);
        Assert.Equal("Étages : 0 / 200", Duties.Extra(F53Data.Deep, null, F53Data.In(), Language.French)!.Detail);
    }

    [Theory]
    [InlineData("Clear the 10th floor of the Palace of the Dead.", 10, "Palace of the Dead")]
    [InlineData("Clear the 100th floor of Heaven-on-High.", 100, "Heaven-on-High")]
    [InlineData("Clear the area marked by stone 70 of Pilgrim's Traverse.", 70, "Pilgrim's Traverse")]
    [Trait("Spec", "R-574")]
    public void Floor_achievements_are_recognised(string text, int floor, string dungeon) => Assert.Equal((floor, dungeon), Duties.FloorOf(text));

    [Property]
    [Trait("Spec", "R-574")]
    public bool Shown_floor_is_the_highest_proven(bool a, bool b, bool c)
    {
        uint[] got = [.. new[] { (a, 1576u), (b, 1580u), (c, 1657u) }.Where(x => x.Item1).Select(x => x.Item2)];
        return Duties.Extra(F53Data.Deep, null, F53Data.In(got), Language.French)!.Detail == $"Étages : {(c ? 200 : b ? 50 : a ? 10 : 0)} / 200";
    }

    [Fact]
    [Trait("Spec", "R-570")]
    public void Other_versions_are_in_the_tooltip()
        => Assert.EndsWith("○ À deux\n\n○ les Canalisations annexes\n● les Canalisations annexes (sadique)",
            Duties.Extra(F53Data.Variant, F53Data.In(2), null, Language.French, F53Data.In(37002))!.Tooltip, StringComparison.Ordinal);

    [Theory]
    [InlineData("L'île d'Aloalo - Donjon à embranchements", "L'île d'Aloalo")]
    [InlineData("L'île d'Aloalo annexe - Donjon alternatif (sadique)", "L'île d'Aloalo annexe (sadique)")]
    [InlineData("Mount Rokkon", "Mount Rokkon")]
    [InlineData("Another Mount Rokkon (Savage)", "Another Mount Rokkon (Savage)")]
    [InlineData(" - X", " - X")]
    [Trait("Spec", "R-570")]
    public void The_type_is_not_repeated_in_the_name(string name, string expected) => Assert.Equal(expected, Duties.PlainName(name));

    [Fact]
    [Trait("Spec", "R-577")]
    public void Dungeons_are_grouped_by_type()
    {
        var facet = Duties.Build(CollectibleKind.Instance, [F53Data.Variant, F53Data.Deep, F45Data.Duty(1)], Language.French).Facets.Single(f => f.Id == FacetBuilder.TypeFacet);
        Assert.Equal(["Donjons", "Donjon à embranchements", "Donjon sans fond"], facet.Options.Select(o => o.Label));
        Assert.True(facet.GroupOnly);
        Assert.Equal("Par type", Loc.Get(Language.French, Groupings.Label(FacetBuilder.TypeFacet, false)));
    }

    [Fact]
    [Trait("Spec", "R-575")]
    public void No_duty_finder_for_them()
    {
        Assert.All(new[] { F53Data.Variant, F53Data.Deep, F53Data.Delubrum, F53Data.Castrum }, d => Assert.False(Duties.InDutyFinder(d)));
        Assert.True(Duties.InDutyFinder(F45Data.Duty(1)));
        Assert.True(Duties.InDutyFinder(F45Data.Duty(1, 5)));
        Assert.Empty(ItemMenus.KindActions(CollectibleKind.Raid, RowStatus.Owned, false));
        Assert.Equal([ItemAction.OpenDuty], ItemMenus.KindActions(CollectibleKind.Raid, RowStatus.Owned));
    }

    [Fact]
    [Trait("Spec", "R-573")]
    public void The_line_shows_it_after_the_sources()
    {
        var c = Duties.Build(CollectibleKind.Instance, [F53Data.Variant, F45Data.Duty(1)], Language.French);
        var view = F44Data.View(CollectibleKind.Dungeon, c.Rows, c.Sources, new HashSet<uint>());
        var rows = DisplayRows.Items(view, new CollectibleQuery(), s => s.Label, Language.French, new ItemRowOptions { Extra = id => Duties.Extra(c.Details[id], F53Data.In(1), null, Language.French) });
        Assert.Equal(["Niv. 50", "Niv. 50; Voies : 1 / 3"], rows.Select(r => r.Sources));
        Assert.StartsWith("● C'est", rows[1].Tooltip, StringComparison.Ordinal);
    }
}

[Trait("Feature", "F53")]
[Trait("Category", "Adversarial")]
public sealed class F53AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-571")]
    public void The_games_false_answers_are_not_believed()
    {
        Assert.False(F53Data.Done(F53Data.Deep, [60001], [60001], [67092, 1657]));
        Assert.False(F53Data.Done(F53Data.Castrum, [27], [27], []));
    }

    [Fact]
    [Trait("Spec", "R-571")]
    public void Instance_and_public_numbers_are_not_mixed()
    {
        Assert.False(F53Data.Done(F53Data.Delubrum, [30], [], []));
        Assert.False(F53Data.Done(F45Data.Duty(1, instance: 30), [], [30], []));
    }

    [Theory]
    [InlineData("Clear the 1st through the 50th floors of the Palace of the Dead solo and reach floor 51.")]
    [InlineData("Clear Castrum Lacus Litore 10 times.")]
    [InlineData("Clear the 99999999999th floor of X.")]
    [InlineData("")]
    [InlineData(null)]
    [Trait("Spec", "R-574")]
    public void Other_achievements_prove_no_floor(string? text) => Assert.Null(Duties.FloorOf(text));

    [Fact]
    [Trait("Spec", "R-573")]
    public void Unreadable_is_not_zero()
    {
        Assert.Equal("Voies : ? / 3", Duties.Extra(F53Data.Variant, null, null, Language.French)!.Detail);
        Assert.Null(Duties.Extra(F53Data.Variant, null, null, Language.French)!.Tooltip);
        Assert.Equal("Étages : ? / 200", Duties.Extra(F53Data.Deep, null, null, Language.French)!.Detail);
    }

    [Fact]
    [Trait("Spec", "R-570")]
    public void A_field_zone_is_not_a_raid()
        => Assert.Empty(Duties.Build(CollectibleKind.Raid, [F53Data.Delubrum with { Public = false }], Language.French).Rows);

    [Fact]
    [Trait("Spec", "R-571")]
    public void The_instances_to_read_leave_out_those_without_state()
        => Assert.Equal([868u], Duties.Build(CollectibleKind.Instance, [F53Data.Variant, F53Data.Deep], Language.French).Instances.Keys);

    [Fact]
    [Trait("Spec", "R-574")]
    public void The_source_of_the_proof_is_told()
    {
        Assert.Contains("hauts faits", Duties.Extra(F53Data.Deep, null, F53Data.In(), Language.French)!.Tooltip, StringComparison.Ordinal);
        var castrum = Duties.Extra(F53Data.Castrum, null, F53Data.In(), Language.French)!;
        Assert.Equal("Front sud", castrum.Detail);
        Assert.Null(castrum.Tooltip);
    }
}

using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F147")]
public sealed class F147Tests
{
    private static QuestPlace At(float x, uint map = 211) => new(null, "Écume", x, 0, x, 401, map);

    private static readonly CurrentZone Clouds = new(5, "L'Écume des cieux", "Abalathia", 1, [new(900, At(1)), new(901, null), new(902, At(300), 77, "Une quête"), new(903, At(5, 9), 78, "Ailleurs")]);
    private static readonly CurrentZone Lake = new(13, "Grand-Lac", "Norvrandt", 3, [new(910, At(7))]);
    private static readonly CurrentZone Mor = new(19, "Mor Dhona", "Mor Dhona", 0, [new(920, null, 79, "Un ancien")]);

    private static CurrentCatalog Of(params CurrentZone[] zones) => AetherCurrents.Build(zones, e => $"ext{e}");

    [Fact]
    [Trait("Spec", "R-1405")]
    public void A_line_for_each_zone_by_expansion()
    {
        var catalog = Of(Lake, Clouds, Mor);
        Assert.Equal([19u, 5u, 13u], catalog.Rows.Select(r => r.Id));
        Assert.All(catalog.Rows, r => Assert.Equal(SpotMap.Current, r.Icon));
        Assert.Equal(("Abalathia", "ext1"), (catalog.Sources.For(5)[0].Category, catalog.Sources.For(5)[0].Facts!.Expansion));
        Assert.Equal("3.0", catalog.Patches[5]);
        Assert.Contains(catalog.Facets, f => f.Id == FacetBuilder.RegionFacet);
    }

    [Fact]
    [Trait("Spec", "R-1405")]
    [Trait("Category", "Adversarial")]
    public void A_zone_without_name_or_current_is_no_line()
        => Assert.Equal([13u], Of(Lake, Lake, Clouds with { Name = " " }, Mor with { Spots = [] }, Lake with { Id = 0 }).Rows.Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-1405")]
    [Trait("Category", "Adversarial")]
    public void A_zone_is_done_with_its_last_current()
    {
        var catalog = Of(Clouds, Lake);
        Assert.Equal([900u, 901u, 902u], AetherCurrents.Obtained(catalog, i => i is 900 or 901 or 902).Order());
        Assert.Equal([5u, 900u, 901u, 902u, 903u], AetherCurrents.Obtained(catalog, i => i < 910).Order());
        Assert.Empty(AetherCurrents.Obtained(catalog, _ => false));
    }

    [Fact]
    [Trait("Spec", "R-1405")]
    [Trait("Category", "Adversarial")]
    public void Without_a_character_nothing_is_counted()
    {
        Assert.Equal((2, 4), AetherCurrents.Count(Clouds, i => i < 902));
        Assert.Null(AetherCurrents.Count(Clouds, null));
        Assert.Null(AetherCurrents.Count(null, _ => true));
        Assert.Equal("4", Assert.Single(AetherCurrents.Fixed(Clouds, null, Language.French)).Value);
        Assert.Equal(("Débloqués", "2 / 4"), AetherCurrents.Fixed(Clouds, i => i < 902, Language.French).Select(r => (r.Label, r.Value)).Single());
    }

    [Fact]
    [Trait("Spec", "R-1406")]
    public void The_sheet_tells_the_field_then_the_quests()
    {
        var link = new WishLink("Quest", 0, "Une quête");
        var rows = AetherCurrents.Rows(Clouds, i => i == 900, q => q == 77 ? new QuestState(RowStatus.Available, "Disponible", link) : null, Language.French);
        Assert.Equal(["L'Écume des cieux", "Sur le terrain", "Vent 1", "Vent 2", "Quêtes", "", ""], rows.Select(r => r.Label));
        Assert.Equal([RowStatus.Owned, RowStatus.Missing], rows.Skip(2).Take(2).Select(r => r.Status!.Value));
        Assert.NotNull(rows[2].Place);
        Assert.Equal((77u, "Une quête", RowStatus.Available), (rows[5].Quest, rows[5].Value, rows[5].Status!.Value));
        Assert.Null(rows[6].Status);
    }

    [Fact]
    [Trait("Spec", "R-1407")]
    [Trait("Category", "Adversarial")]
    public void A_current_without_place_is_still_told()
    {
        var row = AetherCurrents.Rows(Clouds, null, _ => null, Language.French)[3];
        Assert.Equal(("Vent 2", string.Empty), (row.Label, row.Value));
        Assert.Null(row.Place);
        Assert.Null(row.Status); // no character
    }

    [Fact]
    [Trait("Spec", "R-1406")]
    [Trait("Category", "Adversarial")]
    public void The_marks_say_what_is_done()
    {
        var spots = AetherCurrents.Spots(Clouds, i => i is 900 or 903, Language.French).Where(r => !r.IsHeader).ToList();
        Assert.Equal([SpotMap.Done, SpotMap.Quest, SpotMap.Done], spots.Select(s => s.Icon));
        Assert.Equal([SpotMap.Current, SpotMap.Quest, SpotMap.Quest], AetherCurrents.Spots(Clouds, null, Language.French).Where(r => !r.IsHeader).Select(s => s.Icon));
        Assert.Equal(211u, SpotMap.Zones(AetherCurrents.Spots(Clouds, null, Language.French))[0].Map); // its own map first
        Assert.Equal(77u, spots[1].Quest); // so that a hidden quest is hidden here too
    }

    [Fact]
    [Trait("Spec", "R-1405")]
    [Trait("Category", "Adversarial")]
    public void It_is_followed()
    {
        Assert.True(Fates.HasState(CollectibleKind.AetherCurrent));
        Assert.False(Sections.IsInformation(nameof(CollectibleKind.AetherCurrent)));
        Assert.Contains(nameof(CollectibleKind.AetherCurrent), Sections.DefaultOrder);
    }

    [Property]
    [Trait("Spec", "R-1405")]
    [Trait("Category", "Adversarial")]
    public bool Done_and_counted_agree(byte[] unlocked)
    {
        var has = (unlocked ?? []).Select(u => 900u + (u % 25u)).ToHashSet();
        var catalog = Of(Clouds, Lake, Mor);
        var obtained = AetherCurrents.Obtained(catalog, has.Contains);
        return catalog.Details.Values.All(z => AetherCurrents.Count(z, has.Contains) is var (owned, total) && obtained.Contains(z.Id) == (owned == total));
    }

    [Fact]
    [Trait("Spec", "R-1405")]
    [Trait("Category", "Adversarial")]
    public void The_list_tells_the_count()
    {
        var cells = RowCells.Of(CollectibleKind.AetherCurrent);
        var facts = new RowFacts([], "10 / 15", x => x, s => s.Label) { Id = 5 };
        Assert.Contains("10 / 15", RowCells.Values(cells, facts));
        Assert.Equal(10d / 15d, cells.Single(c => c.Value(facts) == "10 / 15").Order!(facts)!.Value, 3);
    }
}

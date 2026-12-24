using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F44Data
{
    public static readonly IReadOnlyDictionary<uint, string> Companies = new Dictionary<uint, string> { [0] = "Sans", [1] = "Maelstrom", [2] = "Vipères", [3] = "Immortels" };

    public static LeveRow Leve(uint id, uint type = 5, string? region = "Noscea", int level = 1, int? expansion = 0, string? name = null)
        => new(id, name ?? $"Leve {id}", 62501, level, type, type >= 13 ? $"Company {type}" : "Carpenter", region, "Limsa", expansion);

    public static LeveCatalog Build(params LeveRow[] rows) => Leves.Build(rows, Companies, Language.French);

    public static CollectibleView View(CollectibleKind kind, IReadOnlyList<RawCollectible> rows, SourceMetadata sources, IReadOnlySet<uint>? owned, IReadOnlySet<uint>? available = null)
        => CollectibleViewBuilder.Build(CollectibleCatalogBuilder.Build(kind, rows), owned is null ? null : owned.Contains, sources, isAvailable: available is null ? null : available.Contains);

    public static Dictionary<string, string> Choose(string facet, string key) => new() { [facet] = key };

    public static uint[] Ids(LeveCatalog c, string facet, string key)
        => [.. c.Rows.Select(r => r.Id).Where(id => Facets.Matches(c.Facets, Choose(facet, key), id))];
}

[Trait("Feature", "F44")]
public sealed class F44Tests
{
    [Fact]
    [Trait("Spec", "R-470")]
    public void Other_outfit_state_is_short() => Assert.Equal("Dans un autre ensemble", Loc.Get(Language.French, Text.PieceInOtherSet));

    [Fact]
    [Trait("Spec", "R-471")]
    public void New_kinds_are_appended()
        => Assert.Equal([15, 16, 17, 18, 19, 20], new[] { CollectibleKind.Barding, CollectibleKind.Leve, CollectibleKind.Dungeon, CollectibleKind.Raid, CollectibleKind.Weapon, CollectibleKind.Tool }.Select(k => (int)k));

    [Fact]
    [Trait("Spec", "R-472")]
    public void Barding_item_is_found()
        => Assert.Equal(6020u, ItemUnlocks.Build([new ItemUnlockRow(6020, 1013, 2, 0)], new Dictionary<uint, IReadOnlyList<uint>>(), new Dictionary<uint, uint>())[(CollectibleKind.Barding, 2)]);

    [Fact]
    [Trait("Spec", "R-475")]
    public void Company_facet_selects_one_any_or_none()
    {
        var c = F44Data.Build(F44Data.Leve(1), F44Data.Leve(2, 13), F44Data.Leve(3, 14), F44Data.Leve(4, 15));
        Assert.Equal([2u], F44Data.Ids(c, Leves.CompanyFacet, "1"));
        Assert.Equal([2u, 3u, 4u], F44Data.Ids(c, Leves.CompanyFacet, Leves.AnyCompany));
        Assert.Equal([1u], F44Data.Ids(c, Leves.CompanyFacet, Leves.NoCompany));
        Assert.Equal(5, c.Facets.Single(f => f.Id == Leves.CompanyFacet).Options.Count); // "Sans allégeance" (0) is not one
    }

    [Fact]
    [Trait("Spec", "R-475")]
    public void Regions_follow_the_expansions()
    {
        var c = F44Data.Build(F44Data.Leve(1, region: "Hingashi", expansion: 2), F44Data.Leve(2, region: "Thanalan"), F44Data.Leve(3, region: "Coerthas", expansion: 1), F44Data.Leve(4, region: "Coerthas"));
        Assert.Equal(["Coerthas", "Thanalan", "Hingashi"], c.Facets.Single(f => f.Id == Leves.RegionFacet).Options.Select(o => o.Key));
    }

    [Fact]
    [Trait("Spec", "R-473")]
    public void Source_expansion_and_order()
    {
        var c = F44Data.Build(F44Data.Leve(9, level: 1), F44Data.Leve(2, level: 50, expansion: 1));
        Assert.Equal(new SetSource("Carpenter", "Limsa, Niv. 1"), c.Sources.For(9).Single());
        Assert.Equal("3.0", c.Patches[2]);
        Assert.True(c.Rows.Single(r => r.Id == 9).Order < c.Rows.Single(r => r.Id == 2).Order);
    }

    [Property]
    [Trait("Spec", "R-474")]
    public bool Facets_only_narrow(byte[] types, byte pick)
    {
        var c = F44Data.Build([.. (types ?? []).Select((t, i) => F44Data.Leve((uint)i + 1, (uint)(t % 16), level: t))]);
        var company = F44Data.Choose(Leves.CompanyFacet, ((pick % 3) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        var both = new Dictionary<string, string>(company) { [Leves.RegionFacet] = "Noscea" };
        return c.Rows.All(r => !Facets.Matches(c.Facets, both, r.Id) || Facets.Matches(c.Facets, company, r.Id))
               && c.Rows.All(r => Facets.Matches(c.Facets, new Dictionary<string, string>(), r.Id));
    }
}

[Trait("Feature", "F44")]
[Trait("Category", "Adversarial")]
public sealed class F44AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-474")]
    public void Stale_choice_counts_as_all()
    {
        var c = F44Data.Build(F44Data.Leve(1));
        Assert.Equal([1u], F44Data.Ids(c, Leves.RegionFacet, "Atlantis"));
        Assert.False(Facets.Active(c.Facets, F44Data.Choose(Leves.RegionFacet, "Atlantis")));
        Assert.True(Facets.Active(c.Facets, F44Data.Choose(Leves.RegionFacet, "Noscea")));
    }

    [Fact]
    [Trait("Spec", "R-474")]
    public void Unknown_item_is_in_no_facet()
        => Assert.False(Facets.Matches(F44Data.Build(F44Data.Leve(1)).Facets, F44Data.Choose(Leves.RegionFacet, "Noscea"), 999));

    [Fact]
    [Trait("Spec", "R-473")]
    public void Nameless_zero_and_duplicate_rows_are_dropped()
        => Assert.Equal([1u], F44Data.Build(F44Data.Leve(0), F44Data.Leve(1), F44Data.Leve(1, 13), F44Data.Leve(2, name: "  ")).Rows.Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-475")]
    public void Leve_without_region_or_level_stays_listed_but_in_no_option()
    {
        var c = F44Data.Build(F44Data.Leve(1, region: null, level: 0, expansion: null));
        Assert.Single(c.Rows);
        Assert.Empty(c.Facets.Single(f => f.Id == Leves.RegionFacet).Options);
        Assert.False(c.Patches.ContainsKey(1));
    }

    [Theory]
    [InlineData(12u, 0u)]
    [InlineData(13u, 1u)]
    [InlineData(15u, 3u)]
    [InlineData(16u, 0u)]
    [InlineData(uint.MaxValue, 0u)]
    [Trait("Spec", "R-475")]
    public void Company_bounds(uint type, uint company) => Assert.Equal(company, Leves.CompanyOf(type));

    [Fact]
    [Trait("Spec", "R-477")]
    public void State_labels_exist_only_for_activities()
    {
        Assert.Equal(Text.StatusToDo, DisplayRows.StatusLabel(CollectibleKind.Leve, RowStatus.Missing));
        Assert.Equal(Text.StatusLocked, DisplayRows.StatusLabel(CollectibleKind.Raid, RowStatus.Missing));
        Assert.Equal(Text.StatusUnlocked, DisplayRows.StatusLabel(CollectibleKind.Dungeon, RowStatus.Available));
        Assert.Null(DisplayRows.StatusLabel(CollectibleKind.Minion, RowStatus.Owned));
        Assert.Null(DisplayRows.StatusLabel(CollectibleKind.Raid, RowStatus.Unknown));
    }
}

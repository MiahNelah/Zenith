using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F90")]
public sealed class F90Tests
{
    private static readonly IReadOnlyDictionary<uint, IReadOnlyList<string>> None = new Dictionary<uint, IReadOnlyList<string>>();
    private static readonly ListColumn Own = new(ListColumnKind.Cell, Text.ColumnSource, 90f);
    private static readonly ListColumn Extra = new(ListColumnKind.Cell, Text.ColumnPatch, 50f) { Optional = true };

    private static Facet Job(params (uint Id, string[] Keys)[] values)
        => new("job", Text.FacetJob, [new("a", "Barde"), new("b", "Mage"), new("*", "Tous")], values.ToDictionary(v => v.Id, v => (IReadOnlyList<string>)v.Keys)) { NotGroup = "*" };

    private static OptionalFacts Facts(IReadOnlyList<Facet>? facets = null, ItemProperties? item = null, string? patch = "7.1", string? expansion = "Dawntrail")
        => new(facets ?? [], _ => expansion, _ => patch, _ => item, CultureInfo.InvariantCulture);

    private static IReadOnlyList<ListCell> Offered(CollectibleKind kind, OptionalFacts facts, string? type = null) => ColumnChoices.Optional(kind, RowCells.Of(kind), facts, [1, 2], type);

    private static string[] Ids(IEnumerable<ListCell> cells) => [.. cells.Select(c => c.Column.Id)];

    private static string Value(ListCell cell, uint id) => cell.Value(new RowFacts([], null, c => c, s => s.Label) { Id = id });

    [Fact]
    [Trait("Spec", "R-910")]
    public void The_filters_window_has_no_columns()
        => Assert.Equal([OptionPage.Filters, OptionPage.Properties, OptionPage.Sources], OptionPages.Of(false, 1, 1));

    [Theory]
    [Trait("Spec", "R-913")]
    [Trait("Category", "Adversarial")]
    [InlineData(4, new[] { OptionPage.Columns })]
    [InlineData(0, new OptionPage[0])]
    [InlineData(-1, new OptionPage[0])]
    public void The_columns_are_a_category_of_the_settings(int columns, OptionPage[] expected)
        => Assert.Equal(expected, OptionPages.Settings(columns));

    [Fact]
    [Trait("Spec", "R-912")]
    public void A_choice_is_kept_only_when_it_differs()
    {
        var saved = new Dictionary<string, bool>();
        Assert.True(ColumnChoices.Shown(Own, saved));
        Assert.False(ColumnChoices.Shown(Extra, saved));
        ColumnChoices.Set(saved, Own, false);
        ColumnChoices.Set(saved, Extra, true);
        Assert.False(ColumnChoices.Shown(Own, saved));
        Assert.True(ColumnChoices.Shown(Extra, saved));
        ColumnChoices.Set(saved, Own, true);
        ColumnChoices.Set(saved, Extra, false);
        Assert.Empty(saved);
    }

    [Fact]
    [Trait("Spec", "R-912")]
    [Trait("Category", "Adversarial")]
    public void Nothing_saved_or_an_unknown_column_changes_nothing()
    {
        Assert.True(ColumnChoices.Shown(Own, null));
        Assert.False(ColumnChoices.Shown(Extra, null));
        Assert.True(ColumnChoices.Shown(Own, new Dictionary<string, bool> { ["gone"] = false }));
    }

    [Fact]
    [Trait("Spec", "R-911")]
    public void A_tab_offers_what_its_lines_have()
    {
        var offered = Offered(CollectibleKind.Mount, Facts(item: new ItemProperties(ItemTraits.None, Level: 5, Price: 12000)));
        Assert.Equal([nameof(Text.NativeExpansion), nameof(Text.ColumnPatch), nameof(Text.ColumnItemLevel), nameof(Text.ColumnSellPrice)], Ids(offered));
        Assert.Equal(["Dawntrail", "7.1", "5", "12,000"], offered.Select(c => Value(c, 1)));
        Assert.All(offered, c => Assert.True(c.Column.Optional));
    }

    [Fact]
    [Trait("Spec", "R-911")]
    public void A_filter_becomes_a_column()
    {
        var cell = Offered(CollectibleKind.Weapon, Facts([Job((1, ["a", "b", "*"]), (2, []))])).Single(c => c.Column.Id == "job");
        Assert.Equal("Barde, Mage", Value(cell, 1));
        Assert.Equal(string.Empty, Value(cell, 2));
        Assert.Equal("job", cell.Column.Group);
    }

    [Fact]
    [Trait("Spec", "R-911")]
    [Trait("Category", "Adversarial")]
    public void No_column_twice()
    {
        var facts = Facts([Job((1, ["a"]))], new ItemProperties(ItemTraits.None, Level: 5));
        Assert.DoesNotContain(nameof(Text.NativeExpansion), Ids(Offered(CollectibleKind.Quest, facts)));
        Assert.DoesNotContain(nameof(Text.ColumnItemLevel), Ids(Offered(CollectibleKind.Weapon, facts)));
        Assert.DoesNotContain("job", Ids(Offered(CollectibleKind.Leve, facts))); // the leve's class
        Facet Named(string id) => new(id, Text.FacetRegion, [new("a", "x")], new Dictionary<uint, IReadOnlyList<string>> { [1] = ["a"] });
        Assert.DoesNotContain(FacetBuilder.RegionFacet, Ids(Offered(CollectibleKind.Vista, Facts([Named(FacetBuilder.RegionFacet)]))));
        Assert.DoesNotContain(Origins.OriginFacet, Ids(Offered(CollectibleKind.Misc, Facts([Named(Origins.OriginFacet)]))));
        Assert.DoesNotContain("job", Ids(Offered(CollectibleKind.Craft, facts, "job"))); // the type column
    }

    [Fact]
    [Trait("Spec", "R-911")]
    [Trait("Category", "Adversarial")]
    public void An_empty_column_is_not_offered()
        => Assert.Empty(Offered(CollectibleKind.Mount, Facts([Job((9, ["a"]))], new ItemProperties(ItemTraits.None), null, " ")));

    [Fact]
    [Trait("Spec", "R-911")]
    [Trait("Category", "Adversarial")]
    public void A_guessed_patch_is_not_shown()
    {
        Assert.DoesNotContain(nameof(Text.ColumnPatch), Ids(Offered(CollectibleKind.Weapon, Facts())));
        Assert.DoesNotContain(nameof(Text.ColumnPatch), Ids(Offered(CollectibleKind.Fish, Facts())));
    }

    [Fact]
    [Trait("Spec", "R-915")]
    [Trait("Category", "Adversarial")]
    public void A_property_is_a_tick_a_cross_or_nothing()
    {
        IReadOnlyDictionary<uint, ItemProperties> items = new Dictionary<uint, ItemProperties> { [1] = new(ItemTraits.Dye), [2] = new(ItemTraits.None) };
        var facets = ItemFilters.Build([1, 2, 3], id => id == 3 ? 0u : id, items, new Dictionary<int, string>(), Language.French);
        var cell = Offered(CollectibleKind.Mount, Facts(facets)).Single(c => c.Column.Id == ItemFilters.IdOf(ItemTraits.Dye));
        Assert.True(cell.Column.Answer);
        Assert.Equal([ItemFilters.Yes, ItemFilters.No, string.Empty], new uint[] { 1, 2, 3 }.Select(id => Value(cell, id)));
    }

    [Fact]
    [Trait("Spec", "R-915")]
    [Trait("Category", "Adversarial")]
    public void Being_in_an_outfit_is_an_answer_a_job_is_not()
    {
        var outfit = new Facet(Armours.OutfitFacet, Text.FacetOutfit, [new(Armours.InOutfit, "Dans une tenue"), new(Armours.NoOutfit, "Hors tenue")],
            new Dictionary<uint, IReadOnlyList<string>> { [1] = [Armours.InOutfit], [2] = [Armours.NoOutfit] });
        var offered = Offered(CollectibleKind.Armour, Facts([outfit, Job((1, ["a"]))]));
        var cell = offered.Single(c => c.Column.Id == Armours.OutfitFacet);
        Assert.True(cell.Column.Answer);
        Assert.Equal([ItemFilters.Yes, ItemFilters.No, string.Empty], new uint[] { 1, 2, 3 }.Select(id => Value(cell, id)));
        Assert.False(offered.Single(c => c.Column.Id == "job").Column.Answer);
    }

    [Theory]
    [Trait("Spec", "R-911")]
    [Trait("Category", "Adversarial")]
    [InlineData(Weapons.LevelFacet)]
    [InlineData(Fates.LootFacet)]
    [InlineData(ItemFilters.ItemLevel)]
    public void Bands_and_loot_have_no_column(string id)
        => Assert.DoesNotContain(id, Ids(Offered(CollectibleKind.Mount, Facts([new Facet(id, Text.FacetJob, [new("a", "x")], new Dictionary<uint, IReadOnlyList<string>> { [1] = ["a"] })]))));

    [Fact]
    [Trait("Spec", "R-914")]
    public void Hiding_a_column_moves_the_cells_of_the_next()
    {
        var chosen = ColumnChoices.Chosen(RowCells.Of(CollectibleKind.Leve), new Dictionary<string, bool> { [nameof(Text.InfoPlace)] = false });
        Assert.Equal([nameof(Text.ColumnClass), nameof(Text.InfoLevel)], Ids(chosen));
        Assert.Equal([0, 1], chosen.Select(c => c.Column.Cell));
    }

    [Property]
    [Trait("Spec", "R-914")]
    public bool The_cells_follow_the_shown_columns(byte kind, bool[] on)
    {
        var kinds = Enum.GetValues<CollectibleKind>();
        IReadOnlyList<ListCell> all = [.. RowCells.Of(kinds[kind % kinds.Length]), .. Offered(CollectibleKind.Mount, Facts())];
        var saved = new Dictionary<string, bool>();
        foreach (var (cell, shown) in all.Zip(on))
        {
            ColumnChoices.Set(saved, cell.Column, shown);
        }

        var chosen = ColumnChoices.Chosen(all, saved);
        return chosen.Select((c, i) => c.Column.Cell == i).All(x => x) && Ids(chosen).SequenceEqual(all.Where(c => ColumnChoices.Shown(c.Column, saved)).Select(c => c.Column.Id));
    }
}

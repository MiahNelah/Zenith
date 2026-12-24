using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F94")]
public sealed class F94Tests
{
    private static readonly SortColumns Plain = new(id => id == 9 ? null : (int)id % 3);

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private static RowFacts Row(uint id, params SetSource[] sources) => new(sources, null, c => c, s => s.Label) { Id = id };

    private static SetSource Source(int level = 0, int itemLevel = 0, int stars = 0, string category = "c") => new(category, "x") { Facts = new SourceFacts { Level = level, ItemLevel = itemLevel, Stars = stars } };

    private static IReadOnlyList<ListCell> Offered(CollectibleKind kind, uint[] ids, IReadOnlyList<Facet>? facets = null, Func<uint, ItemProperties?>? item = null, Func<uint, string?>? patch = null)
    {
        var own = RowCells.Of(kind);
        var facts = new OptionalFacts(facets ?? [], id => $"E{id % 3}", patch ?? (_ => null), item ?? (_ => null), French);
        return RowSorts.Choices([.. own, .. ColumnChoices.Optional(kind, own, facts, ids)], Plain, true);
    }

    private static uint[] Sorted(IReadOnlyList<ListCell> cells, string column, bool descending, params RowFacts[] rows)
        => [.. RowSorts.Apply(rows, cells.Single(c => c.Column.Id == column), descending, r => r).Select(r => r.Id)];

    [Fact]
    [Trait("Spec", "R-950")]
    public void Every_column_can_sort()
    {
        var cells = RowCells.Of(CollectibleKind.Dungeon);
        var common = new SortColumns(_ => null, _ => "t", Text.ColumnSlot, true, true);
        Assert.Equal(
            [nameof(Text.ColumnSlot), nameof(Text.ColumnPoints), nameof(Text.ColumnStatus), nameof(Text.ColumnFadedCopy), .. cells.Select(c => c.Column.Id)],
            RowSorts.Choices(cells, common, true).Select(c => c.Column.Id));
    }

    [Fact]
    [Trait("Spec", "R-950")]
    [Trait("Category", "Adversarial")]
    public void A_tab_not_followed_does_not_sort_by_state()
        => Assert.Equal(
            [nameof(Text.FacetType), nameof(Text.InfoLevel)],
            RowSorts.Choices(RowCells.Of(CollectibleKind.Dungeon), Plain with { Restoration = true }, false).Select(c => c.Column.Id));

    [Theory]
    [Trait("Spec", "R-951")]
    [Trait("Category", "Adversarial")]
    [InlineData(false, new uint[] { 2, 3, 1 })]
    [InlineData(true, new uint[] { 1, 3, 2 })]
    public void Numbers_sort_by_value_whatever_their_text(bool descending, uint[] expected)
    {
        var prices = Offered(CollectibleKind.Mount, [1, 2, 3], item: id => new ItemProperties(ItemTraits.None, Price: id switch { 1 => 12000, 2 => 90, _ => 1500 }));
        Assert.Equal(expected, Sorted(prices, nameof(Text.ColumnSellPrice), descending, Row(1), Row(2), Row(3)));
        var levels = RowCells.Of(CollectibleKind.Weapon);
        Assert.Equal(expected, Sorted(levels, nameof(Text.ColumnItemLevel), descending, Row(1, Source(itemLevel: 700)), Row(2, Source(itemLevel: 5)), Row(3, Source(itemLevel: 60))));
    }

    [Fact]
    [Trait("Spec", "R-951")]
    [Trait("Category", "Adversarial")]
    public void Stars_only_break_a_tie_of_level()
        => Assert.Equal([3u, 1u, 2u], Sorted(RowCells.Of(CollectibleKind.Craft), nameof(Text.InfoLevel), false, Row(1, Source(90)), Row(2, Source(90, stars: 2)), Row(3, Source(9, stars: 4))));

    [Fact]
    [Trait("Spec", "R-951")]
    public void Patches_sort_by_version()
    {
        string[] patches = ["", "7.1", "6.55", "7.05", "10.0"];
        Assert.Equal([2u, 3u, 1u, 4u], Sorted(Offered(CollectibleKind.Mount, [1], patch: id => patches[id]), nameof(Text.ColumnPatch), false, Row(1), Row(2), Row(3), Row(4)));
    }

    [Theory]
    [Trait("Spec", "R-951")]
    [Trait("Category", "Adversarial")]
    [InlineData(CollectibleKind.Mount)]
    [InlineData(CollectibleKind.Quest)] // its own column
    public void Expansions_sort_by_rank(CollectibleKind kind)
        => Assert.Equal([3u, 1u, 2u, 9u], Sorted(Offered(kind, [1, 2, 3]), nameof(Text.NativeExpansion), false, Row(9), Row(2), Row(1), Row(3)));

    [Fact]
    [Trait("Spec", "R-951")]
    public void Filters_sort_in_the_order_of_their_choices()
    {
        var rarity = new Facet("rarity", Text.FacetRarity, [new("1", "Commun"), new("2", "Atypique")], new Dictionary<uint, IReadOnlyList<string>> { [1] = ["2"], [2] = ["1"], [3] = ["2", "1"], [4] = [] });
        Assert.Equal([2u, 3u, 1u, 4u], Sorted(Offered(CollectibleKind.Mount, [1, 2], [rarity]), "rarity", false, Row(4), Row(1), Row(2), Row(3)));
    }

    [Fact]
    [Trait("Spec", "R-951")]
    public void Yes_comes_before_no_and_no_answer_last()
    {
        IReadOnlyDictionary<uint, ItemProperties> items = new Dictionary<uint, ItemProperties> { [1] = new(ItemTraits.None), [2] = new(ItemTraits.Dye) };
        var facets = ItemFilters.Build([1, 2, 3], id => id == 3 ? 0u : id, items, new Dictionary<int, string>(), Language.French);
        var cells = Offered(CollectibleKind.Mount, [1, 2], facets);
        Assert.Equal([2u, 1u, 3u], Sorted(cells, ItemFilters.IdOf(ItemTraits.Dye), false, Row(3), Row(1), Row(2)));
        Assert.Equal([1u, 2u, 3u], Sorted(cells, ItemFilters.IdOf(ItemTraits.Dye), true, Row(3), Row(1), Row(2)));
    }

    [Fact]
    [Trait("Spec", "R-951")]
    public void States_and_points()
    {
        var cells = RowSorts.Choices([], Plain with { Points = true }, true);
        RowFacts[] rows = [Row(1) with { Status = RowStatus.Unknown, Points = 5 }, Row(2) with { Status = RowStatus.Missing, Points = 10 }, Row(3) with { Status = RowStatus.Available }, Row(4) with { Status = RowStatus.Owned, Points = 20 }];
        Assert.Equal([4u, 3u, 2u, 1u], Sorted(cells, nameof(Text.ColumnStatus), false, rows));
        Assert.Equal([4u, 2u, 1u, 3u], Sorted(cells, nameof(Text.ColumnPoints), true, rows));
    }

    [Fact]
    [Trait("Spec", "R-951")]
    [Trait("Category", "Adversarial")]
    public void Texts_ignore_case_and_accents()
        => Assert.Equal([3u, 1u, 2u], Sorted(RowCells.Of(CollectibleKind.Mount), nameof(Text.ColumnSource), false, Row(1, Source(category: "échange")), Row(2, Source(category: "Zone")), Row(3, Source(category: "Boss"))));

    [Property]
    [Trait("Spec", "R-952")]
    [Trait("Category", "Adversarial")]
    public bool Nothing_is_lost_and_what_has_no_value_is_last(byte[] levels, bool descending)
    {
        RowFacts[] rows = [.. levels.Select((l, i) => Row((uint)i + 1, Source(l % 4)))]; // 0: nothing
        var sorted = Sorted(RowCells.Of(CollectibleKind.Fate), nameof(Text.InfoLevel), descending, rows);
        int Of(uint id) => levels[id - 1] % 4;
        return sorted.Order().SequenceEqual(rows.Select(r => r.Id))
               && sorted.Zip(sorted.Skip(1)).All(p => Of(p.First) == Of(p.Second) ? p.First < p.Second // the order given
                   : Of(p.Second) == 0 || (Of(p.First) != 0 && Of(p.First) < Of(p.Second) != descending));
    }

    [Theory]
    [Trait("Spec", "R-950")]
    [InlineData(false, new uint[] { 1, 3, 2 })]
    [InlineData(true, new uint[] { 2, 3, 1 })]
    public void A_list_follows_a_column_it_does_not_show(bool descending, uint[] expected)
    {
        IReadOnlyList<Collectible> catalog = [.. new uint[] { 1, 2, 3 }.Select(id => new Collectible(CollectibleKind.Fate, id, $"N{id}", 1, (int)id, 0, [id]))];
        var view = CollectibleViewBuilder.Build(catalog, null, new SourceMetadata(new Dictionary<uint, IReadOnlyList<SetSource>> { [1] = [Source(8)], [2] = [Source(70)], [3] = [Source(50)] }));
        var by = RowCells.Of(CollectibleKind.Fate).Single(c => c.Column.Id == nameof(Text.InfoLevel));
        var rows = DisplayRows.Items(view, new CollectibleQuery(Sort: CollectibleSort.Id, Descending: true), s => s.Label, Language.French, new ItemRowOptions { SortBy = by, SortDescending = descending });
        Assert.Equal(expected, rows.Select(r => r.Id));
        Assert.All(rows, r => Assert.Empty(r.Cells));
    }
}

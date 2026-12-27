using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using Zenith.Core.Sources;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F176")]
public sealed class F176Tests
{
    private static readonly Dictionary<uint, ItemProperties> Whole = new()
    {
        [1] = new(ItemTraits.Armoire, 1, -1, 1) { Wear = 1 },
        [2] = new(ItemTraits.Dye, 2, -1, 690) { Wear = 99 },
        [3] = new(ItemTraits.None, 3, -1, 160) { Wear = 60 },
    };

    private static ItemProperties? WholeOf(uint id) => Whole.TryGetValue(id, out var known) ? known : null;

    private static IReadOnlyList<ListCell> Own() => OutfitCells.Own(id => id == 2 ? " FCH " : null, WholeOf);

    private static RowFacts Facts(uint id, params SetSource[] sources) => new(sources, null, c => c, s => s.Label) { Id = id };

    private static IReadOnlyList<Facet> More() => OutfitFacets.More([(1, ["Shop", "Quest"], SetGender.Unisex), (2, ["Dungeon"], SetGender.Male), (3, [], SetGender.Unisex)], Whole, c => $"<{c}>", Language.French);

    private static IReadOnlyList<string> Headings(IReadOnlyDictionary<string, bool>? saved = null, bool state = true, string grouping = Groupings.None)
        => [.. OutfitCells.Columns(ColumnChoices.Chosen(Own(), saved), saved, state, grouping).Select(c => c.Title(Language.French))];

    [Fact]
    [Trait("Spec", "R-1660")]
    public void Columns_shown_at_first() => Assert.Equal(["Tenue", "Pièces", "Source", "Métier", "Niveau", "Niv. objet", "État"], Headings());

    [Fact]
    [Trait("Spec", "R-1660")]
    public void An_outfit_fills_its_cells()
        => Assert.Equal(["Dungeon", "FCH", "99", "690", "Le Donjon"], RowCells.Values(Own(), Facts(2, new SetSource("Dungeon", "Le Donjon"))));

    [Fact]
    [Trait("Spec", "R-1660")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_outfit_has_empty_cells() => Assert.All(RowCells.Values(Own(), Facts(99)), c => Assert.Equal(string.Empty, c));

    [Fact]
    [Trait("Spec", "R-1660")]
    [Trait("Category", "Adversarial")]
    public void Every_column_can_be_hidden_but_the_name()
    {
        var saved = new Dictionary<string, bool>();
        foreach (var column in OutfitColumns.Sets.Skip(1).Concat(Own().Select(c => c.Column)))
        {
            ColumnChoices.Set(saved, column, false);
        }

        Assert.Equal(["Tenue"], Headings(saved));
    }

    [Fact]
    [Trait("Spec", "R-1660")]
    [Trait("Category", "Adversarial")]
    public void Every_column_is_saved_under_its_own_name()
    {
        var own = Own();
        var facts = new OptionalFacts([.. OutfitFacets.Build([(1, ["Moine"], 1), (2, ["Paladin"], 99), (3, [], 60)], ["Paladin", "Moine"]), .. More()], _ => "x", _ => "7.0", WholeOf, System.Globalization.CultureInfo.InvariantCulture);
        var all = own.Concat(ColumnChoices.Optional(true, false, own, facts, [1, 2, 3])).Select(c => c.Column.Id).Concat(OutfitColumns.Sets.Select(c => c.Id)).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.Contains(ItemFilters.IdOf(ItemTraits.Armoire), all);
        Assert.Contains(OutfitFacets.GenderFacet, all);
        Assert.DoesNotContain(OutfitFacets.SourceFacet, all); // already a column of its own
    }

    [Fact]
    [Trait("Spec", "R-1663")]
    [Trait("Category", "Adversarial")]
    public void The_grouping_is_not_repeated_in_a_column()
    {
        Assert.DoesNotContain("Métier", Headings(grouping: FacetBuilder.JobFacet));
        Assert.DoesNotContain("Source", Headings(grouping: OutfitFacets.SourceFacet));
        Assert.DoesNotContain("État", Headings(grouping: Groupings.State));
        Assert.DoesNotContain("État", Headings(state: false));
    }

    [Fact]
    [Trait("Spec", "R-1663")]
    public void Levels_sort_as_numbers_and_what_is_unknown_stays_last()
    {
        var level = RowSorts.Choices(Own(), new SortColumns(_ => null), false).Single(c => c.Column.Heading == Text.InfoLevel);
        Assert.Equal([1u, 3, 2, 9], RowSorts.Apply<uint>([9, 2, 1, 3], level, false, id => Facts(id)));
        Assert.Equal([2u, 3, 1, 9], RowSorts.Apply<uint>([9, 2, 1, 3], level, true, id => Facts(id)));
    }

    [Fact]
    [Trait("Spec", "R-1661")]
    public void An_outfit_goes_in_the_armoire_when_all_its_pieces_do()
    {
        var both = OutfitFacets.Whole([new(ItemTraits.Armoire | ItemTraits.Dye, 1, 0, 10) { Wear = 5 }, new(ItemTraits.Armoire, 3, 2, 7) { Wear = 9 }])!.Value;
        Assert.Equal((ItemTraits.Armoire | ItemTraits.Dye, 3, 10, 9), (both.Traits, both.Rarity, both.Level, both.Wear)); // one dyed piece is enough
        Assert.Equal(ItemTraits.None, OutfitFacets.Whole([new(ItemTraits.Armoire), new(ItemTraits.None)])!.Value.Traits);
    }

    [Fact]
    [Trait("Spec", "R-1661")]
    [Trait("Category", "Adversarial")]
    public void Nothing_is_said_of_an_outfit_without_piece() => Assert.Null(OutfitFacets.Whole([]));

    [Fact]
    [Trait("Spec", "R-1662")]
    public void Filters_and_groupings()
    {
        var facets = More();
        Assert.True(facets.Single(f => f.Id == OutfitFacets.SourceFacet).GroupOnly); // the window already filters the sources
        Assert.Equal(["Tous", "Homme"], facets.Single(f => f.Id == OutfitFacets.GenderFacet).Options.Select(o => o.Label));
        Assert.True(Facets.Matches(facets, new Dictionary<string, string> { [OutfitFacets.GenderFacet] = nameof(SetGender.Male) }, 2));
        Assert.False(Facets.Matches(facets, new Dictionary<string, string> { [ItemFilters.IdOf(ItemTraits.Armoire)] = ItemFilters.Yes }, 2));
        Assert.Contains(OutfitFacets.SourceFacet, Groupings.For(facets, false, true));
        Assert.Contains(ItemFilters.ItemLevel, Groupings.For(facets, false, true));
        Assert.DoesNotContain(ItemFilters.IdOf(ItemTraits.Armoire), Groupings.For(facets, false, true));
    }

    [Fact]
    [Trait("Spec", "R-1662")]
    [Trait("Category", "Adversarial")]
    public void Item_levels_group_the_outfits()
        => Assert.Equal(["1–49 (1)", "a", "650–699 (1)", "b"], Groupings.Sets(
            [new SetRow(1, 0, "a", "", 0, CompletionState.Complete, WishState.None), new SetRow(2, 0, "b", "", 0, CompletionState.Complete, WishState.None)],
            More().Single(f => f.Id == ItemFilters.ItemLevel), Language.French).Select(r => r.Name));

    [Fact]
    [Trait("Spec", "R-1662")]
    [Trait("Category", "Adversarial")]
    public void A_single_gender_is_no_filter()
        => Assert.DoesNotContain(OutfitFacets.More([(1, [], SetGender.Unisex)], Whole, c => c, Language.French), f => f.Id == OutfitFacets.GenderFacet);

    [Fact]
    [Trait("Spec", "R-1664")]
    public void The_sheet_tells_the_levels_and_the_dyes_of_each_piece()
    {
        var entry = OutfitData.Set(1, "Tenue", false, OutfitData.Piece(10, PieceState.Missing), OutfitData.Piece(11, PieceState.Missing));
        ItemProperties? Of(uint id) => id == 10 ? new ItemProperties(ItemTraits.Dye | ItemTraits.TwoDyes, 1, 0, 690) { Wear = 99 } : null;
        var rows = OutfitSheet.Pieces("Tenue", OutfitRows.Pieces(entry, OutfitData.Icon, null, Of), true, Language.French);
        Assert.Equal(["Pièce", "Emplacement", "Niveau", "Niv. objet", "Teintures", "État"], rows[1].Cells!.Select(c => c.Text));
        Assert.Equal(["99", "690", "2"], rows[2].Cells!.Skip(2).Take(3).Select(c => c.Text));
        Assert.All(rows[3].Cells!.Skip(2).Take(3), c => Assert.Equal(string.Empty, c.Text));
    }

    [Property]
    [Trait("Spec", "I-1660")]
    [Trait("Category", "Adversarial")]
    public bool Sorting_neither_adds_nor_loses_an_outfit(byte[] ids, byte column, bool descending)
    {
        var cells = RowSorts.Choices(Own(), new SortColumns(_ => null), false);
        uint[] rows = [.. (ids ?? []).Select(i => (uint)i % 5)];
        return RowSorts.Apply(rows, cells[column % cells.Count], descending, id => Facts(id)).Order().SequenceEqual(rows.Order());
    }
}

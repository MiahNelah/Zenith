using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F87")]
public sealed class F87Tests
{
    private static readonly Dictionary<int, string> Waters = new() { [1] = "Eau douce", [2] = "Eau de mer" };

    private static float Six(string text) => text.Length * 6f;

    private static IReadOnlyList<Facet> Build(params (uint Item, ItemProperties Properties)[] items)
        => ItemFilters.Build(items.Select(i => i.Item), id => id, items.DistinctBy(i => i.Item).ToDictionary(i => i.Item, i => i.Properties), Waters, Language.French);

    private static uint[] Kept(IReadOnlyList<Facet> facets, uint[] ids, params (string Facet, string Key)[] chosen)
        => [.. ids.Where(id => Facets.Matches(facets, chosen.ToDictionary(c => c.Facet, c => c.Key), id))];

    [Theory]
    [Trait("Spec", "R-880")]
    [InlineData("Fits: Game Masters", true)]
    [InlineData("  Fits: Game Masters\n", true)]
    [InlineData("A book about Game Masters", false)]
    [InlineData("Fits: All ♂", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_what_the_game_reserves_is_reserved(string? description, bool reserved) => Assert.Equal(reserved, ItemFilters.Reserved(description));

    [Theory]
    [Trait("Spec", "R-881")]
    [InlineData(OriginKind.Craft, "Artisanat", "Métier")]
    [InlineData(OriginKind.Quest, "Quête", "Quête")]
    public void Crafts_and_quests_are_laid_out_as_leves(OriginKind kind, string title, string heading)
    {
        var rows = F64Data.Rows(F64Data.Way(kind, "Tannerie") with { Second = "50", Icon = 9 });
        var leve = F64Data.Rows(F64Data.Way(OriginKind.Leve, "Tannerie") with { Second = "50", Icon = 9 });
        Assert.Equal(title, rows[1].Label);
        Assert.Equal([heading, "Niveau"], rows[1].Cells!.Select(c => c.Text));
        Assert.Equal(leve[2].Cells, rows[2].Cells);
    }

    [Fact]
    [Trait("Spec", "R-882")]
    public void The_book_of_a_recipe_is_an_item()
    {
        var facts = new RecipeFacts(F63Data.Item(1), 1, "Forgeron", [])
        {
            Book = new RecipeNeed("Forge I", 7, false) { Icon = 70 },
            Equipment = new RecipeNeed("Gants", 6) { Icon = 60 },
        };
        var rows = RecipeInfo.Rows(facts, null, Language.French);
        var book = rows.Single(r => r.Value == "Forge I");
        Assert.Equal((70u, 7u, "Forge I", false, new InfoTarget(InfoKind.Item, 7)), (book.Icon, book.ItemId, book.Name, book.Met, book.Inside));
        var gloves = rows.Single(r => r.Value == "Gants");
        Assert.Equal((60u, 6u, new InfoTarget(InfoKind.Item, 6)), (gloves.Icon, gloves.ItemId, gloves.Inside));
    }

    [Fact]
    [Trait("Spec", "R-882")]
    public void So_is_the_book_of_a_fish()
    {
        var names = new FishNames(i => F63Data.Item(i), _ => false, _ => null, _ => null);
        var row = FishInfo.Rows(new FishFacts(F63Data.Item(1), new FishGuide()) { Book = new RecipeNeed("Légendes", 50, true) { Icon = 5 } }, names, Language.French).Single(r => r.Value == "Légendes");
        Assert.Equal((5u, 50u, new InfoTarget(InfoKind.Item, 50)), (row.Icon, row.ItemId, row.Inside));
    }

    [Fact]
    [Trait("Spec", "R-882")]
    [Trait("Category", "Adversarial")]
    public void A_book_without_item_leads_nowhere()
    {
        var row = RecipeInfo.Rows(new RecipeFacts(F63Data.Item(1), 1, "Forgeron", []) { Book = new RecipeNeed("Forge I") }, null, Language.French).Single(r => r.Value == "Forge I");
        Assert.Equal((0u, 0u, (InfoTarget?)null), (row.Icon, row.ItemId, row.Inside));
    }

    [Fact]
    [Trait("Spec", "R-883")]
    public void A_quantity_has_more_room_than_its_longest_text()
    {
        var uses = ItemUses.Delivery(new CompanyDelivery("Mineur", 5, 1234, [(60, 5, 7)]), Language.French);
        var rows = InfoTable.Fit(ItemUses.Rows(F63Data.Item(1), [.. uses], i => F63Data.Item(i), Language.French), Six, 500f);
        var quantity = rows.Where(r => r.Cells is not null).Select(r => r.Cells![1]).ToList();
        Assert.All(quantity, c => Assert.True(c.Number && c.Room >= Six("Quantité") + 4f, $"{c.Room}"));
        Assert.Contains(quantity, c => c.Text == "Quantité");
    }

    [Fact]
    [Trait("Spec", "R-884")]
    public void A_property_is_yes_no_or_whatever()
    {
        var facets = Build((1, new(ItemTraits.Desynthesis)), (2, new(ItemTraits.None)));
        var facet = facets.Single(f => f.YesNo);
        Assert.Equal((ItemFilters.IdOf(ItemTraits.Desynthesis), "Recyclable", true), (facet.Id, Loc.Get(Language.French, facet.Label), facet.FilterOnly));
        Assert.Equal([1u], Kept(facets, [1, 2], (facet.Id, ItemFilters.Yes)));
        Assert.Equal([2u], Kept(facets, [1, 2], (facet.Id, ItemFilters.No)));
        Assert.Equal([1u, 2u], Kept(facets, [1, 2]));
    }

    [Fact]
    [Trait("Spec", "R-884")]
    public void Fish_are_filtered_by_aquarium()
    {
        var facets = Build((1, new(ItemTraits.None, Aquarium: 1, Water: 1)), (2, new(ItemTraits.None, Aquarium: 4, Water: 2)), (3, new(ItemTraits.None)));
        Assert.Equal(["S", "XL"], facets.Single(f => f.Id == ItemFilters.Aquarium).Options.Select(o => o.Label));
        Assert.Equal(["Eau douce", "Eau de mer"], facets.Single(f => f.Id == ItemFilters.Water).Options.Select(o => o.Label));
        Assert.Equal([2u], Kept(facets, [1, 2, 3], (ItemFilters.Aquarium, "4")));
        Assert.Equal([], Kept(facets, [1, 2, 3], (ItemFilters.Aquarium, "4"), (ItemFilters.Water, "1")));
    }

    [Fact]
    [Trait("Spec", "R-884")]
    public void Gear_is_filtered_by_rarity_slots_and_item_level()
    {
        var facets = Build((1, new(ItemTraits.None, 1, 0, 5)), (2, new(ItemTraits.None, 4, 2, 710)), (3, new(ItemTraits.None, 1, 2, 749)));
        Assert.Equal(["Blanche", "Violette"], facets.Single(f => f.Id == ItemFilters.Rarity).Options.Select(o => o.Label));
        Assert.Equal(["0", "2"], facets.Single(f => f.Id == ItemFilters.Slots).Options.Select(o => o.Label));
        Assert.Equal(["1–49", "700–749"], facets.Single(f => f.Id == ItemFilters.ItemLevel).Options.Select(o => o.Label));
        Assert.Equal([3u], Kept(facets, [1, 2, 3], (ItemFilters.ItemLevel, "700"), (ItemFilters.Rarity, "1")));
    }

    [Fact]
    [Trait("Spec", "R-884")]
    [Trait("Category", "Adversarial")]
    public void What_every_item_answers_the_same_is_not_offered()
        => Assert.Empty(Build((1, new(ItemTraits.Repair, 1, 0, 5)), (2, new(ItemTraits.Repair, 1, 0, 40))));

    [Fact]
    [Trait("Spec", "R-884")]
    [Trait("Category", "Adversarial")]
    public void A_line_without_item_answers_neither_yes_nor_no()
    {
        var items = new Dictionary<uint, ItemProperties> { [10] = new(ItemTraits.Trade), [20] = new(ItemTraits.None) };
        var facets = ItemFilters.Build([1, 2, 3, 4], id => id switch { 1 => 10, 2 => 20, 3 => 99, _ => 0 }, items, Waters, Language.French);
        var id = ItemFilters.IdOf(ItemTraits.Trade);
        Assert.Equal([1u], Kept(facets, [1, 2, 3, 4], (id, ItemFilters.Yes)));
        Assert.Equal([2u], Kept(facets, [1, 2, 3, 4], (id, ItemFilters.No)));
    }

    [Fact]
    [Trait("Spec", "R-884")]
    [Trait("Category", "Adversarial")]
    public void No_item_no_filter() => Assert.Empty(ItemFilters.Build([1, 2], _ => 0, new Dictionary<uint, ItemProperties> { [0] = new(ItemTraits.Trade) }, Waters, Language.French));

    [Fact]
    [Trait("Spec", "R-884")]
    [Trait("Category", "Adversarial")]
    public void Unknown_values_stay_readable()
    {
        var facets = Build((1, new(ItemTraits.None, 9, Aquarium: 7, Water: 8)), (2, new(ItemTraits.None, 1)));
        Assert.All(facets.SelectMany(f => f.Options), o => Assert.False(string.IsNullOrWhiteSpace(o.Label)));
    }

    [Fact]
    [Trait("Spec", "R-884")]
    [Trait("Category", "Adversarial")]
    public void An_unknown_answer_filters_nothing() => Assert.Equal([1u, 2u], Kept(Build((1, new(ItemTraits.Dye)), (2, new(ItemTraits.None))), [1, 2], (ItemFilters.IdOf(ItemTraits.Dye), "maybe")));

    [Fact]
    [Trait("Spec", "R-884")]
    [Trait("Category", "Adversarial")]
    public void A_property_is_never_a_grouping()
        => Assert.Equal(Groupings.For([], false), Groupings.For(Build((1, new(ItemTraits.Dye, 1, 1, 1, 1, 1)), (2, new(ItemTraits.None, 2, 2, 90, 2, 2))), false));

    [Fact]
    [Trait("Spec", "R-884")]
    public void Every_property_has_a_name_in_every_language()
    {
        var all = Enum.GetValues<ItemTraits>().Where(t => t != ItemTraits.None).ToList();
        var facets = Build([(1, new(all.Aggregate((a, b) => a | b))), (2, new(ItemTraits.None))]);
        Assert.Equal(all.Count, facets.Count);
        foreach (var language in Enum.GetValues<Language>())
        {
            Assert.Equal(all.Count, facets.Select(f => Loc.Get(language, f.Label)).Where(t => t.Length > 0).Distinct().Count());
        }
    }

    [Property]
    [Trait("Spec", "R-884")]
    public bool Yes_and_no_share_the_items(int[] traits)
    {
        (uint Item, ItemProperties Properties)[] items = [.. traits.Select((t, i) => ((uint)i + 1, new ItemProperties((ItemTraits)(t & 0x7FFFF))))];
        var ids = items.Select(i => i.Item).ToArray();
        var facets = Build(items);
        return facets.All(f =>
        {
            var yes = Kept(facets, ids, (f.Id, ItemFilters.Yes));
            var no = Kept(facets, ids, (f.Id, ItemFilters.No));
            return yes.Length > 0 && no.Length > 0 && yes.Concat(no).Order().SequenceEqual(ids);
        });
    }

    [Theory]
    [Trait("Spec", "R-885")]
    [InlineData(FilterChoice.Any)]
    [InlineData(FilterChoice.Include)]
    [InlineData(FilterChoice.Exclude)]
    public void A_choice_comes_back(FilterChoice choice) => Assert.Equal((choice, choice == FilterChoice.Any), (ItemFilters.ChoiceOf(ItemFilters.KeyOf(choice)), ItemFilters.KeyOf(choice) is null));
}

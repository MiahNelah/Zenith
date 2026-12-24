using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F103")]
public sealed class F103Tests
{
    private static Collectible Roll(uint id, params uint[][] recipes) => new(CollectibleKind.Orchestrion, id, $"Rouleau {id}", 1, (int)id, 0, [id], recipes);

    private static QuestState State(RowStatus status, string roll) => new(status, status.ToString(), new WishLink("Orchestrion", 0, roll));

    [Fact]
    [Trait("Spec", "R-1050")]
    public void Each_faded_copy_knows_its_rolls()
    {
        var made = CraftRecipes.MadeFrom([Roll(1, [10]), Roll(2, [10, 11], [11]), Roll(3)]);
        Assert.Equal([10u, 11u], made.Keys.Order());
        Assert.Equal([1u, 2u], made[10]);
        Assert.Equal([2u], made[11]);
        Assert.Empty(CraftRecipes.MadeFrom([]));
    }

    [Theory]
    [Trait("Spec", "R-1050")]
    [Trait("Category", "Adversarial")]
    [InlineData(new[] { RowStatus.Owned }, 0)]
    [InlineData(new[] { RowStatus.Missing }, 0)]
    [InlineData(new[] { RowStatus.Owned, RowStatus.Missing }, 1)]
    [InlineData(new[] { RowStatus.Owned, RowStatus.Owned }, 0)]
    [InlineData(new[] { RowStatus.Unknown }, 0)] // not read, or not followed
    public void Owned_only_when_every_roll_is(RowStatus[] rolls, int expected)
    {
        var states = rolls.Select((s, i) => State(s, $"r{i}")).ToList();
        Assert.Equal(states[expected], CraftRecipes.StateOf(states));
        Assert.Equal(states[expected], CraftRecipes.StateOf([null, .. states]));
    }

    [Fact]
    [Trait("Spec", "R-1050")]
    [Trait("Category", "Adversarial")]
    public void An_item_that_makes_no_roll_has_no_state() => Assert.Null(CraftRecipes.StateOf([null]));

    private static GearFacts Piece(bool armoire, bool dresser, params GearFigure[] figures) => new(50, 90, figures) { Storage = (armoire, dresser) };

    [Fact]
    [Trait("Spec", "R-1051")]
    public void The_page_tells_where_a_piece_can_be_stored()
    {
        var row = GearInfo.Rows(Piece(true, false, new GearFigure("Défense", 12)), Language.French)[^1];
        Assert.Equal(("Bahut", "Oui", "Coiffeuse", "Non"), (row.Label, row.Value, row.Beside!.Label, row.Beside.Value));
    }

    [Fact]
    [Trait("Spec", "R-1051")]
    [Trait("Category", "Adversarial")]
    public void Even_a_costume_without_figures_tells_it()
    {
        Assert.Equal("Bahut", Assert.Single(GearInfo.Rows(Piece(false, true), Language.French)).Label);
        Assert.Empty(GearInfo.Rows(new GearFacts(1, 1, []), Language.French));
    }

    private static IReadOnlyList<Facet> Facets(bool gear, params ItemTraits[] items)
        => ItemFilters.Build(items.Select((_, i) => (uint)i + 1), id => id, items.Index().ToDictionary(i => (uint)i.Index + 1, i => new ItemProperties(i.Item)), new Dictionary<int, string>(), Language.French, gear);

    private static readonly string[] Storage = [ItemFilters.IdOf(ItemTraits.Glamour), ItemFilters.IdOf(ItemTraits.Armoire)];

    [Fact]
    [Trait("Spec", "R-1051")]
    [Trait("Category", "Adversarial")]
    public void Gear_is_filtered_by_storage_even_when_every_piece_agrees()
    {
        Assert.Equal(Storage, Facets(true, ItemTraits.Glamour, ItemTraits.Glamour).Select(f => f.Id));
        Assert.Empty(Facets(false, ItemTraits.Glamour, ItemTraits.Glamour));
        Assert.Empty(Facets(true)); // nothing to filter
    }

    [Theory]
    [Trait("Spec", "R-1051")]
    [Trait("Category", "Adversarial")]
    [InlineData(CollectibleKind.Weapon, true)]
    [InlineData(CollectibleKind.Tool, true)]
    [InlineData(CollectibleKind.Armour, true)]
    [InlineData(CollectibleKind.Mount, false)]
    public void Only_gear_shows_these_columns_unasked(CollectibleKind kind, bool shown)
    {
        var cells = ColumnChoices.Optional(kind, [], new OptionalFacts(Facets(true, ItemTraits.Glamour | ItemTraits.Dye, ItemTraits.Armoire), _ => null, _ => null, _ => null, System.Globalization.CultureInfo.InvariantCulture), [1, 2]);
        Assert.Equal(shown ? ["Coiffeuse", "Bahut"] : [], ColumnChoices.Chosen(cells, null).Select(c => c.Column.Title(Language.French)));
        var saved = new Dictionary<string, bool>();
        ColumnChoices.Set(saved, cells.Single(c => c.Column.Id == Storage[1]).Column, false);
        Assert.DoesNotContain(ColumnChoices.Chosen(cells, saved), c => c.Column.Id == Storage[1]);
    }

    [Property]
    [Trait("Spec", "R-1050")]
    [Trait("Category", "Adversarial")]
    public bool Every_roll_is_found_from_each_of_its_copies(byte[][] recipes)
    {
        var rolls = (recipes ?? []).Select((r, i) => Roll((uint)i + 1, [[.. (r ?? []).Where(b => b != 0).Select(b => (uint)b)]])).ToList();
        var made = CraftRecipes.MadeFrom(rolls);
        return rolls.All(r => r.RecipeList.SelectMany(x => x).All(c => made[c].Count(l => l == r.Id) == 1)) && made.Values.All(v => v.Count > 0);
    }
}

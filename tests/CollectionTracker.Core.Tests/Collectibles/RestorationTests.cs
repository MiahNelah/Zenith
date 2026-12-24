using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class RestorationData
{
    // Real data shape: roll item 14229 = orchestrion 9 "Another Round", crafted from faded copy 14268;
    // "Eternal Wind" (roll item 31000 = orchestrion 500) needs three different faded copies.
    public static readonly Dictionary<uint, uint> RollOf = new() { [14229] = 9, [14234] = 12, [31000] = 500, [31001] = 501 };

    public static readonly HashSet<uint> Faded = [14268, 14271, 14300, 14301, 14302];

    public static Collectible Roll(uint id, params uint[][] recipes)
        => new(CollectibleKind.Orchestrion, id, $"Roll {id}", 1, (int)id, 0, [id], [.. recipes.Select(r => (IReadOnlyList<uint>)r)]);

    public static readonly IReadOnlyList<Collectible> Catalog =
    [
        Roll(9, [14268]),
        Roll(12, [14271]),
        Roll(500, [14300, 14301, 14302]),
        Roll(501),
    ];

    public static OwnershipSnapshot Held(uint[]? inventory = null, uint[]? saddlebag = null, uint[]? retainers = null, uint[]? armoire = null)
        => new(inventory: inventory, saddlebag: saddlebag, retainers: retainers, armoire: armoire);

    public static CollectibleView View(OwnershipSnapshot? held, Func<uint, bool>? unlocked = null)
        => CollectibleViewBuilder.Build(Catalog, unlocked ?? (_ => false), SourceMetadata.Empty, held);

    public static readonly Restoration Restoration_None = Restoration.None;

    public static Restoration Of(CollectibleView view, uint id) => view.Entries.Single(e => e.Item.Id == id).RestorationOrNone;
}

[Trait("Feature", "F16")]
public sealed class RestorationTests
{
    [Fact]
    [Trait("Spec", "R-150")]
    public void Recipes_are_reduced_to_their_faded_copies()
    {
        var recipes = CraftRecipes.PrecursorRecipes(
            [
                new CraftRecipe(14229, [14181, 5478, 14268, 13, 12]),
                new CraftRecipe(31000, [14181, 14302, 14300, 14301, 13]),
            ],
            RestorationData.RollOf, RestorationData.Faded);

        Assert.Equal([9u, 500u], recipes.Keys.Order());
        Assert.Equal([14268u], Assert.Single(recipes[9]));
        Assert.Equal([14300u, 14301u, 14302u], Assert.Single(recipes[500]));
    }

    [Fact]
    [Trait("Spec", "R-152")]
    public void Complete_when_a_whole_recipe_is_held_with_locations()
    {
        var view = RestorationData.View(RestorationData.Held(inventory: [14300], saddlebag: [14301], retainers: [14302, 14268]));

        Assert.True(view.HoldingsKnown);
        var eternal = RestorationData.Of(view, 500);
        Assert.Equal(RestorationState.Complete, eternal.State);
        Assert.Equal(
            [new HeldItem(14300, OwnershipSource.Inventory), new HeldItem(14301, OwnershipSource.Saddlebag), new HeldItem(14302, OwnershipSource.Retainers)],
            eternal.Held);
        Assert.Equal(RestorationState.Complete, RestorationData.Of(view, 9).State);
        Assert.Equal(RestorationState.None, RestorationData.Of(view, 12).State);
    }

    [Fact]
    [Trait("Spec", "R-154")]
    public void Restorable_filter_keeps_missing_rolls_with_faded_copies()
    {
        var view = RestorationData.View(RestorationData.Held(inventory: [14268, 14271, 14300]), id => id == 12);
        var result = CollectibleQueryEngine.Apply(view.Entries, new CollectibleQuery(Ownership: OwnershipFilter.Restorable), view.Known);

        Assert.Equal([9u, 500u], result.Select(e => e.Item.Id));
        Assert.Equal(RestorationState.Partial, RestorationData.Of(view, 500).State);
    }

    private static uint[] Pick(byte[]? bits) => [.. RestorationData.Faded.Where((_, i) => bits is { Length: > 0 } && (bits[i % bits.Length] >> (i % 8) & 1) == 1)];

    [Property]
    [Trait("Spec", "I-150")]
    public bool Restoration_state_matches_held_items(byte[] inv, byte[] bag)
    {
        var view = RestorationData.View(RestorationData.Held(inventory: Pick(inv), saddlebag: Pick(bag)));
        return view.Entries.All(e =>
        {
            var r = e.RestorationOrNone;
            var held = r.Held.Select(h => h.ItemId).ToHashSet();
            return (r.State == RestorationState.None) == (r.Held.Count == 0)
                   && (r.State != RestorationState.Complete || e.Item.RecipeList.Any(recipe => recipe.All(held.Contains)));
        });
    }

    [Property]
    [Trait("Spec", "R-151")]
    public bool Catalog_recipes_are_normalized(byte[] seeds)
    {
        var recipes = (seeds ?? []).Chunk(3).Select(c => (IReadOnlyList<uint>)[.. c.Select(b => (uint)(b % 6))]).ToList();
        var item = Assert.Single(CollectibleCatalogBuilder.Build(CollectibleKind.Orchestrion, [new RawCollectible(1, "x", 1, 0, 0, recipes)]));
        var list = item.RecipeList;
        return list.All(r => r.Count > 0 && !r.Contains(0u) && r.SequenceEqual(r.Distinct().Order()))
               && list.Select(r => string.Join(",", r)).Distinct().Count() == list.Count;
    }
}

[Trait("Feature", "F16")]
[Trait("Category", "Adversarial")]
public sealed class RestorationAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-150")]
    public void Recipes_without_faded_copies_or_not_making_a_roll_are_ignored()
    {
        var recipes = CraftRecipes.PrecursorRecipes(
            [
                new CraftRecipe(14229, [14181, 5478]),        // roll, but no faded copy
                new CraftRecipe(2093, [14268, 5092]),          // faded copy, but result is not a roll
                new CraftRecipe(0, [14268]),
                new CraftRecipe(14234, []),
            ],
            RestorationData.RollOf, RestorationData.Faded);

        Assert.Empty(recipes);
    }

    [Fact]
    [Trait("Spec", "R-150")]
    public void Duplicate_recipes_and_ingredients_are_merged_and_one_copy_can_feed_two_rolls()
    {
        // Real data: "Lost in the Clouds" faded copy is used by two different rolls.
        var recipes = CraftRecipes.PrecursorRecipes(
            [
                new CraftRecipe(14229, [14268, 14268, 1]),
                new CraftRecipe(14229, [14268]),               // same recipe for another crafter class
                new CraftRecipe(14234, [14268]),
            ],
            RestorationData.RollOf, RestorationData.Faded);

        Assert.Equal([14268u], Assert.Single(recipes[9]));
        Assert.Equal([14268u], Assert.Single(recipes[12]));
    }

    [Fact]
    [Trait("Spec", "R-153")]
    public void Unknown_holdings_give_no_restoration()
    {
        var view = RestorationData.View(null);
        Assert.False(view.HoldingsKnown);
        Assert.All(view.Entries, e => Assert.Equal(RestorationState.None, e.RestorationOrNone.State));
        Assert.Empty(CollectibleQueryEngine.Apply(view.Entries, new CollectibleQuery(Ownership: OwnershipFilter.Restorable), view.Known));
    }

    [Fact]
    [Trait("Spec", "R-152")]
    public void Items_in_the_armoire_or_dresser_do_not_count_but_hq_ids_are_normalized()
    {
        var view = RestorationData.View(RestorationData.Held(armoire: [14268], inventory: [1_014_271]));
        Assert.Equal(RestorationState.None, RestorationData.Of(view, 9).State);
        Assert.Equal(RestorationState.Complete, RestorationData.Of(view, 12).State);
    }

    [Fact]
    [Trait("Spec", "R-152")]
    public void Owned_rolls_have_no_restoration_even_with_faded_copies_held()
    {
        var view = RestorationData.View(RestorationData.Held(inventory: [14268]), id => id == 9);
        Assert.Equal(RestorationData.Restoration_None, RestorationData.Of(view, 9));
        Assert.Empty(CollectibleQueryEngine.Apply(view.Entries, new CollectibleQuery(Ownership: OwnershipFilter.Restorable), view.Known));
    }

    [Fact]
    [Trait("Spec", "R-154")]
    public void Unknown_ownership_keeps_every_entry_with_faded_copies()
    {
        var view = CollectibleViewBuilder.Build(RestorationData.Catalog, null, SourceMetadata.Empty, RestorationData.Held(inventory: [14268]));
        Assert.Equal([9u], CollectibleQueryEngine.Apply(view.Entries, new CollectibleQuery(Ownership: OwnershipFilter.Restorable), view.Known).Select(e => e.Item.Id));
    }

    [Fact]
    [Trait("Spec", "R-152")]
    public void Same_copy_held_in_several_places_is_listed_once_per_place_in_recipe_order()
    {
        var view = RestorationData.View(RestorationData.Held(inventory: [14302, 14300], retainers: [14300]));
        var eternal = RestorationData.Of(view, 500);

        Assert.Equal(RestorationState.Partial, eternal.State);
        Assert.Equal(
            [new HeldItem(14300, OwnershipSource.Inventory), new HeldItem(14300, OwnershipSource.Retainers), new HeldItem(14302, OwnershipSource.Inventory)],
            eternal.Held);
    }

    [Fact]
    [Trait("Spec", "R-151")]
    public void Variants_union_their_recipes()
    {
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.Orchestrion,
            [new RawCollectible(1, "a", 1, 0, 0, [[5, 3], [0]]), new RawCollectible(2, "b", 1, 0, 0, [[3, 5], [7]])],
            new Dictionary<uint, uint> { [2] = 1 });

        Assert.Equal([[3u, 5u], [7u]], Assert.Single(catalog).RecipeList);
    }
}

[Trait("Feature", "F16")]
[Trait("Category", "Adversarial")]
public sealed class FadedCopyDetectionTests
{
    private const uint Blank = 7000;          // blank roll: same category, craftable
    private const uint Ink = 5478;            // other category
    private static readonly HashSet<uint> RollCategory = [14229, 14234, 31000, 31001, 14268, 14271, 14300, Blank];

    private static IReadOnlySet<uint> Find(params CraftRecipe[] recipes)
        => CraftRecipes.FindPrecursors(recipes, RestorationData.RollOf, RollCategory.Contains);

    [Fact]
    [Trait("Spec", "R-155")]
    public void Faded_copies_are_found_but_blank_rolls_and_other_materials_are_not()
        => Assert.Equal([14268u, 14300u], Find(
            new CraftRecipe(14229, [Blank, Ink, 14268]),
            new CraftRecipe(31000, [Blank, 14300]),
            new CraftRecipe(Blank, [Ink])).Order());

    [Fact]
    [Trait("Spec", "R-155")]
    public void Without_the_blank_roll_recipe_blank_rolls_would_be_faded_copies()
        => Assert.Contains(Blank, Find(new CraftRecipe(14229, [Blank, 14268])));

    [Fact]
    [Trait("Spec", "R-155")]
    public void Rolls_used_as_ingredients_are_not_faded_copies()
        => Assert.Empty(Find(new CraftRecipe(14229, [14234])));

    [Fact]
    [Trait("Spec", "R-155")]
    public void Ingredients_of_recipes_not_making_a_roll_are_ignored()
        => Assert.Empty(Find(new CraftRecipe(99, [14268, 14271])));

    [Fact]
    [Trait("Spec", "R-155")]
    public void Item_zero_and_empty_inputs_are_ignored()
    {
        Assert.Empty(Find());
        Assert.DoesNotContain(0u, CraftRecipes.FindPrecursors([new CraftRecipe(14229, [0, 14268])], RestorationData.RollOf, _ => true));
    }

    [Fact]
    [Trait("Spec", "R-155")]
    public void Faded_copy_that_is_also_crafted_elsewhere_is_excluded()
        => Assert.Empty(Find(new CraftRecipe(14229, [14268]), new CraftRecipe(14268, [Ink])));
}

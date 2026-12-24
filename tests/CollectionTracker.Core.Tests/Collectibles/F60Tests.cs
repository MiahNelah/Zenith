using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F60Data
{
    public const uint Untracked = Crafting.UntrackedBase;

    public static CraftRow Recipe(uint id, uint craft = 0, int level = 50, string? name = "x", uint icon = 1, string type = "Métal", int typeOrder = 5, int patch = 0, int stars = 0)
        => new(id, id + 100_000, name == "x" ? $"r{id}" : name, icon, craft, craft == 0 ? "menuisier" : "forgeron", level, stars, patch) { ItemType = type, ItemTypeOrder = typeOrder };

    public static CraftCatalog Build(params CraftRow[] rows) => Crafting.Build(rows, Language.French);

    public static CollectibleView View(CraftCatalog c, params uint[] done)
        => CollectibleViewBuilder.Build(CollectibleCatalogBuilder.Build(CollectibleKind.Craft, c.Rows), done.Contains, c.Sources, isTracked: Crafting.IsTracked);

    public static IReadOnlyList<ItemRow> Lines(CraftCatalog c, CollectibleView view, OwnershipFilter state = OwnershipFilter.All)
        => DisplayRows.Items(view, new CollectibleQuery(Ownership: state), s => s.Label, Language.French, new ItemRowOptions { TypeOf = c.Jobs.GetValueOrDefault });
}

[Trait("Feature", "F60")]
public sealed class F60Tests
{
    [Fact]
    [Trait("Spec", "R-650")]
    public void The_tab_is_called_artisanat_and_follows_the_tools()
    {
        Assert.Equal("Artisanat", Loc.Get(Language.French, Text.TabCraft));
        var order = Sections.DefaultOrder.ToList();
        Assert.Equal(order.IndexOf(nameof(CollectibleKind.Tool)) + 1, order.IndexOf(nameof(CollectibleKind.Craft)));
        Assert.Equal([24, 25], new[] { (int)CollectibleKind.Craft, (int)CollectibleKind.Fate }); // new kinds go last
    }

    [Fact]
    [Trait("Spec", "R-652")]
    public void Each_state_has_its_text_and_its_filter()
    {
        var c = F60Data.Build(F60Data.Recipe(1), F60Data.Recipe(2), F60Data.Recipe(F60Data.Untracked));
        var view = F60Data.View(c, 1);
        Assert.Equal(["Fabriqué", "À fabriquer", "Non suivi"], F60Data.Lines(c, view).OrderBy(r => r.Id).Select(r => r.StatusText));
        Assert.Equal(["R1"], F60Data.Lines(c, view, OwnershipFilter.Owned).Select(r => r.Name));
        Assert.Equal(["R2"], F60Data.Lines(c, view, OwnershipFilter.Missing).Select(r => r.Name));
        Assert.Equal(["R30000"], F60Data.Lines(c, view, OwnershipFilter.Untracked).Select(r => r.Name));
        Assert.Equal(["Tous", "Fabriqué", "À fabriquer", "Non suivi"],
            StateFilters.For(CollectibleKind.Craft, false, false).Select(f => f == OwnershipFilter.All ? "Tous" : Loc.Get(Language.French, StateFilters.Label(f, CollectibleKind.Craft, false))));
    }

    [Fact]
    [Trait("Spec", "R-653")]
    public void Sources_tell_where_a_recipe_comes_from()
    {
        const uint U = F60Data.Untracked;
        var c = F60Data.Build(
            F60Data.Recipe(1, stars: 2), F60Data.Recipe(U) with { Book = "Menuiserie experte I" }, F60Data.Recipe(U + 1) with { Cosmic = true },
            F60Data.Recipe(U + 2) with { Collectable = true }, F60Data.Recipe(U + 3), F60Data.Recipe(U + 4) with { Collectable = true, Book = "Livre" });
        string Category(uint id) => Assert.Single(c.Sources.For(id)).Category;
        Assert.Equal([Crafting.Log, Crafting.Master, Crafting.Cosmic, Crafting.Collectable, Crafting.Other, Crafting.Master], new uint[] { 1, U, U + 1, U + 2, U + 3, U + 4 }.Select(Category));
        Assert.Equal("Niv. 50 ★★", Assert.Single(c.Sources.For(1)).Label);
        Assert.Equal("Menuiserie experte I, Niv. 50", Assert.Single(c.Sources.For(U)).Label);
    }

    [Fact]
    [Trait("Spec", "R-654")]
    public void Recipes_are_sorted_out_by_crafter_and_item_type()
    {
        var c = F60Data.Build(F60Data.Recipe(1, craft: 1, type: "Tête", typeOrder: 9), F60Data.Recipe(2), F60Data.Recipe(3, type: "Armes", typeOrder: 0));
        Assert.Equal([FacetBuilder.JobFacet, FacetBuilder.TypeFacet, Weapons.LevelFacet], c.Facets.Select(f => f.Id));
        Assert.Equal(["Menuisier", "Forgeron"], c.Facets[0].Options.Select(o => o.Label)); // the game's order
        Assert.Equal(["Armes", "Métal", "Tête"], c.Facets[1].Options.Select(o => o.Label));
        Assert.Equal("Forgeron", F60Data.Lines(c, F60Data.View(c)).Single(r => r.Id == 1).SectionLabel);
    }

    [Theory]
    [Trait("Spec", "R-654")]
    [InlineData(FacetBuilder.JobFacet, false)]
    [InlineData(FacetBuilder.TypeFacet, true)] // the column shows the crafter, not the item's type
    [InlineData(Groupings.None, true)]
    public void The_crafter_column_disappears_only_under_its_own_grouping(string grouping, bool shown)
        => Assert.Equal(shown, Groupings.Columns(grouping, false, FacetBuilder.JobFacet).Type);

    [Fact]
    [Trait("Spec", "R-655")]
    public void The_expansion_is_the_patch_or_else_the_level()
    {
        var c = F60Data.Build(F60Data.Recipe(1, level: 50, patch: 750), F60Data.Recipe(2, level: 50), F60Data.Recipe(3, level: 63));
        Assert.Equal([5, 0, 2], new uint[] { 1, 2, 3 }.Select(id => Expansions.FromPatch(c.Patches[id])));
    }

    [Property]
    [Trait("Spec", "I-650")]
    public void The_three_states_share_out_every_recipe(uint[] tracked, uint[] untracked, uint[] done)
    {
        var ids = tracked.Select(i => 1 + (i % 29_999)).Concat(untracked.Select(i => F60Data.Untracked + (i % 9_000))).Distinct().ToArray();
        var c = F60Data.Build([.. ids.Select(id => F60Data.Recipe(id))]);
        var view = F60Data.View(c, [.. done, .. ids.Where((_, i) => i % 3 == 0)]);
        int Of(OwnershipFilter f) => F60Data.Lines(c, view, f).Count;
        Assert.Equal(ids.Length, Of(OwnershipFilter.Owned) + Of(OwnershipFilter.Missing) + Of(OwnershipFilter.Untracked));
        Assert.Equal(ids.Count(i => i < F60Data.Untracked), view.Total);
        Assert.Equal(view.Owned, Of(OwnershipFilter.Owned));
    }
}

[Trait("Feature", "F60")]
[Trait("Category", "Adversarial")]
public sealed class F60AdversarialTests
{
    [Theory]
    [Trait("Spec", "R-651")]
    [InlineData(1u, true)]
    [InlineData(29_999u, true)]
    [InlineData(30_000u, false)]
    [InlineData(uint.MaxValue, false)]
    public void The_limit_is_exact(uint id, bool tracked) => Assert.Equal(tracked, Crafting.IsTracked(id));

    [Fact]
    [Trait("Spec", "R-652")]
    public void An_untracked_recipe_reported_as_done_is_not_counted()
    {
        var c = F60Data.Build(F60Data.Recipe(F60Data.Untracked), F60Data.Recipe(1));
        var view = F60Data.View(c, F60Data.Untracked);
        Assert.Equal((0, 1), (view.Owned, view.Total));
        Assert.Empty(F60Data.Lines(c, view, OwnershipFilter.Owned));
    }

    [Fact]
    [Trait("Spec", "R-652")]
    public void A_restricted_view_ignores_untracked_recipes()
    {
        var c = F60Data.Build(F60Data.Recipe(1), F60Data.Recipe(2, craft: 1), F60Data.Recipe(F60Data.Untracked));
        var view = F60Data.View(c, 1);
        Assert.Equal((1, 1), (CollectibleViewBuilder.Restrict(view, id => id != 2).Owned, CollectibleViewBuilder.Restrict(view, id => id != 2).Total));
    }

    [Fact]
    [Trait("Spec", "R-652")]
    public void Without_character_nothing_is_to_craft_but_the_untracked_stay_so()
    {
        var c = F60Data.Build(F60Data.Recipe(1), F60Data.Recipe(F60Data.Untracked));
        var view = CollectibleViewBuilder.Build(CollectibleCatalogBuilder.Build(CollectibleKind.Craft, c.Rows), null, c.Sources, isTracked: Crafting.IsTracked);
        Assert.Equal([null, "Non suivi"], F60Data.Lines(c, view).OrderBy(r => r.Id).Select(r => r.StatusText));
        Assert.All(F60Data.Lines(c, view), r => Assert.Equal(RowStatus.Unknown, r.Status));
        Assert.Single(F60Data.Lines(c, view, OwnershipFilter.Untracked));
    }

    [Fact]
    [Trait("Spec", "R-652")]
    public void The_untracked_have_their_own_group_at_the_end()
    {
        var c = F60Data.Build(F60Data.Recipe(1), F60Data.Recipe(2), F60Data.Recipe(F60Data.Untracked));
        Assert.Equal(["À fabriquer (1)", "Fabriqué (1)", "Non suivi (1)"],
            Groupings.RowsByState(F60Data.Lines(c, F60Data.View(c, 1)), Language.French).Where(r => r.IsHeader).Select(r => r.Name));
    }

    [Fact]
    [Trait("Spec", "R-650")]
    public void Recipes_without_item_name_or_icon_and_duplicates_are_left_out()
    {
        var c = F60Data.Build(F60Data.Recipe(1), F60Data.Recipe(1), F60Data.Recipe(2, name: " "), F60Data.Recipe(3, name: null), F60Data.Recipe(4, icon: 0), F60Data.Recipe(0), F60Data.Recipe(5) with { ItemId = 0 });
        Assert.Equal([1u], c.Rows.Select(r => r.Id));
        Assert.Equal(100_001u, Assert.Single(c.Items).Value);
    }

    [Fact]
    [Trait("Spec", "R-650")]
    public void Two_crafters_of_the_same_item_are_two_lines()
    {
        var c = F60Data.Build(F60Data.Recipe(1, name: "Lingot"), F60Data.Recipe(2, craft: 1, name: "Lingot"));
        Assert.Equal(2, F60Data.Lines(c, F60Data.View(c, 1)).Count);
        Assert.Equal(1, F60Data.View(c, 1).Owned);
    }

    [Fact]
    [Trait("Spec", "R-652")]
    public void Other_kinds_have_no_untracked_state()
    {
        Assert.DoesNotContain(OwnershipFilter.Untracked, Enum.GetValues<CollectibleKind>().Where(k => k is not (CollectibleKind.Craft or CollectibleKind.Fish)).SelectMany(k => StateFilters.For(k, true, false)));
        Assert.Equal(OwnershipFilter.All, StateFilters.Normalize(OwnershipFilter.Untracked, StateFilters.For(CollectibleKind.Mount, false, false)));
    }

    [Fact]
    [Trait("Spec", "R-653")]
    public void Odd_levels_and_missing_labels_do_not_break_the_catalog()
    {
        var c = F60Data.Build(F60Data.Recipe(1, level: -3, stars: -1, patch: -5), F60Data.Recipe(2, level: 100_000, stars: 99, type: " "));
        Assert.Equal(2, c.Rows.Count);
        Assert.DoesNotContain(c.Facets[1].Options, o => string.IsNullOrWhiteSpace(o.Label));
    }
}

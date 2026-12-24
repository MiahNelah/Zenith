using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

internal static class F41Data
{
    public static Advice Make(
        uint item,
        AdviceKind kind = AdviceKind.Learn,
        AdviceSource[]? locations = null,
        CollectibleKind[]? unlocks = null,
        bool set = false,
        bool advances = false)
        => new(
            item,
            kind,
            locations ?? [AdviceSource.Bags],
            [.. (unlocks ?? []).Select(k => new UnlockTarget(k, item, $"u{item}", false))],
            set ? new AdviceSet(1, "set", 1, 3) : null,
            [])
        { Advances = advances };

    public static readonly IReadOnlyList<Advice> Mixed =
    [
        Make(1, AdviceKind.Learn, unlocks: [CollectibleKind.Mount], advances: true),
        Make(2, AdviceKind.Learn, [AdviceSource.Saddlebag], [CollectibleKind.Minion], advances: true),
        Make(3, AdviceKind.CompleteOutfit, [AdviceSource.Retainers], set: true, advances: true),
        Make(4, AdviceKind.StoreArmoire, [AdviceSource.Armory], set: true),
        Make(5, AdviceKind.Dispose, [AdviceSource.Bags, AdviceSource.Retainers], [CollectibleKind.Minion]),
    ];

    public static IReadOnlyList<ItemRow> Rows(IReadOnlyList<Advice> advices, AdviceFilter? filter, string? search = null)
        => AdviceRows.Rows(advices, id => $"item{id}", _ => 0, k => k.ToString(), Language.French, search, filter);
}

[Trait("Feature", "F41")]
public sealed class WishlistClearTests
{
    [Fact]
    [Trait("Spec", "R-441")]
    public void Clear_removes_every_entry_and_counts_them()
    {
        var list = new HashSet<string>();
        Wishlist.Toggle(list, "Minion", 1);
        Wishlist.Toggle(list, "Mount", 2);
        Assert.Equal(2, Wishlist.Clear(list));
        Assert.Empty(list);
    }

    [Property]
    [Trait("Spec", "R-441")]
    public bool Clear_returns_the_former_count(uint[] ids)
    {
        var list = new HashSet<string>();
        foreach (var id in ids)
        {
            list.Add(Wishlist.Key("Minion", (id % 100_000) + 1)); // ids start at 1
        }

        var before = list.Count;
        return Wishlist.Clear(list) == before && list.Count == 0;
    }
}

[Trait("Feature", "F41")]
public sealed class AdviceFilterTests
{
    [Property]
    [Trait("Spec", "R-443")]
    public bool No_filter_keeps_everything(uint item, byte kind, bool advances)
        => AdviceFilter.None.Matches(F41Data.Make(item, (AdviceKind)(kind % 5), advances: advances));

    [Fact]
    [Trait("Spec", "R-442")]
    public void Kind_keeps_that_kind_only()
    {
        var kept = F41Data.Mixed.Where(new AdviceFilter(Kind: AdviceKind.Learn).Matches).Select(a => a.ItemId);
        Assert.Equal([1u, 2u], kept);
    }

    [Fact]
    [Trait("Spec", "R-442")]
    public void Outfit_category_keeps_set_pieces()
    {
        var kept = F41Data.Mixed.Where(new AdviceFilter(Category: AdviceCategory.Outfit).Matches).Select(a => a.ItemId);
        Assert.Equal([3u, 4u], kept);
    }

    [Fact]
    [Trait("Spec", "R-442")]
    public void Collectible_category_keeps_items_unlocking_it()
    {
        var kept = F41Data.Mixed.Where(new AdviceFilter(Category: AdviceCategory.Of(CollectibleKind.Minion)).Matches).Select(a => a.ItemId);
        Assert.Equal([2u, 5u], kept);
    }

    [Fact]
    [Trait("Spec", "R-442")]
    public void Location_keeps_items_held_there()
    {
        var kept = F41Data.Mixed.Where(new AdviceFilter(Location: AdviceSource.Retainers).Matches).Select(a => a.ItemId);
        Assert.Equal([3u, 5u], kept);
    }

    [Fact]
    [Trait("Spec", "R-442")]
    public void Progress_keeps_advancing_items()
    {
        var kept = F41Data.Mixed.Where(new AdviceFilter(AdvancesOnly: true).Matches).Select(a => a.ItemId);
        Assert.Equal([1u, 2u, 3u], kept);
    }

    [Property]
    [Trait("Spec", "R-443")]
    public bool Filters_add_up(byte kind, byte location, bool advances, int index)
    {
        var a = new AdviceFilter(Kind: (AdviceKind)(kind % 5));
        var b = new AdviceFilter(Location: (AdviceSource)(location % 5), AdvancesOnly: advances);
        var both = new AdviceFilter((AdviceKind)(kind % 5), null, (AdviceSource)(location % 5), advances);
        var advice = F41Data.Mixed[Math.Abs(index % F41Data.Mixed.Count)];
        return both.Matches(advice) == (a.Matches(advice) && b.Matches(advice));
    }

    [Fact]
    [Trait("Spec", "R-443")]
    public void Rows_show_filtered_items_and_their_headers_only()
    {
        var rows = F41Data.Rows(F41Data.Mixed, new AdviceFilter(Location: AdviceSource.Retainers));
        Assert.Equal([3u, 5u], rows.Where(r => !r.IsHeader).Select(r => r.Id));
        Assert.Equal(2, rows.Count(r => r.IsHeader));
        Assert.Contains(rows, r => r.IsHeader && r.Name.EndsWith("(1)", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "R-443")]
    public void Categories_are_outfit_first_then_kinds_in_order()
    {
        var categories = AdviceFilter.Categories(F41Data.Mixed, null);
        Assert.Equal([AdviceCategory.Outfit, AdviceCategory.Of(CollectibleKind.Minion), AdviceCategory.Of(CollectibleKind.Mount)], categories);
    }

    [Fact]
    [Trait("Spec", "R-443")]
    public void The_chosen_category_stays_offered()
    {
        var categories = AdviceFilter.Categories(F41Data.Mixed, AdviceCategory.Of(CollectibleKind.Orchestrion));
        Assert.Contains(AdviceCategory.Of(CollectibleKind.Orchestrion), categories);
    }
}

[Trait("Feature", "F41")]
public sealed class F41LabelTests
{
    [Fact]
    [Trait("Spec", "R-445")]
    public void Settings_labels_say_what_is_counted()
    {
        Assert.Equal("Compter les pièces au bahut comme acquises", Loc.Get(Language.French, Text.NativeArmoireCounts));
        Assert.Equal("Toujours exclure les contenus « Legacy »", Loc.Get(Language.French, Text.ExcludeLegacy));
        Assert.Equal("Filtres globaux", Loc.Get(Language.French, Text.NativeGlobalFilters));
        Assert.Equal("Équipement de servant", Loc.Get(Language.French, Text.AdviceRetainerGear));
        Assert.Equal("Pièces appartenant à des tenues", Loc.Get(Language.French, Text.AdviceGearsetItems));
    }

    [Fact]
    [Trait("Spec", "R-440")]
    public void The_confirmation_names_the_count()
        => Assert.Equal("Supprimer les 3 souhaits de ce personnage ?", Loc.Format(Language.French, Text.WishlistClearConfirm, 3));
}

[Trait("Feature", "F41")]
[Trait("Category", "Adversarial")]
public sealed class F41AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-441")]
    public void Clearing_an_empty_list_counts_nothing()
    {
        var list = new HashSet<string>();
        Assert.Equal(0, Wishlist.Clear(list));
        Assert.Empty(list);
    }

    [Fact]
    [Trait("Spec", "R-441")]
    public void Clearing_null_throws() => Assert.Throws<ArgumentNullException>(() => Wishlist.Clear(null!));

    [Fact]
    [Trait("Spec", "R-442")]
    public void Matching_null_throws() => Assert.Throws<ArgumentNullException>(() => AdviceFilter.None.Matches(null!));

    [Fact]
    [Trait("Spec", "R-442")]
    public void An_item_held_nowhere_never_matches_a_location()
        => Assert.False(new AdviceFilter(Location: AdviceSource.Bags).Matches(F41Data.Make(1, locations: [])));

    [Fact]
    [Trait("Spec", "R-443")]
    public void No_advice_offers_only_the_chosen_category()
    {
        Assert.Empty(AdviceFilter.Categories([], null));
        Assert.Equal([AdviceCategory.Outfit], AdviceFilter.Categories([], AdviceCategory.Outfit));
    }

    [Fact]
    [Trait("Spec", "R-443")]
    public void A_category_is_offered_once()
    {
        var advices = new[] { F41Data.Make(1, unlocks: [CollectibleKind.Minion, CollectibleKind.Minion]), F41Data.Make(2, unlocks: [CollectibleKind.Minion]) };
        Assert.Equal([AdviceCategory.Of(CollectibleKind.Minion)], AdviceFilter.Categories(advices, AdviceCategory.Of(CollectibleKind.Minion)));
    }

    [Fact]
    [Trait("Spec", "R-443")]
    public void A_filter_matching_nothing_leaves_no_header()
        => Assert.Empty(F41Data.Rows(F41Data.Mixed, new AdviceFilter(Kind: AdviceKind.StoreDresser)));

    [Fact]
    [Trait("Spec", "R-443")]
    public void Search_and_filter_add_up()
    {
        var rows = F41Data.Rows(F41Data.Mixed, new AdviceFilter(Kind: AdviceKind.Learn), "item2");
        Assert.Equal([2u], rows.Where(r => !r.IsHeader).Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "R-442")]
    public void A_null_filter_is_no_filter()
        => Assert.Equal(F41Data.Rows(F41Data.Mixed, null), F41Data.Rows(F41Data.Mixed, AdviceFilter.None));
}

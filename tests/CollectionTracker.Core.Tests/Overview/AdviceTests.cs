using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

internal static class AdviceData
{
    public static readonly OutfitSet Small = Set(100, 11, 12, 13);
    public static readonly OutfitSet Other = Set(200, 21, 22);

    public static OutfitSet Set(uint id, params uint[] items)
        => new(id, $"set{id}", [.. items.Select((item, i) => new OutfitPiece(item, $"piece{item}", (EquipSlot)(2 + i), GenderRestriction.Unisex))]);

    public static IReadOnlyList<Advice> Build(
        OwnershipSnapshot holdings,
        IReadOnlyList<OutfitSet>? sets = null,
        Func<uint, IReadOnlyList<UnlockTarget>>? unlocks = null,
        IReadOnlySet<uint>? armoire = null,
        Func<uint, DisposalFacts>? facts = null,
        IReadOnlySet<AdviceSource>? included = null)
    {
        var catalog = sets ?? [Small, Other];
        var resolver = new OwnershipResolver(catalog);
        var progress = catalog.Select(s => SetProgressCalculator.Compute(s, resolver, holdings, ProgressOptions.Default)).ToList();
        return Advisor.Build(new AdviceInput(holdings, unlocks ?? (_ => []), progress, armoire ?? new HashSet<uint>(), facts ?? (_ => new DisposalFacts(true, true, false))) { Included = included });
    }

    public static UnlockTarget Target(bool? owned, uint id = 7) => new(CollectibleKind.Minion, id, $"minion{id}", owned);
}

[Trait("Feature", "F39")]
public sealed class AdviceTests
{
    [Fact]
    [Trait("Spec", "R-401")]
    public void An_unlearned_item_is_to_learn()
    {
        var advice = Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [5u]), unlocks: id => id == 5 ? [AdviceData.Target(false)] : []));
        Assert.Equal(AdviceKind.Learn, advice.Kind);
        Assert.Equal([AdviceSource.Bags], advice.Locations); // R-407: was OwnershipSource.Inventory
        Assert.Equal(7u, Assert.Single(advice.Unlocks).Id);
    }

    [Fact]
    [Trait("Spec", "R-401")]
    public void A_learned_item_is_to_dispose_of()
    {
        var advice = Assert.Single(AdviceData.Build(new OwnershipSnapshot(saddlebag: [5u]), unlocks: id => id == 5 ? [AdviceData.Target(true)] : []));
        Assert.Equal(AdviceKind.Dispose, advice.Kind);
        Assert.Equal([Disposal.Market, Disposal.Vendor], advice.Disposals);
    }

    [Fact]
    [Trait("Spec", "R-402")]
    public void A_new_piece_goes_to_the_dresser_with_its_set_count()
    {
        var advice = Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [11u], dresser: [12u])));
        Assert.Equal(AdviceKind.StoreDresser, advice.Kind);
        Assert.Equal(new AdviceSet(100, "set100", 2, 3), advice.Set);
    }

    [Fact]
    [Trait("Spec", "R-402")]
    public void A_piece_completing_its_set_is_highlighted()
    {
        var advices = AdviceData.Build(new OwnershipSnapshot(inventory: [11u, 12u], retainers: [13u]));
        Assert.All(advices, a => Assert.Equal(AdviceKind.CompleteOutfit, a.Kind));
        Assert.Equal([11u, 12u, 13u], advices.Select(a => a.ItemId));
    }

    [Fact]
    [Trait("Spec", "R-402")]
    public void An_armoire_item_goes_to_the_armoire()
        => Assert.Equal(AdviceKind.StoreArmoire, Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [21u]), armoire: new HashSet<uint> { 21 })).Kind);

    [Fact]
    [Trait("Spec", "R-402")]
    public void A_piece_already_kept_is_to_dispose_of()
    {
        var advice = Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [11u], armoire: [11u])));
        Assert.Equal(AdviceKind.Dispose, advice.Kind);
        Assert.Equal(100u, advice.Set?.SetId);
    }

    [Theory]
    [Trait("Spec", "R-404")]
    [InlineData(true, false, false, new[] { Disposal.Market })]
    [InlineData(false, true, true, new[] { Disposal.Vendor, Disposal.GrandCompany })]
    [InlineData(false, false, false, new[] { Disposal.Discard })]
    public void Disposals_follow_the_item_facts(bool market, bool vendor, bool company, Disposal[] expected)
        => Assert.Equal(expected, Advisor.Disposals(new DisposalFacts(market, vendor, company)));

    [Fact]
    [Trait("Spec", "R-405")]
    public void Advice_is_sorted_by_kind()
    {
        var advices = AdviceData.Build(new OwnershipSnapshot(inventory: [5u, 6u, 21u]),
            unlocks: id => id switch { 5 => [AdviceData.Target(true)], 6 => [AdviceData.Target(false, 8)], _ => [] });
        Assert.Equal([AdviceKind.Learn, AdviceKind.StoreDresser, AdviceKind.Dispose], advices.Select(a => a.Kind));
    }

    [Property]
    [Trait("Spec", "R-400")]
    public bool At_most_one_advice_per_examined_item(uint[] inventory, uint[] saddlebag, uint[] retainers)
    {
        var holdings = new OwnershipSnapshot(inventory: inventory ?? [], saddlebag: saddlebag ?? [], retainers: retainers ?? []);
        var advices = AdviceData.Build(holdings, unlocks: id => id % 3 == 0 ? [AdviceData.Target(id % 2 == 0)] : []);
        var held = holdings.Inventory.Concat(holdings.Saddlebag).Concat(holdings.Retainers).ToHashSet();
        return advices.Select(a => a.ItemId).Distinct().Count() == advices.Count
               && advices.All(a => held.Contains(a.ItemId) && a.Locations.Count > 0)
               && advices.All(a => a.Kind == AdviceKind.Dispose == (a.Disposals.Count > 0));
    }
}

[Trait("Feature", "F39")]
[Trait("Category", "Adversarial")]
public sealed class AdviceAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-400")]
    public void Dresser_and_armoire_contents_are_not_examined()
        => Assert.Empty(AdviceData.Build(new OwnershipSnapshot(dresser: [11u], armoire: [21u]), unlocks: _ => [AdviceData.Target(false)]));

    [Fact]
    [Trait("Spec", "R-401")]
    public void Unknown_unlock_state_gives_no_advice()
        => Assert.Empty(AdviceData.Build(new OwnershipSnapshot(inventory: [5u]), unlocks: _ => [AdviceData.Target(null)]));

    [Fact]
    [Trait("Spec", "R-401")]
    public void One_unlearned_target_out_of_several_is_enough_to_learn()
        => Assert.Equal(AdviceKind.Learn, Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [5u]),
            unlocks: _ => [AdviceData.Target(true), AdviceData.Target(false, 8)])).Kind);

    [Fact]
    [Trait("Spec", "R-401")]
    public void Partly_unknown_targets_are_not_disposed_of()
        => Assert.Empty(AdviceData.Build(new OwnershipSnapshot(inventory: [5u]), unlocks: _ => [AdviceData.Target(true), AdviceData.Target(null, 8)]));

    [Fact]
    [Trait("Spec", "R-403")]
    public void Unrelated_items_give_nothing()
        => Assert.Empty(AdviceData.Build(new OwnershipSnapshot(inventory: [999u], saddlebag: [998u])));

    [Fact]
    [Trait("Spec", "R-400")]
    public void An_item_in_several_places_gives_one_advice_listing_them_in_order()
        => Assert.Equal([AdviceSource.Bags, AdviceSource.Saddlebag, AdviceSource.Retainers], // R-407: was OwnershipSource
            Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [11u], saddlebag: [11u], retainers: [11u]))).Locations);

    [Fact]
    [Trait("Spec", "R-402")]
    public void High_quality_ids_are_normalised()
        => Assert.Equal(11u, Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [1_000_011u]))).ItemId);

    [Fact]
    [Trait("Spec", "R-402")]
    public void A_piece_registered_in_another_outfit_is_disposed_of()
    {
        var shared = AdviceData.Set(300, 11, 31);
        var holdings = new OwnershipSnapshot(inventory: [11u], dresser: [300u], dresserSets: new Dictionary<uint, SlotMask> { [300] = SlotMask.None.With(EquipSlot.Head) });
        Assert.Equal(AdviceKind.Dispose, Assert.Single(AdviceData.Build(holdings, [AdviceData.Small, shared])).Kind);
    }

    [Fact]
    [Trait("Spec", "R-402")]
    public void The_set_shown_is_the_one_with_most_owned_pieces()
    {
        var bigger = AdviceData.Set(50, 11, 41, 42);
        var advice = Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [11u], dresser: [41u, 42u]), [AdviceData.Small, bigger]));
        Assert.Equal(50u, advice.Set?.SetId);
        Assert.Equal(AdviceKind.CompleteOutfit, advice.Kind);
    }

    [Fact]
    [Trait("Spec", "R-402")]
    public void Equal_sets_break_ties_by_smallest_id()
        => Assert.Equal(100u, Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [11u]), [AdviceData.Set(150, 11, 51), AdviceData.Set(100, 11, 61)])).Set?.SetId);

    [Fact]
    [Trait("Spec", "R-402")]
    public void A_complete_set_is_not_completed_again()
        => Assert.Equal(AdviceKind.Dispose, Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [21u], dresser: [21u, 22u]))).Kind);

    [Fact]
    [Trait("Spec", "R-404")]
    public void Null_input_is_rejected()
        => Assert.Throws<ArgumentNullException>(() => Advisor.Build(null!));
}

[Trait("Feature", "F39")]
public sealed class AdviceRowsTests
{
    private static readonly Advice Dispose = new(5, AdviceKind.Dispose, [AdviceSource.Bags, AdviceSource.Retainers], [], new AdviceSet(1, "Tenue", 3, 5), [Disposal.Market, Disposal.GrandCompany]);
    private static readonly Advice LearnB = new(6, AdviceKind.Learn, [AdviceSource.Saddlebag], [AdviceData.Target(false)], null, []);
    private static readonly Advice LearnA = new(7, AdviceKind.Learn, [AdviceSource.Bags], [AdviceData.Target(false, 9)], null, []);

    private static IReadOnlyList<ItemRow> Rows(params Advice[] advices)
        => AdviceRows.Rows(advices, id => id == 6 ? "b" : id == 7 ? "A" : $"item{id}", id => id + 100, k => k.ToString(), Language.French);

    [Fact]
    [Trait("Spec", "R-405")]
    public void Tab_title_counts_recommendations()
    {
        Assert.Equal("Recommandations (12)", AdviceRows.TabTitle(12, Language.French));
        Assert.Equal("Recommandations", AdviceRows.TabTitle(0, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-405")]
    public void Rows_are_grouped_by_kind_then_sorted_by_name()
    {
        var rows = Rows(Dispose, LearnB, LearnA);
        Assert.Equal(["À apprendre (2)", "A", "b", "Déjà obtenu (1)", "item5"], rows.Select(r => r.Name));
        Assert.Equal([true, false, false, true, false], rows.Select(r => r.IsHeader));
        Assert.Equal(107u, rows[1].Icon);
        Assert.Equal(7u, rows[1].ItemId);
    }

    [Fact]
    [Trait("Spec", "R-405")]
    public void Detail_lists_locations_set_and_disposals()
        => Assert.Equal("Inventaire, Servants; Tenue : 3/5 pièces; tableau des ventes / livraison à la Grande Compagnie", // R-413: sources capitalised
            AdviceRows.Detail(Dispose, k => k.ToString(), Language.French));

    [Fact]
    [Trait("Spec", "R-405")]
    public void Detail_names_the_collectible_to_learn()
        => Assert.Equal("Sacoche chocobo; Minion : minion7" /* R-413 */, AdviceRows.Detail(LearnB, k => k.ToString(), Language.French));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-405")]
    public void No_advice_gives_no_row()
        => Assert.Empty(Rows());

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-405")]
    public void Every_text_exists_in_every_language()
    {
        foreach (var language in Enum.GetValues<Language>())
        {
            foreach (var kind in Enum.GetValues<AdviceKind>())
            {
                Assert.False(string.IsNullOrWhiteSpace(Loc.Get(language, AdviceRows.Title(kind))));
            }

            foreach (var disposal in Enum.GetValues<Disposal>())
            {
                Assert.False(string.IsNullOrWhiteSpace(Loc.Get(language, AdviceRows.Label(disposal))));
            }

            Assert.Contains("3", Loc.Format(language, Text.AdviceSetCount, "x", 3, 5), StringComparison.Ordinal);
        }
    }
}

[Trait("Feature", "F39")]
public sealed class AdviceSourceTests
{
    private static readonly OwnershipSnapshot Spread = new(inventory: [11u], armory: [21u], equipped: [5u], saddlebag: [12u], retainers: [22u]);

    [Fact]
    [Trait("Spec", "R-407")]
    public void Equipped_items_are_ignored_by_default()
    {
        Assert.DoesNotContain(AdviceSource.Equipped, Advisor.DefaultSources);
        Assert.Equal(5, Advisor.DefaultSources.Count); // R-1392: the dresser too
        Assert.DoesNotContain(AdviceData.Build(Spread, unlocks: id => id == 5 ? [AdviceData.Target(false)] : []), a => a.ItemId == 5);
    }

    [Fact]
    [Trait("Spec", "R-407")]
    public void Every_source_is_examined_when_included()
        => Assert.Equal([5u, 11u, 12u, 21u, 22u], AdviceData.Build(Spread, unlocks: id => id == 5 ? [AdviceData.Target(false)] : [],
            included: Enum.GetValues<AdviceSource>().ToHashSet()).Select(a => a.ItemId).Order());

    [Fact]
    [Trait("Spec", "R-407")]
    public void The_armory_has_its_own_location()
        => Assert.Equal([AdviceSource.Armory], Assert.Single(AdviceData.Build(Spread), a => a.ItemId == 21).Locations);

    [Fact]
    [Trait("Spec", "R-407")]
    public void Outfits_still_see_the_whole_inventory()
        => Assert.True(Spread.Inventory.SetEquals([11u, 21u, 5u]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-407")]
    public void Excluded_sources_are_not_listed_as_locations()
    {
        var holdings = new OwnershipSnapshot(inventory: [11u], armory: [11u], saddlebag: [11u]);
        Assert.Equal([AdviceSource.Bags, AdviceSource.Saddlebag],
            Assert.Single(AdviceData.Build(holdings, included: new HashSet<AdviceSource> { AdviceSource.Bags, AdviceSource.Saddlebag })).Locations);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-407")]
    public void Nothing_included_gives_nothing()
        => Assert.Empty(AdviceData.Build(Spread, unlocks: _ => [AdviceData.Target(false)], included: new HashSet<AdviceSource>()));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-407")]
    public void An_item_only_in_an_excluded_source_gives_nothing()
        => Assert.Empty(AdviceData.Build(new OwnershipSnapshot(armory: [11u]), included: new HashSet<AdviceSource> { AdviceSource.Bags }));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-407")]
    public void Source_values_keep_their_saved_numbers()
    {
        Assert.Equal(0, (int)AdviceSource.Bags);
        Assert.Equal(2, (int)AdviceSource.Equipped);
        Assert.Equal(4, (int)AdviceSource.Retainers);
    }

    [Fact]
    [Trait("Spec", "R-407")]
    public void Every_source_has_a_label_in_every_language()
    {
        foreach (var language in Enum.GetValues<Language>())
        {
            Assert.Equal(Enum.GetValues<AdviceSource>().Length, Enum.GetValues<AdviceSource>().Select(s => Loc.Get(language, AdviceRows.Label(s))).Distinct().Count());
        }
    }
}

[Trait("Feature", "F39")]
public sealed class AdviceGearsetTests
{
    private static readonly OwnershipSnapshot Holdings = new(inventory: [11u, 21u], gearsets: [1_000_011u]);

    private static IReadOnlyList<Advice> Build(bool skip, OwnershipSnapshot? holdings = null)
    {
        var catalog = new[] { AdviceData.Small, AdviceData.Other };
        var resolver = new OwnershipResolver(catalog);
        var snapshot = holdings ?? Holdings;
        var progress = catalog.Select(s => SetProgressCalculator.Compute(s, resolver, snapshot, ProgressOptions.Default)).ToList();
        return Advisor.Build(new AdviceInput(snapshot, _ => [], progress, new HashSet<uint>(), _ => new DisposalFacts(false, false, false)) { SkipGearsetItems = skip });
    }

    [Fact]
    [Trait("Spec", "R-408")]
    public void Gearset_items_are_kept_by_default()
        => Assert.Equal([11u, 21u], Build(false).Select(a => a.ItemId).Order());

    [Fact]
    [Trait("Spec", "R-408")]
    public void Gearset_items_are_left_out_when_asked()
        => Assert.Equal([21u], Build(true).Select(a => a.ItemId));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-408")]
    public void Gearsets_are_not_part_of_the_inventory()
    {
        Assert.DoesNotContain(11u, new OwnershipSnapshot(gearsets: [11u]).Inventory);
        Assert.Empty(Build(false, new OwnershipSnapshot(gearsets: [11u])));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-408")]
    public void Gearset_ids_are_normalised()
        => Assert.Contains(11u, Holdings.Gearsets);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-408")]
    public void No_gearset_read_leaves_everything()
        => Assert.Equal(2, Build(true, new OwnershipSnapshot(inventory: [11u, 21u])).Count);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-408")]
    public void The_cache_keeps_the_gearsets_apart()
    {
        var cache = Core.Ownership.OwnershipCacheMerger.Merge(null, 1, new Dictionary<string, Core.Ownership.LiveReading>
        {
            [Core.Ownership.SourceKeys.Inventory] = new([21u]),
            [Core.Ownership.SourceKeys.Gearsets] = new([11u]),
        }, DateTimeOffset.UnixEpoch);
        var snapshot = Core.Ownership.OwnershipCacheMerger.ToSnapshot(cache);
        Assert.Equal([11u], snapshot.Gearsets);
        Assert.Equal([21u], snapshot.Inventory);
        Assert.DoesNotContain(OwnershipSource.Inventory, snapshot.UnknownSources);
    }
}

[Trait("Feature", "F39")]
public sealed class AdviceRetainerGearTests
{
    private static IReadOnlyList<Advice> Build(OwnershipSnapshot holdings, bool skip)
    {
        var catalog = new[] { AdviceData.Small, AdviceData.Other };
        var resolver = new OwnershipResolver(catalog);
        var progress = catalog.Select(s => SetProgressCalculator.Compute(s, resolver, holdings, ProgressOptions.Default)).ToList();
        return Advisor.Build(new AdviceInput(holdings, _ => [], progress, new HashSet<uint>(), _ => new DisposalFacts(false, false, false)) { SkipRetainerGear = skip });
    }

    private static readonly OwnershipSnapshot Holdings = new(retainers: [21u], retainerGear: [11u]);

    [Fact]
    [Trait("Spec", "R-409")]
    public void Worn_retainer_gear_is_examined_by_default()
        => Assert.Equal([11u, 21u], Build(Holdings, false).Select(a => a.ItemId).Order());

    [Fact]
    [Trait("Spec", "R-409")]
    public void Worn_retainer_gear_is_left_out_when_asked()
        => Assert.Equal([21u], Build(Holdings, true).Select(a => a.ItemId));

    [Fact]
    [Trait("Spec", "R-409")]
    public void Outfits_still_see_the_worn_gear()
        => Assert.True(Holdings.Retainers.SetEquals([11u, 21u]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-409")]
    public void A_copy_in_the_retainer_inventory_still_counts()
        => Assert.Equal([AdviceSource.Retainers], Assert.Single(Build(new OwnershipSnapshot(retainers: [11u], retainerGear: [11u]), true)).Locations);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-409")]
    public void The_cache_keeps_worn_gear_apart()
    {
        var cache = Core.Ownership.OwnershipCacheMerger.Merge(null, 1, new Dictionary<string, Core.Ownership.LiveReading>
        {
            [Core.Ownership.SourceKeys.Retainer(7)] = new([21u]),
            [Core.Ownership.SourceKeys.RetainerGear(7)] = new([11u]),
        }, DateTimeOffset.UnixEpoch);
        var snapshot = Core.Ownership.OwnershipCacheMerger.ToSnapshot(cache);
        Assert.Equal([21u], snapshot.RetainerStock);
        Assert.Equal([11u], snapshot.RetainerGear);
        Assert.DoesNotContain(OwnershipSource.Retainers, snapshot.UnknownSources);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-409")]
    public void Worn_gear_alone_does_not_mark_the_retainers_as_read()
    {
        var cache = Core.Ownership.OwnershipCacheMerger.Merge(null, 1, new Dictionary<string, Core.Ownership.LiveReading>
        {
            [Core.Ownership.SourceKeys.RetainerGear(7)] = new([11u]),
        }, DateTimeOffset.UnixEpoch);
        Assert.Contains(OwnershipSource.Retainers, Core.Ownership.OwnershipCacheMerger.ToSnapshot(cache).UnknownSources);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-409")]
    public void A_malformed_gear_key_is_ignored()
    {
        var cache = Core.Ownership.OwnershipCacheMerger.Merge(null, 1, new Dictionary<string, Core.Ownership.LiveReading>
        {
            ["retainergear:abc"] = new([11u]),
        }, DateTimeOffset.UnixEpoch);
        Assert.Empty(Core.Ownership.OwnershipCacheMerger.ToSnapshot(cache).RetainerGear);
    }
}

[Trait("Feature", "F39")]
public sealed class AdviceHeaderTests
{
    private static readonly Advice[] Advices =
    [
        new(5, AdviceKind.Dispose, [AdviceSource.Bags], [], new AdviceSet(1, "Tenue", 3, 5), [Disposal.Market]),
        new(6, AdviceKind.Learn, [AdviceSource.Saddlebag], [AdviceData.Target(false)], null, []),
        new(7, AdviceKind.Learn, [AdviceSource.Bags], [AdviceData.Target(false, 9)], null, []),
    ];

    private static IReadOnlyList<ItemRow> Rows(string? search)
        => AdviceRows.Rows(Advices, id => $"Objet {id}", _ => 0, k => k.ToString(), Language.French, search);

    [Fact]
    [Trait("Spec", "R-410")]
    public void Search_matches_the_name()
        => Assert.Equal(["À apprendre (1)", "Objet 6"], Rows("objet 6").Select(r => r.Name));

    [Fact]
    [Trait("Spec", "R-410")]
    public void Search_matches_the_detail()
        => Assert.Equal([5u], Rows("TENUE").Where(r => !r.IsHeader).Select(r => r.Id));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-410")]
    public void Blank_search_keeps_everything()
        => Assert.Equal(Rows(null), Rows("   "));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-410")]
    public void Search_without_match_gives_no_row()
        => Assert.Empty(Rows("zzz")); // R-411: was also checking the removed banner

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-410")]
    public void Group_headers_never_match_on_their_own()
        => Assert.Empty(Rows("apprendre"));
}

[Trait("Feature", "F39")]
public sealed class AdviceProgressTests
{
    [Fact]
    [Trait("Spec", "R-412")]
    public void Learning_advances()
        => Assert.True(Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [5u]), unlocks: _ => [AdviceData.Target(false)])).Advances);

    [Fact]
    [Trait("Spec", "R-412")]
    public void Completing_an_outfit_advances()
        => Assert.All(AdviceData.Build(new OwnershipSnapshot(inventory: [11u, 12u], retainers: [13u])), a => Assert.True(a.Advances));

    [Fact]
    [Trait("Spec", "R-412")]
    public void A_plain_dresser_piece_does_not_advance()
        => Assert.False(Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [11u]))).Advances);

    [Fact]
    [Trait("Spec", "R-412")]
    public void Rows_carry_the_mark()
    {
        var advices = new[] { new Advice(5, AdviceKind.Learn, [AdviceSource.Bags], [AdviceData.Target(false)], null, []) { Advances = true } };
        var rows = AdviceRows.Rows(advices, _ => "x", _ => 0, k => k.ToString(), Language.French);
        Assert.False(rows[0].Advances); // the header
        Assert.True(rows[1].Advances);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-412")]
    public void Disposing_never_advances()
        => Assert.All(AdviceData.Build(new OwnershipSnapshot(inventory: [5u, 11u], armoire: [11u]), unlocks: id => id == 5 ? [AdviceData.Target(true)] : []),
            a => Assert.False(a.Advances));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-412")]
    public void An_armoire_piece_completing_its_set_advances()
    {
        var advices = AdviceData.Build(new OwnershipSnapshot(inventory: [21u], dresser: [22u]), armoire: new HashSet<uint> { 21 });
        var advice = Assert.Single(advices);
        Assert.Equal(AdviceKind.StoreArmoire, advice.Kind);
        Assert.True(advice.Advances);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-412")]
    public void An_armoire_piece_of_an_unfinished_set_does_not_advance()
        => Assert.False(Assert.Single(AdviceData.Build(new OwnershipSnapshot(inventory: [11u]), armoire: new HashSet<uint> { 11 })).Advances);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-412")]
    public void Unknown_unlock_state_is_not_marked()
        => Assert.Empty(AdviceData.Build(new OwnershipSnapshot(inventory: [5u]), unlocks: _ => [AdviceData.Target(null)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-412")]
    public void The_mark_changes_row_equality()
    {
        var row = new ItemRow(1, 0, "x", RowStatus.Unknown, string.Empty, string.Empty);
        Assert.NotEqual(row, row with { Advances = true });
    }
}

[Trait("Feature", "F39")]
public sealed class AdviceRetainerNameTests
{
    private static readonly OwnershipSnapshot Holdings = new(
        retainers: [21u, 22u],
        retainerGear: [11u],
        retainerHoldings: [new RetainerHolding("Zoé", [21u], [11u]), new RetainerHolding("Alice", [21u, 22u], []), new RetainerHolding(null, [22u], [])]);

    private static Advice Of(uint item, bool skipGear = false)
    {
        var catalog = new[] { AdviceData.Small, AdviceData.Other };
        var resolver = new OwnershipResolver(catalog);
        var progress = catalog.Select(s => SetProgressCalculator.Compute(s, resolver, Holdings, ProgressOptions.Default)).ToList();
        return Advisor.Build(new AdviceInput(Holdings, _ => [], progress, new HashSet<uint>(), _ => new DisposalFacts(false, false, false)) { SkipRetainerGear = skipGear })
            .Single(a => a.ItemId == item);
    }

    [Fact]
    [Trait("Spec", "R-414")]
    public void Retainers_holding_the_item_are_named_alphabetically()
        => Assert.Equal(["Alice", "Zoé"], Of(21).RetainerNames);

    [Fact]
    [Trait("Spec", "R-414")]
    public void The_detail_names_the_retainers()
        => Assert.StartsWith("Servants (Alice, Zoé)", AdviceRows.Detail(Of(21), k => k.ToString(), Language.French), StringComparison.Ordinal);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-414")]
    public void Unnamed_retainers_are_left_out()
        => Assert.Equal(["Alice"], Of(22).RetainerNames);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-414")]
    public void Worn_gear_names_its_retainer_unless_skipped()
    {
        Assert.Equal(["Zoé"], Of(11).RetainerNames);
        Assert.Throws<InvalidOperationException>(() => Of(11, skipGear: true)); // R-409: no advice at all then
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-414")]
    public void No_name_gives_the_plain_label()
    {
        var advice = new Advice(5, AdviceKind.Dispose, [AdviceSource.Retainers], [], null, [Disposal.Discard]);
        Assert.Equal("Servants; à jeter", AdviceRows.Detail(advice, k => k.ToString(), Language.French));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-414")]
    public void The_cache_keeps_the_name()
    {
        var cache = Core.Ownership.OwnershipCacheMerger.Merge(null, 1, new Dictionary<string, Core.Ownership.LiveReading>
        {
            [Core.Ownership.SourceKeys.Retainer(7)] = new([21u], Label: "Alice"),
            [Core.Ownership.SourceKeys.RetainerGear(7)] = new([11u]),
        }, DateTimeOffset.UnixEpoch);
        var back = Core.Ownership.OwnershipCacheSerializer.TryDeserialize(Core.Ownership.OwnershipCacheSerializer.Serialize(cache))!;
        var holding = Assert.Single(Core.Ownership.OwnershipCacheMerger.ToSnapshot(back).RetainerHoldings);
        Assert.Equal("Alice", holding.Name);
        Assert.Equal([11u], holding.Gear);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-414")]
    public void An_old_cache_without_names_still_loads()
    {
        const string json = """{"version":1,"contentId":1,"sources":{"retainer:7":{"items":[21],"setSlots":{},"capturedAt":"2026-01-01T00:00:00.0000000+00:00"}}}""";
        var cache = Core.Ownership.OwnershipCacheSerializer.TryDeserialize(json)!;
        Assert.Null(Assert.Single(Core.Ownership.OwnershipCacheMerger.ToSnapshot(cache).RetainerHoldings).Name);
    }
}

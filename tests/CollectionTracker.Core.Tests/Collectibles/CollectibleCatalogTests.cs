using CollectionTracker.Core.Collectibles;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class CollectibleTestData
{
    public static RawCollectible Row(uint id, string? name = null, uint icon = 1000, int order = 0, byte rarity = 0)
        => new(id, name ?? $"C{id}", icon, order, rarity);

    public static IReadOnlyList<Collectible> Build(params RawCollectible[] rows) => CollectibleCatalogBuilder.Build(CollectibleKind.Minion, rows);

    public static string Describe(IEnumerable<Collectible> catalog)
        => string.Join("\n", catalog.Select(c => $"{c.Kind}:{c.Id}:{c.Name}:{c.Icon}:{c.Order}:{c.Rarity}:[{string.Join(",", c.Variants)}]"));
}

[Trait("Feature", "F12")]
public sealed class CollectibleCatalogTests
{
    [Fact]
    public void Builds_items_sorted_by_id_with_their_attributes()
    {
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.TripleTriadCard,
            [CollectibleTestData.Row(475, "Tiisol Ja", 88475, 460, 3), CollectibleTestData.Row(1, "dodo", 88001, 1, 1)]);

        Assert.Equal([1u, 475u], catalog.Select(c => c.Id));
        var card = catalog[1];
        Assert.Equal((CollectibleKind.TripleTriadCard, "Tiisol Ja", 88475u, 460, (byte)3), (card.Kind, card.Name, card.Icon, card.Order, card.Rarity));
        Assert.Equal([475u], card.Variants);
    }

    [Fact]
    [Trait("Spec", "R-114")]
    public void Variants_are_merged_into_their_target()
    {
        // Real data: minions 72-74 (Merlwyb, Kan-E, Raubahn) are appearances of 71 "dirigeant miniature".
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.Minion,
            [CollectibleTestData.Row(71, "dirigeant miniature"), CollectibleTestData.Row(72, "Merlwyb miniature"), CollectibleTestData.Row(73, "Kan-E miniature"), CollectibleTestData.Row(74, "Raubahn miniature")],
            new Dictionary<uint, uint> { [72] = 71, [73] = 71, [74] = 71 });

        var leader = Assert.Single(catalog);
        Assert.Equal("Dirigeant miniature", leader.Name);
        Assert.Equal([71u, 72u, 73u, 74u], leader.Variants);
    }

    private static List<RawCollectible> Rows(byte[] seeds)
        => [.. (seeds ?? []).Select((b, i) => new RawCollectible((uint)(b % 20), (b % 7) == 0 ? " " : $"N{b % 9}", (uint)(b % 5 == 0 ? 0 : b), i))];

    private static Dictionary<uint, uint> Variants(byte[] seeds)
        => (seeds ?? []).Select(b => ((uint)(b % 20), (uint)(b / 20 % 20))).DistinctBy(p => p.Item1).ToDictionary(p => p.Item1, p => p.Item2);

    [Property]
    [Trait("Spec", "I-110")]
    public bool Ids_are_unique_and_sorted(byte[] rows, byte[] variants)
    {
        var ids = CollectibleCatalogBuilder.Build(CollectibleKind.Mount, Rows(rows), Variants(variants)).Select(c => c.Id).ToList();
        return ids.Zip(ids.Skip(1)).All(p => p.First < p.Second);
    }

    [Property]
    [Trait("Spec", "I-111")]
    public bool Variants_are_well_formed_and_disjoint(byte[] rows, byte[] variants)
    {
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.Mount, Rows(rows), Variants(variants));
        var all = catalog.SelectMany(c => c.Variants).ToList();
        return catalog.All(c => c.Variants.Contains(c.Id) && c.Id == c.Variants.Min() && c.Variants.SequenceEqual(c.Variants.Order()))
               && all.Distinct().Count() == all.Count;
    }

    [Property]
    [Trait("Spec", "I-112")]
    public bool Build_is_deterministic(byte[] rows, byte[] variants)
        => CollectibleTestData.Describe(CollectibleCatalogBuilder.Build(CollectibleKind.Mount, Rows(rows), Variants(variants)))
           == CollectibleTestData.Describe(CollectibleCatalogBuilder.Build(CollectibleKind.Mount, Rows(rows), Variants(variants)));
}

[Trait("Feature", "F12")]
[Trait("Category", "Adversarial")]
public sealed class CollectibleCatalogAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-110")]
    public void Row_zero_is_ignored()
        => Assert.Empty(CollectibleTestData.Build(CollectibleTestData.Row(0, "0")));

    [Theory]
    [Trait("Spec", "R-111")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t")]
    public void Blank_names_are_ignored(string? name)
        => Assert.Empty(CollectibleTestData.Build(new RawCollectible(5, name, 1000, 0)));

    [Fact]
    [Trait("Spec", "R-112")]
    public void Unreleased_rows_without_icon_are_ignored()
        => Assert.Empty(CollectibleTestData.Build(CollectibleTestData.Row(103, "Red Baron", icon: 0)));

    [Fact]
    [Trait("Spec", "R-113")]
    public void Duplicate_ids_keep_the_first_row()
        => Assert.Equal("First", Assert.Single(CollectibleTestData.Build(CollectibleTestData.Row(5, "first"), CollectibleTestData.Row(5, "second"))).Name);

    [Fact]
    [Trait("Spec", "R-114")]
    public void Variant_whose_target_is_missing_or_invalid_is_listed_alone()
    {
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.Minion,
            [CollectibleTestData.Row(10), CollectibleTestData.Row(11), CollectibleTestData.Row(12, icon: 0), CollectibleTestData.Row(13)],
            new Dictionary<uint, uint> { [10] = 999, [11] = 12, [13] = 13 });

        Assert.Equal([10u, 11u, 13u], catalog.Select(c => c.Id));
        Assert.All(catalog, c => Assert.Single(c.Variants));
    }

    [Fact]
    [Trait("Spec", "R-114")]
    public void Chains_and_cycles_do_not_merge_transitively()
    {
        // 20 -> 21 -> 22: 21 is a variant of 22, so 20 (variant of a variant) is listed alone. 30 <-> 31: both are variants, both listed alone.
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.Mount,
            [CollectibleTestData.Row(20), CollectibleTestData.Row(21), CollectibleTestData.Row(22), CollectibleTestData.Row(30), CollectibleTestData.Row(31)],
            new Dictionary<uint, uint> { [20] = 21, [21] = 22, [30] = 31, [31] = 30 });

        // 21 merges into 22; by I-111 the merged item's id is min(variants) = 21.
        Assert.Equal([20u, 21u, 30u, 31u], catalog.Select(c => c.Id));
        Assert.Equal([21u, 22u], catalog.Single(c => c.Id == 21).Variants);
    }

    [Fact]
    [Trait("Spec", "I-111")]
    public void Variant_with_lower_id_than_its_target_becomes_the_representative_id()
    {
        // The target keeps its name/icon, but id = min(variants) keeps I-111 and lookups stable.
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.Minion,
            [CollectibleTestData.Row(5, "variant"), CollectibleTestData.Row(9, "target", icon: 4242)],
            new Dictionary<uint, uint> { [5] = 9 });

        var item = Assert.Single(catalog);
        Assert.Equal((5u, "Target", 4242u), (item.Id, item.Name, item.Icon));
        Assert.Equal([5u, 9u], item.Variants);
    }

    [Fact]
    public void Null_rows_are_rejected()
        => Assert.Throws<ArgumentNullException>(() => CollectibleCatalogBuilder.Build(CollectibleKind.Mount, null!));
}

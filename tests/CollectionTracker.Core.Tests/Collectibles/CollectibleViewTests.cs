using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class ViewTestData
{
    public static Collectible Item(uint id, string name, int order = 0, params uint[] extraVariants)
        => new(CollectibleKind.Mount, id, name, 1000, order, 0, [id, .. extraVariants]);

    public static SourceMetadata Meta(params (uint Id, string Category, string Label)[] entries)
        => new(entries.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => (IReadOnlyList<SetSource>)[.. g.Select(e => new SetSource(e.Category, e.Label))]));

    public static readonly IReadOnlyList<Collectible> Catalog =
    [
        Item(1, "Chocobo de compagnie", 10),
        Item(2, "Licorne", 30),
        Item(3, "Éclair céleste", 20),
        Item(4, "Pégase", 40, 44),
    ];

    public static readonly SourceMetadata Sources = Meta((1, "Quest", "Ma vie de chocobo"), (2, "Premium", "Online Store"), (44, "Event", "Moonfire"));

    public static CollectibleView View(Func<uint, bool>? unlocked) => CollectibleViewBuilder.Build(Catalog, unlocked, Sources);

    public static IReadOnlyList<uint> Ids(IEnumerable<CollectibleEntry> entries) => [.. entries.Select(e => e.Item.Id)];

    public static HashSet<string> Cats(params string[] c) => [.. c];
}

[Trait("Feature", "F13")]
public sealed class CollectibleViewTests
{
    [Fact]
    [Trait("Spec", "R-123")]
    public void Summary_counts_owned_over_the_whole_catalog()
    {
        var view = ViewTestData.View(id => id is 1 or 3);

        Assert.True(view.Known);
        Assert.Equal((2, 4), (view.Owned, view.Total));
        Assert.Equal([true, false, true, false], view.Entries.Select(e => e.Owned));
    }

    [Fact]
    [Trait("Spec", "R-124")]
    public void Categories_are_collected()
        => Assert.Equal(["Event", "Premium", "Quest", SourceCategories.Unknown], ViewTestData.View(_ => false).Categories);

    [Theory]
    [Trait("Spec", "R-128")]
    [InlineData(CollectibleSort.Order, false, new uint[] { 1, 3, 2, 4 })]
    [InlineData(CollectibleSort.Name, false, new uint[] { 1, 3, 2, 4 })]
    [InlineData(CollectibleSort.Id, true, new uint[] { 4, 3, 2, 1 })]
    public void Sorting(CollectibleSort sort, bool descending, uint[] expected)
        => Assert.Equal(expected, ViewTestData.Ids(CollectibleQueryEngine.Apply(ViewTestData.View(_ => false).Entries, new CollectibleQuery(Sort: sort, Descending: descending), known: true)));

    [Theory]
    [Trait("Spec", "R-126")]
    [InlineData(OwnershipFilter.Owned, new uint[] { 1, 3 })]
    [InlineData(OwnershipFilter.Missing, new uint[] { 2, 4 })]
    public void Ownership_filter(OwnershipFilter filter, uint[] expected)
    {
        var view = ViewTestData.View(id => id is 1 or 3);
        Assert.Equal(expected, ViewTestData.Ids(CollectibleQueryEngine.Apply(view.Entries, new CollectibleQuery(Ownership: filter), view.Known)));
    }

    [Fact]
    [Trait("Spec", "R-125")]
    public void Text_search_ignores_case_and_accents()
        => Assert.Equal([3u], ViewTestData.Ids(CollectibleQueryEngine.Apply(ViewTestData.View(_ => false).Entries, new CollectibleQuery("ECLAIR"), known: true)));

    private static List<CollectibleEntry> RandomEntries(byte[] seeds)
        => [.. (seeds ?? []).Select((b, i) => new CollectibleEntry(
            ViewTestData.Item((uint)i + 1, (b % 3) switch { 0 => "Éclair", 1 => "eclat", _ => "Licorne" }, b % 4),
            b % 2 == 0,
            b % 5 == 0 ? [] : [new SetSource((b % 3) switch { 0 => "Event", 1 => "Premium", _ => "Quest" }, "")]))];

    private static CollectibleQuery RandomQuery(byte q) => new(
        (q % 3) switch { 0 => null, 1 => "ecla", _ => "LIC" },
        (OwnershipFilter)(q % 3),
        q % 5 == 0 ? ViewTestData.Cats("Event", "Unknown") : null,
        q % 7 == 0 ? ViewTestData.Cats("premium") : null,
        (CollectibleSort)(q % 3),
        q % 2 == 0);

    [Property]
    [Trait("Spec", "I-120")]
    public bool Filter_is_a_restriction(byte[] seeds, byte q, bool known)
    {
        var entries = RandomEntries(seeds);
        var result = CollectibleQueryEngine.Apply(entries, RandomQuery(q), known);
        return result.All(entries.Contains) && result.Distinct().Count() == result.Count;
    }

    [Property]
    [Trait("Spec", "I-120")]
    public bool Filter_is_idempotent_and_neutral_keeps_all(byte[] seeds, byte q, bool known)
    {
        var entries = RandomEntries(seeds);
        var once = CollectibleQueryEngine.Apply(entries, RandomQuery(q), known);
        return once.SequenceEqual(CollectibleQueryEngine.Apply(once, RandomQuery(q), known))
               && CollectibleQueryEngine.Apply(entries, CollectibleQuery.Neutral, known).Count == entries.Count;
    }
}

[Trait("Feature", "F13")]
[Trait("Category", "Adversarial")]
public sealed class CollectibleViewAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-120")]
    public void Unlocking_only_a_variant_owns_the_item()
    {
        var view = ViewTestData.View(id => id == 44);
        Assert.True(view.Entries.Single(e => e.Item.Id == 4).Owned);
        Assert.Equal(1, view.Owned);
    }

    [Fact]
    [Trait("Spec", "R-121")]
    public void Unknown_unlock_state_owns_nothing_and_ignores_the_ownership_filter()
    {
        var view = ViewTestData.View(null);

        Assert.False(view.Known);
        Assert.Equal((0, 4), (view.Owned, view.Total));
        Assert.Equal(4, CollectibleQueryEngine.Apply(view.Entries, new CollectibleQuery(Ownership: OwnershipFilter.Owned), view.Known).Count);
        Assert.Equal(4, CollectibleQueryEngine.Apply(view.Entries, new CollectibleQuery(Ownership: OwnershipFilter.Missing), view.Known).Count);
    }

    [Fact]
    [Trait("Spec", "R-122")]
    public void Sources_of_variants_are_merged_without_duplicates()
    {
        var catalog = new[] { ViewTestData.Item(4, "Pégase", 0, 44, 45) };
        var meta = ViewTestData.Meta((4, "Event", "Moonfire"), (44, "Event", "Moonfire"), (45, "Premium", "Online Store"));

        var entry = Assert.Single(CollectibleViewBuilder.Build(catalog, _ => false, meta).Entries);
        Assert.Equal([new SetSource("Event", "Moonfire"), new SetSource("Premium", "Online Store")], entry.Sources);
    }

    [Fact]
    public void Throwing_unlock_callback_is_not_swallowed_but_unknown_ids_are_simply_not_owned()
    {
        // The callback is the plugin's IUnlockState adapter: a bug there must surface, not silently show 0 owned.
        Assert.Throws<InvalidOperationException>(() => ViewTestData.View(_ => throw new InvalidOperationException()));
        Assert.Equal(0, ViewTestData.View(id => id > 1000).Owned);
    }

    [Fact]
    [Trait("Spec", "R-127")]
    public void Exclude_wins_and_missing_metadata_is_unknown()
    {
        var entries = ViewTestData.View(_ => false).Entries;

        Assert.Equal([3u], ViewTestData.Ids(CollectibleQueryEngine.Apply(entries, new CollectibleQuery(IncludeCategories: ViewTestData.Cats("UNKNOWN")), true)));
        Assert.Empty(CollectibleQueryEngine.Apply(entries, new CollectibleQuery(IncludeCategories: ViewTestData.Cats("premium"), ExcludeCategories: ViewTestData.Cats("PREMIUM")), true));
    }

    [Theory]
    [Trait("Spec", "R-125")]
    [InlineData("\0")]
    [InlineData("   ")]
    [InlineData("\u00AD")]
    public void Ignorable_text_matches_everything(string text)
        => Assert.Equal(4, CollectibleQueryEngine.Apply(ViewTestData.View(_ => false).Entries, new CollectibleQuery(text), true).Count);

    [Fact]
    [Trait("Spec", "R-128")]
    public void Ties_are_broken_by_id_even_when_descending()
    {
        CollectibleEntry E(uint id, string name, int order) => new(ViewTestData.Item(id, name, order), false, []);
        List<CollectibleEntry> entries = [E(30, "Same", 1), E(10, "same", 1), E(20, "Sàme", 1)];

        Assert.Equal([10u, 20u, 30u], ViewTestData.Ids(CollectibleQueryEngine.Apply(entries, new CollectibleQuery(Sort: CollectibleSort.Order, Descending: true), true)));
        Assert.Equal([10u, 20u, 30u], ViewTestData.Ids(CollectibleQueryEngine.Apply(entries, new CollectibleQuery(Sort: CollectibleSort.Name, Descending: true), true)));
    }

    [Fact]
    public void Empty_catalog_and_null_arguments()
    {
        var view = CollectibleViewBuilder.Build([], _ => true, SourceMetadata.Empty);
        Assert.Equal((0, 0), (view.Owned, view.Total));
        Assert.Empty(view.Categories);
        Assert.Throws<ArgumentNullException>(() => CollectibleViewBuilder.Build(null!, null, SourceMetadata.Empty));
        Assert.Throws<ArgumentNullException>(() => CollectibleQueryEngine.Apply(null!, CollectibleQuery.Neutral, true));
    }
}

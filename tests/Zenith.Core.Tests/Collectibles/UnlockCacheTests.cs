using Zenith.Core.Collectibles;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Collectibles;

internal static class UnlockData
{
    public static Dictionary<CollectibleKind, IReadOnlySet<uint>> Live(params (CollectibleKind Kind, uint[] Ids)[] entries)
        => entries.ToDictionary(e => e.Kind, e => (IReadOnlySet<uint>)e.Ids.ToHashSet());

    public static UnlockCache Cache(params (CollectibleKind Kind, uint[] Ids)[] entries)
        => new(entries.ToDictionary(e => e.Kind, e => (IEnumerable<uint>)e.Ids));

    public static Dictionary<CollectibleKind, IReadOnlySet<uint>> Random(byte[]? seeds)
        => (seeds ?? []).GroupBy(b => (CollectibleKind)(b % Enum.GetValues<CollectibleKind>().Length))
            .ToDictionary(g => g.Key, g => (IReadOnlySet<uint>)g.Select(b => (uint)b + 1).ToHashSet());
}

[Trait("Feature", "F17")]
public sealed class UnlockCacheTests
{
    [Fact]
    [Trait("Spec", "R-160")]
    public void Frames_seen_in_the_portrait_editor_stay_unlocked_once_it_is_closed()
    {
        var editorOpen = UnlockCache.Empty.Merge(UnlockData.Live((CollectibleKind.PortraitFrame, [12, 44]), (CollectibleKind.Emote, [5])));
        var editorClosed = editorOpen.Merge(UnlockData.Live((CollectibleKind.PortraitFrame, []), (CollectibleKind.Emote, [5, 6])));

        Assert.Equal([12u, 44u], editorClosed.For(CollectibleKind.PortraitFrame).Order());
        Assert.Equal([5u, 6u], editorClosed.For(CollectibleKind.Emote).Order());
        Assert.Empty(editorClosed.For(CollectibleKind.Mount));
    }

    [Fact]
    [Trait("Spec", "R-162")]
    public void Serializes_to_the_documented_format()
    {
        var json = UnlockData.Cache((CollectibleKind.PortraitFrame, [44, 12])).Serialize();
        Assert.Contains("\"version\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"PortraitFrame\"", json, StringComparison.Ordinal);
        Assert.True(UnlockCache.TryParse(json)!.SameContent(UnlockData.Cache((CollectibleKind.PortraitFrame, [12, 44]))));
    }

    [Property]
    [Trait("Spec", "I-160")]
    public bool Merge_is_increasing_idempotent_and_commutative(byte[] a, byte[] b)
    {
        static Dictionary<CollectibleKind, IReadOnlySet<uint>> Kept(byte[] seeds) => UnlockData.Random(seeds).Where(l => !Standings.IsRanked(l.Key)).ToDictionary(); // R-1542
        var c = UnlockCache.Empty.Merge(Kept(a));
        var live = Kept(b);
        var merged = c.Merge(live);
        return Enum.GetValues<CollectibleKind>().All(k =>
                   c.For(k).IsSubsetOf(merged.For(k)) && (!live.TryGetValue(k, out var l) || l.IsSubsetOf(merged.For(k))))
               && merged.Merge(live).SameContent(merged)
               && UnlockCache.Empty.Merge(live).Merge(Kept(a)).SameContent(merged);
    }

    [Property]
    [Trait("Spec", "I-160")]
    public bool Round_trips(byte[] a)
    {
        var c = UnlockCache.Empty.Merge(UnlockData.Random(a));
        return UnlockCache.TryParse(c.Serialize())?.SameContent(c) == true;
    }
}

[Trait("Feature", "F17")]
[Trait("Category", "Adversarial")]
public sealed class UnlockCacheAdversarialTests
{
    [Theory]
    [Trait("Spec", "R-162")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{ "version": 2, "unlocked": {} }""")]
    [InlineData("""{ "unlocked": {} }""")]
    [InlineData("""{ "version": 1, "unlocked": [] }""")]
    [InlineData("""{ "version": "1", "unlocked": {} }""")]
    public void Invalid_documents_give_no_cache(string? json) => Assert.Null(UnlockCache.TryParse(json));

    [Fact]
    [Trait("Spec", "R-162")]
    public void Unknown_kinds_and_bad_ids_are_skipped()
    {
        var cache = UnlockCache.TryParse("""
            { "version": 1, "unlocked": {
              "PortraitFrame": [12, 0, -1, 1.5, "44", 99999999999, null, 13, 12],
              "Glasses": [1], "7": [1], "minion": [3], "Emote": 5 } }
            """);

        Assert.NotNull(cache);
        Assert.Equal([12u, 13u], cache.For(CollectibleKind.PortraitFrame).Order());
        Assert.Empty(cache.For(CollectibleKind.Minion));
        Assert.Empty(cache.For(CollectibleKind.Emote));
    }

    [Fact]
    [Trait("Spec", "R-160")]
    public void Constructor_drops_zero_and_duplicates()
        => Assert.Equal([3u], UnlockData.Cache((CollectibleKind.Mount, [0, 3, 3])).For(CollectibleKind.Mount));

    [Fact]
    [Trait("Spec", "R-160")]
    public void Live_reading_with_nothing_unlocked_never_shrinks_the_cache()
    {
        var cache = UnlockData.Cache((CollectibleKind.Orchestrion, [1, 2]));
        Assert.True(cache.Merge(UnlockData.Live()).SameContent(cache));
        Assert.True(cache.Merge(UnlockData.Live((CollectibleKind.Orchestrion, []))).SameContent(cache));
    }

    [Fact]
    [Trait("Spec", "R-163")]
    public void Same_content_ignores_order_and_empty_kinds()
    {
        var a = UnlockData.Cache((CollectibleKind.Mount, [2, 1]), (CollectibleKind.Emote, []));
        var b = UnlockData.Cache((CollectibleKind.Mount, [1, 2]));
        Assert.True(a.SameContent(b));
        Assert.False(a.SameContent(UnlockData.Cache((CollectibleKind.Minion, [1, 2]))));
    }

    [Fact]
    [Trait("Spec", "R-162")]
    public void Deeply_nested_or_huge_documents_do_not_throw()
    {
        Assert.Null(UnlockCache.TryParse(new string('[', 10_000)));
        var big = "{ \"version\": 1, \"unlocked\": { \"Mount\": [" + string.Join(",", Enumerable.Range(1, 50_000)) + "] } }";
        Assert.Equal(50_000, UnlockCache.TryParse(big)!.For(CollectibleKind.Mount).Count);
    }

    [Fact]
    [Trait("Spec", "R-162")]
    public void Duplicate_kind_keys_are_unioned()
        => Assert.Equal([1u, 2u], UnlockCache.TryParse("""{ "version": 1, "unlocked": { "Mount": [1], "Mount": [2] } }""")!.For(CollectibleKind.Mount).Order());
}

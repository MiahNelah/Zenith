using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Ownership;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Ownership;

internal static class CacheTestData
{
    public const ulong Me = 0x0040_0000_1234_5678;
    public static readonly DateTimeOffset T0 = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    public static Dictionary<string, LiveReading> Live(params (string Key, uint[] Items)[] sources)
        => sources.ToDictionary(s => s.Key, s => new LiveReading(s.Items));

    public static OwnershipCache Cache(ulong contentId, params (string Key, uint[] Items)[] sources)
        => new(contentId, sources.ToDictionary(
            s => s.Key,
            s => new SourceEntry(s.Items, new Dictionary<uint, SlotMask>(), T0)));

    public static bool SameContent(OwnershipCache a, OwnershipCache b, bool compareTimes = true)
        => a.ContentId == b.ContentId
           && a.Sources.Count == b.Sources.Count
           && a.Sources.All(kv => b.Sources.TryGetValue(kv.Key, out var o)
               && kv.Value.Items.Order().SequenceEqual(o.Items.Order())
               && kv.Value.SetSlots.Count == o.SetSlots.Count
               && kv.Value.SetSlots.All(s => o.SetSlots.TryGetValue(s.Key, out var m) && m == s.Value)
               && (!compareTimes || kv.Value.CapturedAt == o.CapturedAt));
}

[Trait("Feature", "F9")]
public sealed class OwnershipCacheTests
{
    [Fact]
    [Trait("Spec", "R-80")]
    public void Live_reading_replaces_cache_and_unavailable_keeps_it()
    {
        var cached = CacheTestData.Cache(CacheTestData.Me, (SourceKeys.Dresser, [1]), (SourceKeys.Armoire, [2]));
        var now = CacheTestData.T0.AddHours(1);

        var merged = OwnershipCacheMerger.Merge(cached, CacheTestData.Me, CacheTestData.Live((SourceKeys.Dresser, [3])), now);

        Assert.Equal([3u], merged.Sources[SourceKeys.Dresser].Items);
        Assert.Equal(now, merged.Sources[SourceKeys.Dresser].CapturedAt);
        Assert.Equal([2u], merged.Sources[SourceKeys.Armoire].Items);
        Assert.Equal(CacheTestData.T0, merged.Sources[SourceKeys.Armoire].CapturedAt);
    }

    [Fact]
    public void Snapshot_exposes_every_source_and_dresser_sets()
    {
        var live = new Dictionary<string, LiveReading>
        {
            [SourceKeys.Dresser] = new([1, 100], new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Head) }),
            [SourceKeys.Armoire] = new([2]),
            [SourceKeys.Inventory] = new([3]),
            [SourceKeys.Saddlebag] = new([4]),
            [SourceKeys.Retainer(1)] = new([5]),
        };

        var snapshot = OwnershipCacheMerger.ToSnapshot(OwnershipCacheMerger.Merge(null, CacheTestData.Me, live, CacheTestData.T0));

        Assert.Equal((true, true, true, true, true), (snapshot.Dresser.Contains(1), snapshot.Armoire.Contains(2), snapshot.Inventory.Contains(3), snapshot.Saddlebag.Contains(4), snapshot.Retainers.Contains(5)));
        Assert.True(snapshot.RegisteredSlots(100).Contains(EquipSlot.Head));
        Assert.Empty(snapshot.UnknownSources);
    }

    private static OwnershipCache RandomCache(ulong contentId, byte[] seeds, long ticks)
    {
        var sources = new Dictionary<string, SourceEntry>();
        string[] keys = [SourceKeys.Dresser, SourceKeys.Armoire, SourceKeys.Inventory, SourceKeys.Saddlebag, SourceKeys.Retainer(7), SourceKeys.Retainer(ulong.MaxValue)];
        foreach (var (b, i) in (seeds ?? []).Select((b, i) => (b, i)))
        {
            var key = keys[b % keys.Length];
            var items = Enumerable.Range(0, b % 5).Select(k => (uint)(b * 31 + k)).Distinct().ToArray();
            var slots = b % 2 == 0 ? new Dictionary<uint, SlotMask> { [(uint)b + 1] = new((ushort)(b * 7)) } : [];
            sources[key] = new SourceEntry(items, slots, new DateTimeOffset(Math.Abs(ticks % DateTimeOffset.MaxValue.Ticks), TimeSpan.Zero).AddTicks(i));
        }

        return new OwnershipCache(contentId, sources);
    }

    [Property]
    [Trait("Spec", "I-80")]
    public bool Serialization_round_trips(ulong contentId, byte[] seeds, long ticks)
    {
        var cache = RandomCache(contentId, seeds, ticks);
        return OwnershipCacheSerializer.TryDeserialize(OwnershipCacheSerializer.Serialize(cache)) is { } back
               && CacheTestData.SameContent(cache, back);
    }

    [Property]
    [Trait("Spec", "I-81")]
    public bool Merging_twice_with_the_same_reading_is_stable(byte[] cacheSeeds, byte[] liveSeeds)
    {
        var cached = RandomCache(CacheTestData.Me, cacheSeeds, 0);
        var live = RandomCache(CacheTestData.Me, liveSeeds, 0).Sources.ToDictionary(kv => kv.Key, kv => new LiveReading(kv.Value.Items, kv.Value.SetSlots));
        var once = OwnershipCacheMerger.Merge(cached, CacheTestData.Me, live, CacheTestData.T0);
        var twice = OwnershipCacheMerger.Merge(once, CacheTestData.Me, live, CacheTestData.T0.AddMinutes(5));
        return CacheTestData.SameContent(once, twice, compareTimes: false);
    }
}

[Trait("Feature", "F9")]
[Trait("Category", "Adversarial")]
public sealed class OwnershipCacheAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-81")]
    public void Empty_loaded_source_overrides_non_empty_cache()
    {
        var cached = CacheTestData.Cache(CacheTestData.Me, (SourceKeys.Saddlebag, [1, 2, 3]));
        var merged = OwnershipCacheMerger.Merge(cached, CacheTestData.Me, CacheTestData.Live((SourceKeys.Saddlebag, [])), CacheTestData.T0);

        Assert.Empty(merged.Sources[SourceKeys.Saddlebag].Items);
        Assert.DoesNotContain(OwnershipSource.Saddlebag, OwnershipCacheMerger.ToSnapshot(merged).UnknownSources);
    }

    [Fact]
    [Trait("Spec", "R-82")]
    public void Cache_of_another_character_is_ignored()
    {
        var foreign = CacheTestData.Cache(CacheTestData.Me + 1, (SourceKeys.Armoire, [9]));
        var merged = OwnershipCacheMerger.Merge(foreign, CacheTestData.Me, CacheTestData.Live((SourceKeys.Inventory, [1])), CacheTestData.T0);

        Assert.Equal(CacheTestData.Me, merged.ContentId);
        Assert.False(merged.Sources.ContainsKey(SourceKeys.Armoire));
    }

    [Theory]
    [Trait("Spec", "R-83")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{ "version": 99, "contentId": 1, "sources": {} }""")]
    [InlineData("""{ "version": 1, "contentId": "abc", "sources": {} }""")]
    [InlineData("""{ "version": 1, "contentId": 1, "sources": { "dresser": { "items": [ -5 ], "capturedAt": "2026-01-01T00:00:00Z" } } }""")]
    [InlineData("""{ "version": 1, "contentId": 1, "sources": { "dresser": { "items": [ 1 ], "capturedAt": "not a date" } } }""")]
    [InlineData("""{ "version": 1, "contentId": 1, "sources": null }""")]
    public void Unreadable_cache_is_treated_as_absent(string? json)
        => Assert.Null(OwnershipCacheSerializer.TryDeserialize(json));

    [Fact]
    [Trait("Spec", "R-84")]
    public void Retainers_are_independent_and_unioned()
    {
        var cached = CacheTestData.Cache(CacheTestData.Me, (SourceKeys.Retainer(1), [10]), (SourceKeys.Retainer(2), [20]));
        var merged = OwnershipCacheMerger.Merge(cached, CacheTestData.Me, CacheTestData.Live((SourceKeys.Retainer(1), [11])), CacheTestData.T0);
        var snapshot = OwnershipCacheMerger.ToSnapshot(merged);

        Assert.Equal([20u], merged.Sources[SourceKeys.Retainer(2)].Items);
        Assert.Equal(new uint[] { 11, 20 }, snapshot.Retainers.Order());
    }

    [Fact]
    [Trait("Spec", "R-80")]
    public void Live_reading_wins_even_if_cache_claims_a_future_capture()
    {
        var future = new OwnershipCache(CacheTestData.Me, new Dictionary<string, SourceEntry>
        {
            [SourceKeys.Armoire] = new([1], new Dictionary<uint, SlotMask>(), DateTimeOffset.MaxValue),
        });

        var merged = OwnershipCacheMerger.Merge(future, CacheTestData.Me, CacheTestData.Live((SourceKeys.Armoire, [2])), CacheTestData.T0);

        Assert.Equal([2u], merged.Sources[SourceKeys.Armoire].Items);
        Assert.Equal(CacheTestData.T0, merged.Sources[SourceKeys.Armoire].CapturedAt);
    }

    [Fact]
    [Trait("Spec", "R-85")]
    public void Missing_sources_are_reported_unknown()
    {
        var snapshot = OwnershipCacheMerger.ToSnapshot(OwnershipCacheMerger.Merge(null, CacheTestData.Me, CacheTestData.Live((SourceKeys.Inventory, [1])), CacheTestData.T0));

        Assert.Equal(
            new[] { OwnershipSource.Dresser, OwnershipSource.Armoire, OwnershipSource.Saddlebag, OwnershipSource.Retainers },
            snapshot.UnknownSources.Order());
    }

    [Fact]
    public void Unknown_or_malformed_keys_do_not_leak_into_the_snapshot()
    {
        var cache = CacheTestData.Cache(CacheTestData.Me, ("foo", [1]), ("retainer", [2]), ("RETAINER:3", [3]), (SourceKeys.RetainerPrefix + "x", [4]));
        var snapshot = OwnershipCacheMerger.ToSnapshot(cache);

        Assert.Empty(snapshot.Retainers);
        Assert.Empty(snapshot.Dresser);
        Assert.Contains(OwnershipSource.Retainers, snapshot.UnknownSources);
    }

    [Fact]
    public void Same_content_ignores_capture_times_and_item_order_but_not_items()
    {
        var a = OwnershipCacheMerger.Merge(null, CacheTestData.Me, CacheTestData.Live((SourceKeys.Dresser, [1, 2])), CacheTestData.T0);
        var b = OwnershipCacheMerger.Merge(null, CacheTestData.Me, CacheTestData.Live((SourceKeys.Dresser, [2, 1])), CacheTestData.T0.AddDays(1));
        var c = OwnershipCacheMerger.Merge(null, CacheTestData.Me, CacheTestData.Live((SourceKeys.Dresser, [2, 1, 3])), CacheTestData.T0);
        var d = OwnershipCacheMerger.Merge(null, CacheTestData.Me + 1, CacheTestData.Live((SourceKeys.Dresser, [1, 2])), CacheTestData.T0);

        Assert.True(OwnershipCacheMerger.SameContent(a, b));
        Assert.False(OwnershipCacheMerger.SameContent(a, c));
        Assert.False(OwnershipCacheMerger.SameContent(a, d));
        Assert.False(OwnershipCacheMerger.SameContent(a, null));
    }

    [Fact]
    public void Same_content_detects_set_slot_changes()
    {
        var a = OwnershipCacheMerger.Merge(null, CacheTestData.Me, new Dictionary<string, LiveReading>
        {
            [SourceKeys.Dresser] = new([100], new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Head) }),
        }, CacheTestData.T0);
        var b = OwnershipCacheMerger.Merge(a, CacheTestData.Me, new Dictionary<string, LiveReading>
        {
            [SourceKeys.Dresser] = new([100], new Dictionary<uint, SlotMask> { [100] = SlotMask.Of(EquipSlot.Head, EquipSlot.Body) }),
        }, CacheTestData.T0);

        Assert.False(OwnershipCacheMerger.SameContent(a, b));
    }

    [Fact]
    public void Null_arguments_are_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => OwnershipCacheMerger.Merge(null, CacheTestData.Me, null!, CacheTestData.T0));
        Assert.Throws<ArgumentNullException>(() => OwnershipCacheMerger.ToSnapshot(null!));
        Assert.Throws<ArgumentNullException>(() => OwnershipCacheSerializer.Serialize(null!));
    }
}

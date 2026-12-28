using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Collectibles;

internal static class F45Data
{
    public static DutyRow Duty(uint id, uint type = 2, string? ui = null, int? expansion = 0, int sort = 1, uint instance = 7, string? name = "le Temple")
        => new(id, instance, name, 61801, 50, type, ui, sort, expansion);

    public static IReadOnlyDictionary<CollectibleKind, IReadOnlySet<uint>> Live(params uint[] ids)
        => new Dictionary<CollectibleKind, IReadOnlySet<uint>> { [CollectibleKind.Dungeon] = ids.ToHashSet() };
}

[Trait("Feature", "F45")]
public sealed class F45Tests
{
    [Fact]
    [Trait("Spec", "R-480")]
    public void Each_tab_keeps_its_types()
    {
        DutyRow[] rows = [F45Data.Duty(1), F45Data.Duty(2, 5), F45Data.Duty(3, 28), F45Data.Duty(4, 37), F45Data.Duty(5, 4, "Trials (Endwalker)")];
        Assert.Equal([1u], Duties.Build(CollectibleKind.Dungeon, rows, Language.French).Rows.Select(r => r.Id));
        Assert.Equal([5u, 3u], Duties.Build(CollectibleKind.Trial, rows, Language.French).Rows.Select(r => r.Id));
        Assert.Equal([2u], Duties.Build(CollectibleKind.Raid, rows, Language.French).Rows.Select(r => r.Id));
        Assert.Equal([4u], Duties.Build(CollectibleKind.AllianceRaid, rows, Language.French).Rows.Select(r => r.Id)); // R-1740
    }

    [Theory]
    [InlineData(5u, "Savage Raids (Heavensward)", Duties.SavageRaid)]
    [InlineData(5u, "Alliance Raids (Dawntrail)", Duties.AllianceRaid)]
    [InlineData(5u, "Raids (A Realm Reborn)", Duties.NormalRaid)]
    [InlineData(28u, "", Duties.UltimateRaid)]
    [InlineData(37u, null, Duties.ChaoticRaid)]
    [Trait("Spec", "R-481")]
    public void Raid_categories(uint type, string? ui, string expected) => Assert.Equal(expected, Duties.Category(type, ui));

    [Fact]
    [Trait("Spec", "R-483")]
    public void Unlocked_then_done()
    {
        var c = Duties.Build(CollectibleKind.Dungeon, [F45Data.Duty(1), F45Data.Duty(2), F45Data.Duty(3)], Language.French);
        var view = F44Data.View(CollectibleKind.Dungeon, c.Rows, c.Sources, new HashSet<uint> { 1 }, new HashSet<uint> { 2 });
        Assert.Equal([(true, true), (false, true), (false, false)], view.Entries.Select(e => (e.Owned, e.Available)));
        uint[] Shown(OwnershipFilter f) => [.. CollectibleQueryEngine.Apply(view.Entries, new CollectibleQuery(Ownership: f), true).Select(e => e.Item.Id)];
        Assert.Equal([2u], Shown(OwnershipFilter.Available));
        Assert.Equal([3u], Shown(OwnershipFilter.Locked));
        Assert.Equal([2u, 3u], Shown(OwnershipFilter.Missing));
    }

    [Property]
    [Trait("Spec", "R-483")]
    public bool Cache_keeps_the_unlocked_contents(uint[] a, uint[] b)
    {
        var cache = UnlockCache.Empty.Merge(F45Data.Live(), F45Data.Live(a ?? [])).Merge(F45Data.Live(), F45Data.Live(b ?? []));
        var expected = (a ?? []).Concat(b ?? []).Where(i => i != 0).ToHashSet();
        return cache.AvailableFor(CollectibleKind.Dungeon).SetEquals(expected) && UnlockCache.TryParse(cache.Serialize())!.SameContent(cache);
    }
}

[Trait("Feature", "F45")]
[Trait("Category", "Adversarial")]
public sealed class F45AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-483")]
    public void Old_cache_file_is_still_read()
    {
        var cache = UnlockCache.TryParse("""{"version":1,"unlocked":{"Minion":[1]}}""");
        Assert.NotNull(cache);
        Assert.Empty(cache.Available);
        Assert.DoesNotContain("available", cache.Serialize(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("3")]
    [InlineData("[]")]
    [InlineData("""{"Dungeon":"x","17":[1],"Nope":[2]}""")]
    [Trait("Spec", "R-483")]
    public void Broken_available_part_does_not_lose_the_rest(string part)
    {
        var cache = UnlockCache.TryParse($$"""{"version":1,"unlocked":{"Minion":[1]},"available":{{part}}}""");
        Assert.NotNull(cache);
        Assert.Contains(1u, cache.For(CollectibleKind.Minion));
        Assert.Empty(cache.Available);
    }

    [Fact]
    [Trait("Spec", "R-483")]
    public void A_merge_without_available_keeps_it()
        => Assert.Contains(4u, UnlockCache.Empty.Merge(F45Data.Live(), F45Data.Live(4)).Merge(F45Data.Live(1)).AvailableFor(CollectibleKind.Dungeon));

    [Fact]
    [Trait("Spec", "R-483")]
    public void Unlocking_changes_the_content()
        => Assert.False(UnlockCache.Empty.Merge(F45Data.Live(), F45Data.Live(4)).SameContent(UnlockCache.Empty));

    [Fact]
    [Trait("Spec", "R-480")]
    public void Rows_without_name_or_instance_are_dropped()
        => Assert.Empty(Duties.Build(CollectibleKind.Dungeon, [F45Data.Duty(0), F45Data.Duty(1, name: " "), F45Data.Duty(2, instance: 0)], Language.French).Rows);

    [Fact]
    [Trait("Spec", "R-483")]
    public void Nothing_is_unlocked_without_character()
    {
        var c = Duties.Build(CollectibleKind.Dungeon, [F45Data.Duty(1)], Language.French);
        Assert.False(F44Data.View(CollectibleKind.Dungeon, c.Rows, c.Sources, null, new HashSet<uint> { 1 }).Entries.Single().Available);
    }
}

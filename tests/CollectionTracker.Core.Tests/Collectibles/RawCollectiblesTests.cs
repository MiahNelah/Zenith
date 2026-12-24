using CollectionTracker.Core.Collectibles;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F18")]
public sealed class RawCollectiblesTests
{
    [Fact]
    [Trait("Spec", "R-170")]
    public void Former_glasses_with_the_generic_icon_are_dropped()
    {
        // Real data: ornaments 22, 25, 26, 32 share icon 786; real accessories have their own icon.
        RawCollectible[] rows =
        [
            new(1, "Parasol", 8001, 0), new(18, "Archangel Wings", 8018, 17),
            new(22, "False Spectacles", 786, 21), new(25, "False Shaded Spectacles", 786, 24),
            new(26, "False Classic Spectacles", 786, 25), new(32, "Rose-colored Spectacles", 786, 30),
        ];

        Assert.Equal([1u, 18u], RawCollectibles.WithoutSharedIcons(rows).Select(r => r.Id));
    }

    [Property]
    [Trait("Spec", "R-170")]
    public bool Result_has_unique_icons_and_keeps_order(byte[] icons)
    {
        var rows = (icons ?? []).Select((b, i) => new RawCollectible((uint)i + 1, "x", (uint)(b % 16) + 1, i)).ToList();
        var kept = RawCollectibles.WithoutSharedIcons(rows);
        return kept.Select(r => r.Icon).Distinct().Count() == kept.Count
               && kept.Select(r => r.Id).SequenceEqual(rows.Where(r => kept.Contains(r)).Select(r => r.Id))
               && rows.All(r => kept.Contains(r) == (rows.Count(o => o.Icon == r.Icon) == 1));
    }
}

[Trait("Feature", "F18")]
[Trait("Category", "Adversarial")]
public sealed class RawCollectiblesAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-170")]
    public void Icon_zero_rows_are_left_for_the_catalog_rules()
    {
        // Several unnamed filler rows have icon 0: they must not count as "sharing" with each other here,
        // the catalog builder drops them (R-112) anyway.
        RawCollectible[] rows = [new(1, "a", 0, 0), new(2, "b", 0, 0), new(3, "c", 5, 0)];
        Assert.Equal([1u, 2u, 3u], RawCollectibles.WithoutSharedIcons(rows).Select(r => r.Id));
    }

    [Fact]
    [Trait("Spec", "R-170")]
    public void Empty_input_gives_empty_output_and_null_is_rejected()
    {
        Assert.Empty(RawCollectibles.WithoutSharedIcons([]));
        Assert.Throws<ArgumentNullException>(() => RawCollectibles.WithoutSharedIcons(null!));
    }

    [Fact]
    [Trait("Spec", "R-170")]
    public void Unnamed_rows_still_count_as_sharing_an_icon()
    {
        RawCollectible[] rows = [new(1, null, 7, 0), new(2, "real", 7, 0)];
        Assert.Empty(RawCollectibles.WithoutSharedIcons(rows));
    }

    [Fact]
    [Trait("Spec", "R-170")]
    public void Duplicate_rows_of_the_same_id_share_their_icon()
    {
        RawCollectible[] rows = [new(4, "a", 9, 0), new(4, "a", 9, 0)];
        Assert.Empty(RawCollectibles.WithoutSharedIcons(rows));
    }

    [Fact]
    [Trait("Spec", "R-170")]
    public void Many_rows_are_handled_in_linear_time()
    {
        var rows = Enumerable.Range(1, 200_000).Select(i => new RawCollectible((uint)i, "x", (uint)i, i)).ToList();
        Assert.Equal(200_000, RawCollectibles.WithoutSharedIcons(rows).Count);
    }

    [Fact]
    [Trait("Spec", "R-170")]
    public void Input_is_enumerated_once()
    {
        var count = 0;
        IEnumerable<RawCollectible> Rows()
        {
            count++;
            yield return new RawCollectible(1, "a", 1, 0);
        }

        Assert.Single(RawCollectibles.WithoutSharedIcons(Rows()));
        Assert.Equal(1, count);
    }
}

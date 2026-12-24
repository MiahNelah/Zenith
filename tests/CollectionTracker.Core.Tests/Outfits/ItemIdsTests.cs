using CollectionTracker.Core.Outfits;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Outfits;

[Trait("Feature", "F2")]
public sealed class ItemIdsTests
{
    [Theory]
    [InlineData(0u, 0u)]
    [InlineData(12345u, 12345u)]
    [InlineData(1_012_345u, 12345u)]
    [InlineData(512_345u, 12345u)]
    [Trait("Spec", "F2")]
    public void Normalize_strips_quality_offsets(uint raw, uint expected)
        => Assert.Equal(expected, ItemIds.Normalize(raw));

    [Property]
    [Trait("Spec", "I-10")]
    public bool Normalize_is_idempotent(uint x)
        => ItemIds.Normalize(ItemIds.Normalize(x)) == ItemIds.Normalize(x);

    [Property]
    [Trait("Spec", "I-11")]
    public bool Normalize_inverts_offsets_for_base_ids(uint seed)
    {
        var x = seed % 500_000;
        return ItemIds.Normalize(x + 1_000_000) == x && ItemIds.Normalize(x + 500_000) == x;
    }

    [Property]
    [Trait("Spec", "I-12")]
    public bool Normalize_never_increases(uint x) => ItemIds.Normalize(x) <= x;
}

[Trait("Feature", "F2")]
[Trait("Category", "Adversarial")]
public sealed class ItemIdsAdversarialTests
{
    [Fact]
    public void Max_value_does_not_underflow() => Assert.Equal(uint.MaxValue, ItemIds.Normalize(uint.MaxValue));

    [Fact]
    public void Exact_hq_offset_maps_to_zero() => Assert.Equal(0u, ItemIds.Normalize(1_000_000));

    [Fact]
    public void Upper_collectable_boundary() => Assert.Equal(499_999u, ItemIds.Normalize(999_999));

    [Fact]
    public void Lower_collectable_boundary()
    {
        Assert.Equal(499_999u, ItemIds.Normalize(499_999));
        Assert.Equal(0u, ItemIds.Normalize(500_000));
    }

    [Fact]
    public void Event_items_are_left_untouched() => Assert.Equal(2_000_000u, ItemIds.Normalize(2_000_000));

    [Fact]
    [Trait("Spec", "I-10")]
    public void Range_above_hq_is_left_untouched_to_keep_idempotence()
    {
        // Regression for the spec defect: 1 600 000 -> 600 000 -> 100 000.
        Assert.Equal(1_500_000u, ItemIds.Normalize(1_500_000));
        Assert.Equal(1_600_000u, ItemIds.Normalize(1_600_000));
    }
}

using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F48")]
public sealed class F48Tests
{
    private static readonly string[] Tabs = ["a", "b", "c", "d"];

    [Fact]
    [Trait("Spec", "R-520")]
    public void Saved_order_is_followed() => Assert.Equal(["d", "a", "c", "b"], TabOrder.Apply(["d", "a", "c", "b"], Tabs));

    [Fact]
    [Trait("Spec", "R-522")]
    public void Move_swaps_neighbours()
    {
        Assert.Equal(["b", "a", "c", "d"], TabOrder.Move(Tabs, 1, -1));
        Assert.Equal(["a", "c", "b", "d"], TabOrder.Move(Tabs, 1, 1));
    }

    [Property]
    [Trait("Spec", "I-520")]
    public bool Every_tab_appears_once(byte[] saved)
    {
        var order = TabOrder.Apply([.. (saved ?? []).Select(b => ((char)('a' + (b % 7))).ToString())], Tabs);
        return order.Count == Tabs.Length && order.ToHashSet().SetEquals(Tabs) && TabOrder.Apply(order, Tabs).SequenceEqual(order);
    }

    [Property]
    [Trait("Spec", "R-522")]
    public bool Moving_back_restores(byte index, bool down)
    {
        var from = index % Tabs.Length;
        var step = down ? 1 : -1;
        return from + step is < 0 or > 3 || TabOrder.Move(TabOrder.Move(Tabs, from, step), from + step, -step).SequenceEqual(Tabs);
    }
}

[Trait("Feature", "F48")]
[Trait("Category", "Adversarial")]
public sealed class F48AdversarialTests
{
    private static readonly string[] Tabs = ["a", "b", "c", "d"];

    [Fact]
    [Trait("Spec", "R-521")]
    public void Nothing_saved_is_the_default_order()
    {
        Assert.Equal(Tabs, TabOrder.Apply(null, Tabs));
        Assert.Equal(Tabs, TabOrder.Apply([], Tabs));
    }

    [Fact]
    [Trait("Spec", "R-521")]
    public void Unknown_and_repeated_entries_are_ignored()
        => Assert.Equal(["c", "a", "b", "d"], TabOrder.Apply(["c", "zzz", "c", null!, "a", "b", "d", "a"], Tabs));

    [Fact]
    [Trait("Spec", "R-521")]
    public void New_tabs_follow_their_default_neighbour()
        => Assert.Equal(["d", "b", "c", "a"], TabOrder.Apply(["d", "b", "a"], Tabs));

    [Fact]
    [Trait("Spec", "R-521")]
    public void New_first_tab_goes_first_and_consecutive_ones_keep_their_order()
        => Assert.Equal(["a", "b", "d", "c"], TabOrder.Apply(["d", "c"], Tabs));

    [Theory]
    [InlineData(0, -1)]
    [InlineData(3, 1)]
    [InlineData(-1, 1)]
    [InlineData(9, -1)]
    [InlineData(1, 0)]
    [InlineData(1, int.MaxValue)]
    [Trait("Spec", "R-522")]
    public void Impossible_moves_change_nothing(int index, int step) => Assert.Equal(Tabs, TabOrder.Move(Tabs, index, step));

    [Fact]
    [Trait("Spec", "R-522")]
    public void Inputs_are_not_modified()
    {
        string[] order = ["a", "b"];
        TabOrder.Move(order, 0, 1);
        TabOrder.Apply(order, Tabs);
        Assert.Equal(["a", "b"], order);
    }

    [Fact]
    [Trait("Spec", "I-520")]
    public void No_tab_no_order() => Assert.Empty(TabOrder.Apply(["a"], []));
}

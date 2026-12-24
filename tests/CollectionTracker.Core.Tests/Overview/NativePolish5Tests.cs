using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F34")]
public sealed class NativePolish5Tests
{
    private static ItemRow Row(uint id) => new(id, 0, $"N{id}", RowStatus.Missing, string.Empty, string.Empty);

    private static readonly Func<int?, string> Name = e => e is null ? "?" : $"E{e}";

    [Fact]
    [Trait("Spec", "R-341")]
    public void Groups_by_expansion_in_order_unknown_last()
    {
        var rows = new[] { Row(1), Row(2), Row(3), Row(4) };
        var exp = new Dictionary<uint, int?> { [1] = 2, [2] = null, [3] = 0, [4] = 2 };
        var lines = DisplayRows.GroupByExpansion(rows, r => exp[r.Id], Name);
        Assert.Equal(["E0 (1)", "N3", "E2 (2)", "N1", "N4", "? (1)", "N2"], lines.Select(l => l.Name));
        Assert.Equal([true, false, true, false, false, true, false], lines.Select(l => l.IsHeader));
    }

    [Fact]
    [Trait("Spec", "R-342")]
    public void Toggling_a_level_off_from_all_keeps_the_others()
        => Assert.Equal(new byte[] { 1, 2, 4, 5 }, LevelChoices.Toggle(new HashSet<byte>(), 3, false, [1, 2, 3, 4, 5]).Order());

    [Fact]
    [Trait("Spec", "R-342")]
    public void Shown_reads_empty_as_all()
    {
        Assert.True(LevelChoices.Shown(new HashSet<byte>(), 4));
        Assert.False(LevelChoices.Shown(new HashSet<byte> { 1 }, 4));
    }

    [Property]
    [Trait("Spec", "R-341")]
    public bool Grouping_keeps_every_row_once(byte[] expansions)
    {
        var rows = expansions.Select((e, i) => Row((uint)i + 1)).ToList();
        var lines = DisplayRows.GroupByExpansion(rows, r => expansions[r.Id - 1] % 4 == 3 ? null : expansions[r.Id - 1] % 4, Name);
        return lines.Where(l => !l.IsHeader).Select(l => l.Id).Order().SequenceEqual(rows.Select(r => r.Id));
    }

    [Property]
    [Trait("Spec", "R-342")]
    public bool Toggle_off_then_on_is_all(byte level)
    {
        byte[] all = [1, 2, 3, 4, 5];
        var l = (byte)((level % 5) + 1);
        return LevelChoices.Toggle(LevelChoices.Toggle(new HashSet<byte>(), l, false, all), l, true, all).Count == 0;
    }
}

[Trait("Feature", "F34")]
[Trait("Category", "Adversarial")]
public sealed class NativePolish5AdversarialTests
{
    private static ItemRow Row(uint id) => new(id, 0, $"N{id}", RowStatus.Missing, string.Empty, string.Empty);

    [Fact]
    [Trait("Spec", "R-341")]
    public void Existing_headers_are_dropped_before_grouping()
    {
        var rows = new[] { Row(0) with { IsHeader = true, Name = "old" }, Row(1) };
        Assert.Equal(["E1 (1)", "N1"], DisplayRows.GroupByExpansion(rows, _ => 1, e => $"E{e}").Select(l => l.Name));
    }

    [Fact]
    [Trait("Spec", "R-341")]
    public void No_rows_no_headers()
        => Assert.Empty(DisplayRows.GroupByExpansion([], _ => 1, e => "x"));

    [Fact]
    [Trait("Spec", "R-342")]
    public void Unchecking_the_last_level_shows_all_again()
        => Assert.Empty(LevelChoices.Toggle(new HashSet<byte> { 2 }, 2, false, [1, 2, 3]));

    [Fact]
    [Trait("Spec", "R-342")]
    public void Checking_every_level_is_all()
        => Assert.Empty(LevelChoices.Toggle(new HashSet<byte> { 1, 2 }, 3, true, [1, 2, 3]));

    [Fact]
    [Trait("Spec", "R-342")]
    public void Unknown_level_does_not_break_the_set()
        => Assert.Equal(new byte[] { 1 }, LevelChoices.Toggle(new HashSet<byte> { 1 }, 9, true, [1, 2, 3]).Order());

    [Fact]
    [Trait("Spec", "R-342")]
    public void Toggle_does_not_mutate_its_input()
    {
        var current = new HashSet<byte> { 1 };
        _ = LevelChoices.Toggle(current, 2, true, [1, 2, 3]);
        Assert.Equal([1], current);
    }
}

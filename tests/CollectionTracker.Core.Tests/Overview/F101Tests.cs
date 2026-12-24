using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F101")]
public sealed class F101Tests
{
    private static readonly ListColumn Name = new(ListColumnKind.Name, Text.ColumnName, 0f);
    private static readonly ListColumn Status = new(ListColumnKind.Status, Text.ColumnStatus, 0f);
    private static readonly ListColumn Steps = new(ListColumnKind.Steps, Text.ColumnStages, 0f);
    private static readonly ListColumn Cell = new(ListColumnKind.Cell, Text.ColumnStage, 0f) { Cell = 0 };
    private static readonly ListColumn[] Columns = [Name, Status, Steps, Cell];
    private static readonly ListColumn[] Bars = [Name, new(ListColumnKind.Cell, Text.ColumnProgress, 0f), new(ListColumnKind.Cell, Text.ColumnOwnedCount, 0f)];

    private static ItemRow Row(uint id, string name, string cell = "", RowStatus status = RowStatus.Missing) => new(id, 0, name, status, string.Empty, string.Empty) { Cells = [cell] };

    private static ItemRow Title(string name) => new(0, 0, name, RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true };

    private static IEnumerable<uint> Ids(IReadOnlyList<ItemRow> rows, ListColumn by, bool descending = false) => RowOrder.Items(rows, Columns, new HeadingSort(by.Id, descending)).Select(r => r.Id);

    [Fact]
    [Trait("Spec", "R-1020")]
    public void Lines_stay_under_their_title()
        => Assert.Equal(["B", "a", "z", "A", "b", "y"], RowOrder.Items([Title("B"), Row(1, "z"), Row(2, "a"), Title("A"), Row(3, "y"), Row(4, "b")], Columns, new HeadingSort(Name.Id, false)).Select(r => r.Name));

    [Theory]
    [Trait("Spec", "R-1024")]
    [InlineData(false, new[] { "B", "a", "z", "A", "b", "y" })]
    [InlineData(true, new[] { "B", "z", "a", "A", "y", "b" })]
    public void The_section_of_the_first_line_comes_first(bool descending, string[] expected)
        => Assert.Equal(expected, RowOrder.Items([Title("A"), Row(3, "y"), Row(4, "b"), Title("B"), Row(1, "z"), Row(2, "a")], Columns, new HeadingSort(Name.Id, descending)).Select(r => r.Name));

    [Theory]
    [Trait("Spec", "R-1024")]
    [Trait("Category", "Adversarial")]
    [InlineData(false)]
    [InlineData(true)]
    public void A_section_without_value_is_last_both_ways(bool descending)
        => Assert.Equal(["C", "c", "A", "a", "B", "b", "Vide"], RowOrder.Items([Title("Vide"), Title("A"), Row(1, "a"), Title("B"), Row(2, "b"), Title("C"), Row(3, "c", "7")], Columns, new HeadingSort(Cell.Id, descending)).Select(r => r.Name));

    [Fact]
    [Trait("Spec", "R-1024")]
    [Trait("Category", "Adversarial")]
    public void Lines_without_title_stay_on_top()
        => Assert.Equal(["z", "B", "a", "A", "b"], RowOrder.Items([Row(9, "z"), Title("A"), Row(1, "b"), Title("B"), Row(2, "a")], Columns, new HeadingSort(Name.Id, false)).Select(r => r.Name));

    [Fact]
    [Trait("Spec", "R-1024")]
    [Trait("Category", "Adversarial")]
    public void A_list_sorted_before_its_grouping_moves_its_sections_too()
    {
        ItemRow[] sorted = [Row(3, "c"), Row(1, "a"), Row(2, "b")];
        ItemRow[] grouped = [Title("Vide"), Title("A"), Row(1, "a"), Row(2, "b"), Title("B"), Row(3, "c"), Row(2, "b"), Title("Autre"), Row(8, "h")];
        Assert.Equal(["B", "c", "b", "A", "a", "b", "Vide", "Autre", "h"], RowOrder.Sections(grouped, r => r.IsHeader, sorted, r => r.Id).Select(r => r.Name));
        Assert.Empty(RowOrder.Sections<ItemRow>([], r => r.IsHeader, sorted, r => r.Id));
    }

    [Theory]
    [Trait("Spec", "R-1021")]
    [Trait("Category", "Adversarial")]
    [InlineData("10/10", "9/10")]
    [InlineData("1 234", "987")]
    [InlineData("12,345", "9,999")]
    [InlineData("Niv. 100", "niv. 50")]
    [InlineData("100000000000000000000000001", "99999999999999999999")]
    public void Numbers_in_a_text_count_as_numbers(string more, string less)
    {
        Assert.Equal([2u, 1u], Ids([Row(1, "a", more), Row(2, "b", less)], Cell));
        Assert.Equal([1u, 2u], Ids([Row(2, "b", less), Row(1, "a", more)], Cell, true));
    }

    [Theory]
    [Trait("Spec", "R-1022")]
    [Trait("Category", "Adversarial")]
    [InlineData(false, new uint[] { 3, 4, 1, 2 })]
    [InlineData(true, new uint[] { 4, 3, 1, 2 })]
    public void Nothing_and_secrets_are_last_both_ways(bool descending, uint[] expected)
        => Assert.Equal(expected, Ids([Row(1, "a"), Row(2, "b", "0") with { Masked = true }, Row(3, "c", "1"), Row(4, "d", "2")], Cell, descending));

    [Fact]
    [Trait("Spec", "R-1021")]
    [Trait("Category", "Adversarial")]
    public void States_and_steps_by_what_is_owned()
    {
        Assert.Equal([3u, 4u, 2u, 1u], Ids([Row(1, "a", status: RowStatus.Unknown), Row(2, "b"), Row(3, "c", status: RowStatus.Owned), Row(4, "d", status: RowStatus.Available)], Status));
        Assert.Equal([2u, 1u, 3u], Ids([Row(1, "a") with { Steps = [true, true, false, false] }, Row(2, "b") with { Steps = [true, true, true] }, Row(3, "c")], Steps, true)); // a share, not a count
        Assert.Equal([2u, 1u], Ids([Row(1, "a", status: RowStatus.Unknown) with { Steps = [false, false, false] }, Row(2, "b", status: RowStatus.Unknown) with { Steps = [false] }], Steps)); // not followed
    }

    [Property]
    [Trait("Spec", "R-1020")]
    [Trait("Category", "Adversarial")]
    public bool No_line_is_lost_nor_changes_title(byte[] seeds, bool descending, byte column)
    {
        ItemRow[] rows = [.. (seeds ?? []).Select((s, i) => s % 4 == 0 ? Title($"t{i}") : Row((uint)i, $"n{s % 7}", s % 3 == 0 ? string.Empty : $"{s} / {i}", (RowStatus)(s % 4)))];
        static string[] Groups(IEnumerable<ItemRow> all)
        {
            var title = string.Empty;
            return [.. all.Select(r => r.IsHeader ? title = r.Name : $"{title}:{r.Id}")];
        }

        var sorted = RowOrder.Items(rows, Columns, new HeadingSort(Columns[column % Columns.Length].Id, descending));
        return Groups(sorted).Order(StringComparer.Ordinal).SequenceEqual(Groups(rows).Order(StringComparer.Ordinal))
               && (sorted.Count == 0 || sorted[0].IsHeader == rows[0].IsHeader)
               && RowOrder.Items(rows, Columns, HeadingSorts.None).SequenceEqual(rows);
    }

    [Fact]
    [Trait("Spec", "R-1020")]
    [Trait("Category", "Adversarial")]
    public void A_column_that_is_not_shown_does_not_sort() => Assert.Equal([1u, 2u], RowOrder.Items([Row(1, "b"), Row(2, "a")], [Cell], new HeadingSort(Name.Id, false)).Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-1023")]
    public void Steps_stay_in_their_expansion()
    {
        ProgressRow[] rows = [new("Zeta", 0.5f, "", "5 / 10", null), new("2.1", 0.2f, "", "1 / 5", null) { Step = true }, new("2.0", 0.8f, "", "4 / 5", null) { Step = true }, new("Alpha", 0.1f, "", "10 / 100", null)];
        IEnumerable<string> By(int column, bool descending, bool dated) => RowOrder.Progress(rows, Bars, new HeadingSort(Bars[column].Id, descending), dated).Select(r => r.Label);
        Assert.Equal(["Alpha", "Zeta", "2.1", "2.0"], By(1, false, true));
        Assert.Equal(["Alpha", "Zeta", "2.0", "2.1"], By(2, true, true));
        Assert.Equal(["Zeta", "2.1", "2.0", "Alpha"], By(0, false, true)); // the order of the game
        Assert.Equal(["Alpha", "Zeta", "2.0", "2.1"], By(0, true, true)); // and back
        Assert.Equal(["Alpha", "Zeta", "2.0", "2.1"], By(0, false, false));
    }

    [Fact]
    [Trait("Spec", "R-1022")]
    [Trait("Category", "Adversarial")]
    public void What_is_not_known_is_last_in_the_summary()
        => Assert.Equal(["b", "a"], RowOrder.Progress([new("a", 0f, "?", "? / 9", null), new("b", 0.5f, "50 %", "1 / 2", null)], Bars, new HeadingSort(Bars[1].Id, false), false).Select(r => r.Label));

    [Theory]
    [Trait("Spec", "R-1021")]
    [Trait("Category", "Adversarial")]
    [InlineData(Text.ColumnSlot, false, new uint[] { 2, 3, 1 })]
    [InlineData(Text.ColumnStatus, false, new uint[] { 3, 1, 2 })]
    [InlineData(Text.ColumnPiece, true, new uint[] { 1, 3, 2 })]
    public void Pieces_by_slot_state_or_name(Text column, bool descending, uint[] expected)
    {
        PieceRow[] rows =
        [
            new(1, 0, "Zori", EquipSlot.Feet, PieceState.InInventory, PieceCounting.Counted), new(2, 0, "Armet", EquipSlot.Head, PieceState.Missing, PieceCounting.Counted),
            new(3, 0, "Gilet", EquipSlot.Body, PieceState.Registered, PieceCounting.Counted),
        ];
        Assert.Equal(expected, RowOrder.Pieces(rows, OutfitColumns.Pieces, new HeadingSort(OutfitColumns.Pieces.Single(c => c.Heading == column).Id, descending)).Select(r => r.ItemId));
    }
}

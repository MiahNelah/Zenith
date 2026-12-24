using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F85")]
public sealed class F85Tests
{
    private static float Six(string text) => text.Length * 6f;

    private static IReadOnlyList<QuestInfoRow> Uses(params ItemUse[] uses) => ItemUses.Rows(F63Data.Item(1), uses, id => F63Data.Item(id), Language.French);

    /// <summary>What a cell draws: from its left to the end of its text, never over the next one.</summary>
    private static bool Apart(QuestInfoRow row, Func<string, float> measure, float width)
    {
        if (row.Cells is not { } cells)
        {
            return true;
        }

        var right = width - (row.Place is null ? 0f : 28f) - (row.Status is null or RowStatus.Unknown ? 0f : 94f);
        return cells.Select((c, i) => (Cell: c, End: i + 1 < cells.Count ? cells[i + 1].Left : Math.Max(c.Left, right)))
            .All(c => c.Cell.Left >= 0f && c.Cell.Room >= 0f && c.Cell.Left + c.Cell.Room <= c.End + 0.01f
                && (c.Cell.Text.Length == 0 || measure(c.Cell.Text) + (c.Cell.Icon == 0 ? 0f : 28f) <= c.Cell.Room + 0.01f));
    }

    [Property]
    [Trait("Spec", "R-866")]
    public bool Two_cells_never_overlap(byte[] lengths, byte letter, ushort room)
    {
        float Measure(string text) => text.Length * (1f + (letter % 20));
        var width = 200f + (room % 600);
        var rows = F64Data.Rows([.. lengths.Select((l, i) => F64Data.Way((OriginKind)(l % 17), $"{i}" + new string('m', l)) with
        {
            Icon = l % 2 == 0 ? 5u : 0u,
            Second = l % 3 == 0 ? null : new string('n', l / 2),
            Third = l % 5 == 0 ? new string('o', l / 3) : null,
            Place = l % 7 == 0 ? new QuestPlace(null, "z", 1, 1, 1, 1, 1) : null,
        })]);
        var fitted = InfoTable.Fit(rows, Measure, width);
        return fitted.Count == rows.Count && fitted.All(r => Apart(r, Measure, width));
    }

    [Fact]
    [Trait("Spec", "R-867")]
    public void Quantities_end_at_the_same_place_under_their_heading()
    {
        var rows = InfoTable.Fit(Uses([.. ItemUses.Delivery(new CompanyDelivery("Mineur", 5, 1234, [(60, 5, 7)]), Language.French)]), Six, 500f);
        Assert.All(rows.Skip(1), r => Assert.Equal([false, true, false, false], r.Cells!.Select(c => c.Number)));
        Assert.Single(rows.Skip(1).Select(r => (r.Cells![1].Left, r.Cells[1].Room)).Distinct());
        Assert.Equal(Six("Quantité") + 6f, rows[1].Cells![1].Room);
    }

    [Fact]
    [Trait("Spec", "R-866")]
    public void A_short_table_keeps_its_usual_columns()
    {
        var rows = InfoTable.Fit(F64Data.Rows(F64Data.Way(OriginKind.Shop, "5") with { Second = "a", Third = "b" }), Six, 500f);
        Assert.Equal([0f, 100f, 290f], rows[2].Cells!.Select(c => MathF.Round(c.Left)));
        Assert.Null(rows[2].Tooltip);
    }

    [Theory]
    [Trait("Spec", "R-866")]
    [Trait("Category", "Adversarial")]
    [InlineData("Lingot", 36f, "Lingot")]
    [InlineData("Lingot", 35f, "Ling…")]
    [InlineData("Un mot", 24f, "Un…")]
    [InlineData("Lingot", 6f, "…")]
    [InlineData("Lingot", 5f, "")]
    [InlineData("Lingot", -4f, "")]
    [InlineData("", 0f, "")]
    public void A_text_is_cut_to_its_room(string text, float room, string expected) => Assert.Equal(expected, InfoTable.Shorten(text, room, Six));

    [Fact]
    [Trait("Spec", "R-866")]
    [Trait("Category", "Adversarial")]
    public void A_letter_in_two_halves_is_not_split() => Assert.Equal("a…", InfoTable.Shorten("a\U0001F41Fbcd", 18f, Six));

    [Fact]
    [Trait("Spec", "R-866")]
    [Trait("Category", "Adversarial")]
    public void The_lines_out_of_a_table_do_not_change()
    {
        IReadOnlyList<QuestInfoRow> rows = [new("Titre") { IsHeader = true }, new("Label", new string('m', 300))];
        Assert.Equal(rows, InfoTable.Fit(rows, Six, 100f));
    }

    [Fact]
    [Trait("Spec", "R-866")]
    [Trait("Category", "Adversarial")]
    public void A_page_without_width_does_not_fail() => Assert.All(InfoTable.Fit(F64Data.Rows(F64Data.Way(OriginKind.Shop, "5") with { Second = "a" }), Six, 0f).Skip(2), r => Assert.All(r.Cells!, c => Assert.True(c.Room >= 0f)));
}

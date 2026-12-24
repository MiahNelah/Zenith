using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F35")]
public sealed class NativePolish6Tests
{
    private static ItemRow Row(uint id, string? number = null, string? stars = null)
        => new(id, 0, $"N{id}", RowStatus.Missing, string.Empty, string.Empty) { Number = number, Stars = stars };

    [Fact]
    [Trait("Spec", "R-350")]
    public void Number_text_joins_number_and_stars()
    {
        Assert.Equal("12 ★★★", DisplayRows.NumberText(Row(1, "12", "★★★")));
        Assert.Equal("7", DisplayRows.NumberText(Row(1, "7")));
        Assert.Equal(string.Empty, DisplayRows.NumberText(Row(1)));
    }

    [Fact]
    [Trait("Spec", "R-350")]
    public void Shapes_replace_digits_and_drop_duplicates()
    {
        var rows = new[] { Row(1, "7", "★"), Row(2, "8", "★"), Row(3, "123", "★★★★★"), Row(4, "45") };
        Assert.Equal(["0 ★", "000 ★★★★★", "00"], DisplayRows.NumberShapes(rows));
    }

    [Fact]
    [Trait("Spec", "R-353")]
    public void Equip_needs_the_line_and_the_game_to_agree()
    {
        Assert.True(ItemMenus.CanEquip(RowStatus.Owned, true));
        Assert.False(ItemMenus.CanEquip(RowStatus.Missing, true));
        Assert.False(ItemMenus.CanEquip(RowStatus.Owned, false));
    }

    [Fact]
    [Trait("Spec", "R-356")]
    public void Preview_comes_first()
        => Assert.Equal([ItemAction.Preview, ItemAction.CopyName], ItemMenus.Entries(5, new ItemFacts(false, false), false, canPreview: true));

    [Fact]
    [Trait("Spec", "R-351")]
    public void Cards_tab_is_triple_triad_everywhere()
    {
        foreach (var language in Enum.GetValues<Language>())
        {
            Assert.Equal("Triple Triad", Loc.Get(language, Text.TabCards));
        }
    }

    [Fact]
    [Trait("Spec", "R-352")]
    public void Search_placeholder_has_no_ellipsis()
    {
        foreach (var language in Enum.GetValues<Language>())
        {
            var text = Loc.Get(language, Text.Search);
            Assert.False(text.EndsWith('…') || text.EndsWith("...", StringComparison.Ordinal), text);
        }
    }

    [Property]
    [Trait("Spec", "R-350")]
    public bool Every_row_has_its_shape(uint[] numbers)
    {
        var rows = numbers.Select((n, i) => Row((uint)i, n.ToString(System.Globalization.CultureInfo.InvariantCulture), new string('★', (int)(n % 6)) is { Length: > 0 } s ? s : null)).ToList();
        var shapes = DisplayRows.NumberShapes(rows);
        return rows.All(r => shapes.Contains(new string([.. DisplayRows.NumberText(r).Select(c => char.IsAsciiDigit(c) ? '0' : c)])))
               && shapes.Count == shapes.Distinct().Count();
    }

    [Property]
    [Trait("Spec", "R-353")]
    public bool Equip_only_when_owned(RowStatus status, bool game)
        => ItemMenus.CanEquip(status, game) == (status == RowStatus.Owned && game);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-350")]
    public void Headers_and_empty_numbers_have_no_shape()
    {
        var rows = new[] { Row(0) with { IsHeader = true, Name = "123" }, Row(1), Row(2, string.Empty) };
        Assert.Empty(DisplayRows.NumberShapes(rows));
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-350")]
    public void Stars_without_number_still_show()
        => Assert.Equal("★★", DisplayRows.NumberText(Row(1, null, "★★")));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-350")]
    public void Non_ascii_digits_are_kept_as_is()
        => Assert.Equal(["٣0"], DisplayRows.NumberShapes([Row(1, "٣4")]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-353")]
    public void Unknown_state_cannot_equip()
        => Assert.False(ItemMenus.CanEquip(RowStatus.Unknown, true));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-356")]
    public void Preview_is_offered_even_without_item()
        => Assert.Equal([ItemAction.Preview], ItemMenus.Entries(0, new ItemFacts(true, true), false, canPreview: true));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-356")]
    public void Preview_then_equip_then_open()
        => Assert.Equal([ItemAction.Preview, ItemAction.Equip, ItemAction.Open], ItemMenus.Entries(0, new ItemFacts(false, false), true, canEquip: true, canPreview: true));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-357")]
    public void Known_character_has_no_obtained_summary()
    {
        var view = OutfitData.View();
        Assert.Null(OutfitRows.Summary(view, known: true, Language.English));
        Assert.Equal("0 in total", OutfitRows.Summary(view, known: false, Language.English));
    }
}

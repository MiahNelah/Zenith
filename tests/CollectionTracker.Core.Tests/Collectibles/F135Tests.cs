using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F135")]
[Trait("Spec", "R-1340")]
public sealed class F135Tests
{
    private static IReadOnlyList<QuestInfoRow> Of(string category, params string[] texts)
        => ToldRows.Of("Titre", category, [.. texts.Select(t => new QuestInfoRow(string.Empty, t))], Language.French);

    private static string[] Texts(QuestInfoRow row) => [.. (row.Cells ?? []).Select(c => c.Text)];

    [Fact]
    public void A_name_and_its_detail_have_two_columns()
    {
        var rows = Of("Blue Mage", "Azulmagia - La Grande Mascarade n°25");
        Assert.Equal(["Nom", "Détail"], Texts(rows[0]));
        Assert.Equal(["Azulmagia", "La Grande Mascarade n°25"], Texts(rows[1]));
    }

    [Fact]
    public void A_price_at_the_end_makes_it_a_sale()
    {
        var rows = Of("Purchase", "Eschina - L'Étendue de Rhalgr - 6 cornes d'Ixion");
        Assert.Equal(["Marchand", "Lieu", "Prix"], Texts(rows[0]));
        Assert.Equal(["Eschina", "L'Étendue de Rhalgr", "6 cornes d'Ixion"], Texts(rows[1]));
    }

    [Theory]
    [InlineData("Sans tiret")]
    [InlineData("Mi-parcours")]
    [InlineData(" - ")]
    [InlineData("Nom - ")]
    [InlineData("")]
    [Trait("Category", "Adversarial")]
    public void A_text_that_is_not_cut_has_no_column(string text)
    {
        var rows = Of("Quest", text);
        Assert.Equal(2, rows.Count);
        Assert.Null(rows[1].Cells);
        Assert.Equal(text, rows[1].Value);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_long_sentence_goes_on_several_lines_but_not_a_link()
    {
        var text = new string('a', 80);
        Assert.True(Of("Other", text)[1] is { Wraps: true, Phrase: true });
        Assert.False(ToldRows.Of("T", "Other", [new QuestInfoRow(string.Empty, text) { Quest = 4 }], Language.French)[1].Wraps);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_whole_text_among_cut_ones_keeps_its_line()
        => Assert.Equal(["Seul", ""], Texts(Of("Dungeon", "A - B", "Seul")[2]));

    [Property]
    [Trait("Category", "Property")]
    public void No_text_is_lost(string? first, string? second)
    {
        string Clean(string? text) => new([.. (text ?? string.Empty).Where(char.IsLetter)]);
        var (a, b) = (Clean(first), Clean(second));
        var row = Of("Trial", $"{a} - {b}")[1];
        Assert.Contains(a, row.Value + string.Concat(Texts(row)), StringComparison.Ordinal);
        Assert.Contains(b, row.Value + string.Concat(Texts(row)), StringComparison.Ordinal);
    }
}

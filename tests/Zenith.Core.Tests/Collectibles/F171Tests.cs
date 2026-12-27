using System.Globalization;
using FsCheck.Xunit;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F171")]
[Trait("Spec", "R-1610")]
public sealed class F171Tests
{
    private static ProgressRow Row(int owned, int total, bool known = true)
        => DisplayRows.Row("Poissons", new Progress(owned, total), known, "Fish", Language.French, CultureInfo.InvariantCulture);

    [Fact]
    public void A_full_line_is_done() => Assert.True(Row(12, 12).Done);

    [Fact]
    [Trait("Category", "Adversarial")]
    public void A_rounded_hundred_is_not_done()
    {
        var row = Row(99999, 100000);
        Assert.Equal("100.0 %", row.Percent);
        Assert.False(row.Done);
        Assert.True(row.Ratio < 1f); // R-1611: the colour of the bar follows the ratio
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void An_empty_line_is_not_done()
    {
        Assert.False(Row(0, 0).Done);
        Assert.True(Row(0, 0).Ratio < 1f);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void An_unknown_line_is_not_done()
    {
        Assert.False(Row(5, 5, false).Done);
        Assert.True(Row(5, 5, false).Ratio < 1f);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Too_many_is_done() => Assert.True(Row(6, 5).Done);

    [Fact]
    [Trait("Category", "Adversarial")]
    public void Each_line_answers_for_itself()
    {
        var recap = new Recap(new Progress(3, 4), [new("Fish", new Progress(3, 3), true), new("Tackle", new Progress(0, 1), true)], []);
        Assert.Equal([true, false], DisplayRows.SectionRows(recap, s => s, Language.French, CultureInfo.InvariantCulture).Select(r => r.Done));
    }

    [Property]
    [Trait("Spec", "I-1610")]
    [Trait("Category", "Adversarial")]
    public bool The_name_and_the_bar_agree(ushort owned, ushort total) => Row(owned, total).Done == (Row(owned, total).Ratio >= 1f) && Row(owned, total).Done == (total > 0 && owned >= total);
}

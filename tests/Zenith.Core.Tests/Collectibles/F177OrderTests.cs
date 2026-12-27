using FsCheck.Xunit;
using Zenith.Core.Collectibles;

namespace Zenith.Core.Tests.Collectibles;

/// <summary>The description comes after the figures (R-1672), the conditions of a fish after it (R-1673).</summary>
[Trait("Feature", "F177")]
public sealed class F177OrderTests
{
    private static QuestInfoRow Row(string label) => new(label, "x");

    private static QuestInfoRow Header(string label) => new(label) { IsHeader = true };

    private static (string Lead, string Others) Cut(params QuestInfoRow[] rows)
    {
        var (lead, rest) = InfoPages.Lead(rows);
        return (string.Concat(lead.Select(r => r.Label)), string.Concat(rest.Select(r => r.Label)));
    }

    [Fact]
    [Trait("Spec", "R-1672")]
    public void The_figures_are_before_the_first_heading() => Assert.Equal(("ab", "CdEf"), Cut(Row("a"), Row("b"), Header("C"), Row("d"), Header("E"), Row("f")));

    [Fact]
    [Trait("Spec", "R-1673")]
    [Trait("Category", "Adversarial")]
    public void Conditions_alone_are_all_after() => Assert.Equal((string.Empty, "Cd"), Cut(Header("C"), Row("d")));

    [Fact]
    [Trait("Spec", "R-1672")]
    [Trait("Category", "Adversarial")]
    public void Without_heading_all_is_before() => Assert.Equal(("ab", string.Empty), Cut(Row("a"), Row("b")));

    [Fact]
    [Trait("Spec", "R-1672")]
    [Trait("Category", "Adversarial")]
    public void Nothing_gives_nothing() => Assert.Equal((string.Empty, string.Empty), Cut());

    [Property]
    [Trait("Spec", "R-1672")]
    [Trait("Category", "Adversarial")]
    public bool No_line_is_lost_nor_moved(bool[] headers)
    {
        var rows = headers.Select((h, i) => h ? Header($"{i}") : Row($"{i}")).ToList();
        var (lead, rest) = InfoPages.Lead(rows);
        return lead.Concat(rest).SequenceEqual(rows) && lead.All(r => !r.IsHeader);
    }

    [Theory]
    [Trait("Spec", "R-1672")]
    [Trait("Category", "Adversarial")]
    [InlineData(InfoKind.Recipe, true)]
    [InlineData(InfoKind.Fate, true)]
    [InlineData(InfoKind.Item, false)]
    [InlineData(InfoKind.Workshop, false)]
    [InlineData(InfoKind.Fish, false)]
    public void Only_these_pages_have_them_in_their_list(InfoKind kind, bool expected) => Assert.Equal(expected, InfoPages.Leads(kind));
}

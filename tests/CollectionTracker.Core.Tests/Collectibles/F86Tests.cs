using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F86")]
public sealed class F86Tests
{
    private static float Six(string text) => text.Length * 6f;

    private static IReadOnlyList<QuestInfoRow> Leve(int level, string? job) => LeveInfo.Fixed(new LeveFacts("x", level, job), Language.French);

    [Property]
    [Trait("Spec", "R-870")]
    public bool A_table_line_draws_nothing_under_its_cells(bool header, bool cells, uint icon, string? quantity, bool beside)
    {
        var row = new QuestInfoRow("l", "v") { IsHeader = header, Icon = icon, Quantity = quantity, Cells = cells ? [new InfoCell("a")] : null, Beside = beside ? new QuestInfoRow("b", "c") { Icon = icon } : null };
        var parts = InfoParts.Of(row);
        return parts.Title == header && (!(cells || header) || !(parts.Label || parts.Icon || parts.Quantity || parts.Value || parts.Beside || parts.BesideIcon));
    }

    [Fact]
    [Trait("Spec", "R-870")]
    public void A_table_line_keeps_its_state_and_its_map()
    {
        var parts = InfoParts.Of(new QuestInfoRow(string.Empty, "v") { Cells = [new InfoCell("a")], Status = RowStatus.Owned, Place = new QuestPlace(null, "z", 1, 1, 1, 1, 1) });
        Assert.True(parts.State && parts.Place && !parts.Value);
    }

    [Fact]
    [Trait("Spec", "R-870")]
    [Trait("Category", "Adversarial")]
    public void A_line_without_content_draws_nothing() => Assert.Equal(new InfoParts(false, false, false, false, false, false, false, false, false), InfoParts.Of(null));

    [Theory]
    [Trait("Spec", "R-870")]
    [Trait("Category", "Adversarial")]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("3x", true)]
    public void An_ordinary_line_keeps_everything(string? quantity, bool shown)
    {
        var parts = InfoParts.Of(new QuestInfoRow("l", "v") { Icon = 1, Quantity = quantity });
        Assert.Equal((true, true, true, shown), (parts.Label, parts.Icon, parts.Value, parts.Quantity));
    }

    [Fact]
    [Trait("Spec", "R-871")]
    public void Places_that_scroll_stay_under_their_headings()
    {
        var names = new FishNames(i => F63Data.Item(i), _ => false, _ => null, _ => null);
        var fish = new FishFacts(F63Data.Item(1), new FishGuide()) { Spots = [new Origin(OriginKind.Fishing, "Noscea") { Second = "Lac", Third = "50" }, new Origin(OriginKind.Fishing, "Thanalan") { Second = "Mare", Third = "5" }] };
        var rows = InfoTable.Fit(FishInfo.Rows(fish, names, Language.French), Six, 500f);
        var titles = rows.Where(r => !r.Scrolls && r.Cells is not null).ToList();
        Assert.All(rows.Where(r => r.Scrolls), r => Assert.Equal(titles[^1].Cells!.Select(c => c.Left), r.Cells!.Select(c => c.Left)));
        Assert.Equal(3, titles[^1].Cells!.Select(c => c.Left).Distinct().Count());
    }

    [Fact]
    [Trait("Spec", "R-871")]
    [Trait("Category", "Adversarial")]
    public void A_table_without_title_is_placed_too()
    {
        var row = new QuestInfoRow("x") { Cells = [new InfoCell("a"), new InfoCell("b") { At = 0.5f }] };
        Assert.Equal([0f, 250f], InfoTable.Fit([row], Six, 500f)[0].Cells!.Select(c => c.Left));
    }

    [Fact]
    [Trait("Spec", "R-872")]
    public void The_job_of_a_leve_faces_its_level()
    {
        var row = Leve(50, "Armurier")[0];
        Assert.Equal(("Niveau", "50", "Job", "Armurier"), (row.Label, row.Value, row.Beside?.Label, row.Beside?.Value));
    }

    [Theory]
    [Trait("Spec", "R-872")]
    [Trait("Category", "Adversarial")]
    [InlineData(50, null, "Niveau")]
    [InlineData(50, " ", "Niveau")]
    [InlineData(0, "Armurier", "Job")]
    public void One_alone_has_the_line(int level, string? job, string label)
    {
        var row = Assert.Single(Leve(level, job));
        Assert.Equal((label, null), (row.Label, row.Beside));
    }
}

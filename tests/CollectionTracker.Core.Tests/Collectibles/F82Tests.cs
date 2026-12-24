using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F82")]
public sealed class F82Tests
{
    private static List<QuestInfoRow> Rows(params CompanyDelivery[] deliveries)
        => [.. ItemUses.Rows(F63Data.Item(1), [.. deliveries.SelectMany(d => ItemUses.Delivery(d, Language.French))], id => F63Data.Item(id), Language.French).Skip(1)];

    private static string[] Table(params CompanyDelivery[] deliveries)
        => [.. Rows(deliveries).Select(r => r.IsHeader ? $"# {r.Label}" : string.Join(" | ", r.Cells!.Select(c => c.Icon == 0 ? c.Text : $"{c.Icon}:{c.Text}")))];

    private static CompanyDelivery Miner(params (int Level, long Experience, long Seals)[] levels) => new("Mineur", 62116, 10, levels) { Company = 2 };

    [Fact]
    [Trait("Spec", "R-843")]
    public void A_delivery_is_a_line_of_a_table()
        => Assert.Equal(["# Livraison à la Grande Compagnie", "62116:60 | 10 | 65001:631 500 | 65005:863"], Table(Miner((60, 631500, 863))));

    [Fact]
    [Trait("Spec", "R-843")]
    public void Each_level_has_its_line_in_order()
        => Assert.Equal(["62116:14 | 10 | 65001:1 000 | 65005:90", "62116:15 | 10 | 65001:1 200 | 65005:95"], Table(Miner((15, 1200, 95), (14, 1000, 90))).Skip(1));

    [Fact]
    [Trait("Spec", "R-843")]
    public void The_job_is_under_the_cursor()
    {
        var row = Rows(Miner((60, 1, 1)))[1];
        Assert.Equal(("Mineur", "", ""), (row.Tooltip, row.Label, row.Value));
    }

    [Fact]
    [Trait("Spec", "R-843")]
    public void Several_jobs_share_one_title()
        => Assert.Equal(2, Rows(Miner((60, 1, 1)), new CompanyDelivery("Botaniste", 62117, 5, [(60, 1, 1)])).Count(r => !r.IsHeader));

    [Fact]
    [Trait("Spec", "R-843")]
    [Trait("Category", "Adversarial")]
    public void A_column_empty_everywhere_is_left_out() => Assert.Equal(["62116:3 | 10"], Table(Miner((3, 0, 0))).Skip(1));

    [Fact]
    [Trait("Spec", "R-843")]
    [Trait("Category", "Adversarial")]
    public void Without_company_the_heading_names_the_seals() => Assert.Equal(["3 | 1 | 65001:5 | 7"], Table(new CompanyDelivery(" ", 0, 1, [(3, 5, 7)])).Skip(1));

    [Fact]
    [Trait("Spec", "R-843")]
    [Trait("Category", "Adversarial")]
    public void A_delivery_without_job_has_no_tooltip() => Assert.Null(Rows(new CompanyDelivery(" ", 0, 1, [(3, 5, 7)]))[1].Tooltip);

    [Fact]
    [Trait("Spec", "R-843")]
    [Trait("Category", "Adversarial")]
    public void A_delivery_without_level_is_nothing() => Assert.Empty(Rows(Miner()));

    [Property]
    [Trait("Spec", "R-843")]
    public bool Every_line_has_the_same_places(byte[] levels)
    {
        var rows = Rows(Miner([.. levels.Select(l => ((int)l, (long)l * 10, (long)l % 3))])).Where(r => !r.IsHeader).ToList();
        return rows.Count == levels.Length && rows.Select(r => string.Join(",", r.Cells!.Select(c => c.At))).Distinct().Count() <= 1;
    }
}

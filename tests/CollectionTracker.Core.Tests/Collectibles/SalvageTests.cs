using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F72")]
public sealed class SalvageTests
{
    private const string Header = "ItemId,SourceItemId,ItemSupplementSource,Min,Max,Probability\n";

    private static readonly Salvage Read = Salvage.FromCsv(Header + "2,1602,1,1,1,100\n5,1602,1,1,2,33.04\n6,1602,1,2,2,3.57\n7,1602,1,,,\n8,5214,2,1,62,100\n10,1,3,1,1,100\n0,1602,1,1,1,5\n9,0,1,1,1,5\nx,1602,1,1,1,5\n");

    private static IReadOnlyList<SalvageResult> Of(IReadOnlyDictionary<uint, IReadOnlyList<SalvageResult>> map, uint item) => map.TryGetValue(item, out var found) ? found : [];

    [Fact]
    [Trait("Spec", "R-743")]
    public void Results_are_read_the_most_likely_first()
    {
        Assert.Equal([new SalvageResult(2, 1000, 1, 1), new SalvageResult(5, 330, 1, 2), new SalvageResult(6, 36, 2, 2), new SalvageResult(7, 0, 0, 0)], Of(Read.Desynthesis, 1602));
        Assert.Equal([new SalvageResult(8, 1000, 1, 62)], Of(Read.Reduction, 5214));
        Assert.Single(Read.Desynthesis);
        Assert.Single(Read.Reduction); // the coffers are elsewhere
    }

    [Fact]
    [Trait("Spec", "R-743")]
    public void The_file_is_read_back()
    {
        var back = Salvage.Parse(Read.Serialize());
        Assert.Equal(4, Of(back.Desynthesis, 1602).Count);
        Assert.Equal(Of(Read.Desynthesis, 1602), Of(back.Desynthesis, 1602));
        Assert.Equal(Of(Read.Reduction, 5214), Of(back.Reduction, 5214));
    }

    [Property]
    [Trait("Spec", "R-743")]
    public bool Any_result_is_read_back(byte[] numbers)
    {
        var results = numbers.Select((n, i) => new SalvageResult((uint)i + 1, 1000 - i, n % 5, (n % 5) + (n / 5))).ToList();
        var back = Salvage.Parse(new Salvage { Desynthesis = new Dictionary<uint, IReadOnlyList<SalvageResult>> { [7] = results } }.Serialize());
        return back.Desynthesis.Count == 1 && back.Desynthesis[7].SequenceEqual(results);
    }

    [Theory]
    [Trait("Spec", "R-743")]
    [Trait("Category", "Adversarial")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("{\"version\":2,\"desynthesis\":{\"1\":[2,3]},\"reduction\":{}}")]
    [InlineData("{\"version\":1,\"desynthesis\":{\"1\":[2]},\"reduction\":{}}")]
    [InlineData("{\"version\":1,\"desynthesis\":{\"1\":[-5,2,3]},\"reduction\":{}}")]
    [InlineData("{\"version\":1,\"desynthesis\":{\"x\":[2,3]},\"reduction\":{}}")]
    public void An_unreadable_file_gives_nothing(string? json)
    {
        Assert.Empty(Salvage.Parse(json).Desynthesis);
        Assert.Empty(Salvage.Parse(json).Reduction);
    }

    [Theory]
    [Trait("Spec", "R-742")]
    [InlineData(1000, Language.French, "100 %")]
    [InlineData(330, Language.French, "33 %")]
    [InlineData(335, Language.English, "34%")]
    [InlineData(36, Language.French, "3,6 %")]
    [InlineData(36, Language.German, "3,6 %")]
    [InlineData(36, Language.English, "3.6%")]
    [InlineData(50, Language.Japanese, "5%")]
    [InlineData(99, Language.French, "9,9 %")]
    [InlineData(1, Language.French, "0,1 %")]
    [InlineData(0, Language.French, "")]
    public void A_chance_is_short(int chance, Language language, string text) => Assert.Equal(text, new SalvageResult(1, chance, 1, 1).Percent(language));

    [Theory]
    [Trait("Spec", "R-742")]
    [InlineData(1, 1, "1x")]
    [InlineData(1, 62, "1-62x")]
    [InlineData(0, 0, "")]
    public void A_quantity_is_a_number_or_a_range(int min, int max, string text) => Assert.Equal(text, new SalvageResult(1, 5, min, max).Quantity);

    [Fact]
    [Trait("Spec", "R-742")]
    [Trait("Category", "Adversarial")]
    public void A_tiny_chance_is_not_an_unknown_one()
        => Assert.Equal(1, Of(Salvage.FromCsv(Header + "2,3,1,1,1,0.01\n").Desynthesis, 3).Select(r => r.Chance).SingleOrDefault());

    private static string[] Page(SalvageFacts facts) => [.. SalvageInfo.Rows(facts, Language.French).Select(r => r.IsHeader ? $"# {r.Label}" : r.Cells is null ? $"{r.Quantity}|{r.Value}" : F64Data.Said(r))];

    private static (LootItem Item, SalvageResult Result) Gives(uint item, int chance, int min = 1, int max = 1) => (F63Data.Item(item), new SalvageResult(item, chance, min, max));

    private static SalvageSource From(uint item, int chance, uint job, int level) => new(F63Data.Item(item), new SalvageResult(99, chance, 1, 1), job, $"Métier {job}", level);

    [Fact]
    [Trait("Spec", "R-740")]
    [Trait("Spec", "R-741")]
    public void Results_come_first_then_sections_by_job_and_level()
        => Assert.Equal(
            [
                "# Épée", "# Résultats possibles : Forgeron, niveau d'objet 5", "1-2x | Objet 5 | 33 %", " | Objet 6 | ",
                "# Obtenu depuis : Métier 9, niveau d'objet 5", "Objet 3 | 100 %", "Objet 2 | 10 %",
                "# Obtenu depuis : Métier 9, niveau d'objet 30", "Objet 1 | 5 %",
                "# Obtenu depuis : Métier 15, niveau d'objet 1", "|Objet 4",
            ],
            Page(new SalvageFacts("Épée")
            {
                Allowed = true, Job = "Forgeron", Level = 5, Results = [Gives(5, 330, 1, 2), Gives(6, 0, 0, 0)],
                From = [From(4, 0, 15, 1), From(1, 50, 9, 30), From(2, 100, 9, 5), From(3, 1000, 9, 5)],
            }));

    [Fact]
    [Trait("Spec", "R-740")]
    public void A_reduction_has_neither_job_nor_level()
        => Assert.Equal(
            ["# Granulat", "# Résultats possibles", "1-62x | Objet 5 | 100 %", "# Obtenu depuis", "Objet 2 | 50 %"],
            Page(new SalvageFacts("Granulat") { Allowed = true, Results = [Gives(5, 1000, 1, 62)], From = [new SalvageSource(F63Data.Item(2), new SalvageResult(1, 500, 1, 1))] }));

    [Fact]
    [Trait("Spec", "R-740")]
    [Trait("Category", "Adversarial")]
    public void Unknown_results_are_not_said()
    {
        Assert.Equal(["# Épée"], Page(new SalvageFacts("Épée") { Allowed = true, Job = "Forgeron", Level = 5 }));
        Assert.Equal(["# Lingot", "# Obtenu depuis : Métier 9, niveau d'objet 5", "Objet 3 | 5 %"], Page(new SalvageFacts("Lingot") { From = [From(3, 50, 9, 5)] }));
    }

    [Fact]
    [Trait("Spec", "R-741")]
    public void Each_line_leads_to_its_item()
        => Assert.All(
            SalvageInfo.Rows(new SalvageFacts("x") { Allowed = true, Results = [Gives(5, 10)], From = [From(3, 50, 9, 5)] }, Language.French).Where(r => !r.IsHeader).Select(r => (r.ItemId, r.Inside)).DefaultIfEmpty(),
            r => Assert.Equal(new InfoTarget(InfoKind.Item, r.ItemId), r.Inside));

    [Property]
    [Trait("Spec", "R-741")]
    public bool No_item_is_lost_and_no_section_is_split(byte[] numbers)
    {
        var from = numbers.Select((n, i) => From((uint)i + 1, n, (uint)(n % 4) + 8, n % 7)).ToList();
        var rows = SalvageInfo.Rows(new SalvageFacts("x") { From = from }, Language.French).Skip(1).ToList();
        var titles = rows.Where(r => r.IsHeader).Select(r => r.Label).ToList();
        return rows.Count(r => !r.IsHeader) == from.Count && titles.Count == titles.Distinct().Count() && titles.Count == from.Select(f => (f.JobId, f.Level)).Distinct().Count();
    }

    [Fact]
    [Trait("Spec", "R-740")]
    public void The_buttons_are_always_there()
    {
        Assert.Equal([InfoPage.Sources, InfoPage.Uses, InfoPage.Desynthesis, InfoPage.Reduction], InfoPages.Of(InfoKind.Item));
        Assert.Equal([InfoPage.Uses, InfoPage.Desynthesis, InfoPage.Reduction], InfoPages.Of(InfoKind.Fish));
        Assert.Empty(InfoPages.Of(InfoKind.Recipe));
        Assert.Equal((InfoKind.Desynthesis, 5u), (InfoPages.Shown(new InfoTarget(InfoKind.Item, 5), InfoPage.Desynthesis).Kind, 5u));
        Assert.Equal(InfoKind.Reduction, InfoPages.Shown(new InfoTarget(InfoKind.Fish, 5), InfoPage.Reduction).Kind);
    }

    [Fact]
    [Trait("Spec", "R-744")]
    [Trait("Category", "Adversarial")]
    public void A_missing_button_shows_the_first_one()
    {
        Assert.Equal(InfoPage.Uses, InfoPages.On([InfoPage.Uses, InfoPage.Reduction], InfoPage.Desynthesis));
        Assert.Equal(InfoPage.Reduction, InfoPages.On([InfoPage.Uses, InfoPage.Reduction], InfoPage.Reduction));
        Assert.Equal(InfoPage.Uses, InfoPages.On([], InfoPage.Uses));
    }

    [Fact]
    [Trait("Spec", "R-741")]
    public void Both_are_named_as_in_the_game()
    {
        var rows = F64Data.Rows(F64Data.Way(OriginKind.Reduction, "a"), F64Data.Way(OriginKind.Desynthesis, "b"));
        Assert.Equal(["Recyclage", "Éthérolyse"], rows.Skip(1).Where(r => r.IsHeader).Select(r => r.Label));
    }
}

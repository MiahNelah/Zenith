using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F67")]
public sealed class F67Tests
{
    private static readonly RecipeFacts Simple = new(F63Data.Item(1), 3, "Forgeron", [new(F63Data.Item(2), 2, false), new(F63Data.Item(9), 5, true)]) { Level = "50 ★", Difficulty = 1420, Durability = 80, Quality = 2750 };

    private static readonly RecipeFacts Hard = Simple with
    {
        LevelMet = false, Book = new RecipeNeed("Armurerie experte I", 7, true), Quest = new RecipeNeed("Une quête", 8, false), Craftsmanship = 1391, Control = 374, MinQuality = 13500,
        Equipment = new RecipeNeed("Gants", 6), Status = "Installation", Specialist = "Forgeron",
    };

    private static Stock Bags(params (uint Id, int Count)[] items) => new(items.ToDictionary(i => i.Id, i => i.Count), new Dictionary<uint, int>());

    private static IReadOnlyList<QuestInfoRow> Rows(RecipeFacts recipe, Stock? stock = null) => RecipeInfo.Rows(recipe, stock, Language.French);

    private static string[] Lines(RecipeFacts recipe, Stock? stock = null) => [.. Rows(recipe, stock).SelectMany(F80Tests.Both).Select(r => r.IsHeader ? $"# {r.Label}" : $"{r.Label}: {r.Quantity}{r.Value}")];

    [Fact]
    [Trait("Spec", "R-710")]
    public void A_simple_recipe_has_its_figures_and_no_conditions()
        => Assert.Equal(
            ["# Objet 1", "Job: Forgeron", "Niveau: 50 ★", "Difficulté: 1 420", "Solidité: 80", "Qualité: 2 750", "Possédés: 4", "Réalisables: 2", "# Ingrédients", ": 2xObjet 2", ": 5xObjet 9"],
            Lines(Simple, Bags((1, 4), (2, 5), (9, 10))));

    [Fact]
    [Trait("Spec", "R-712")]
    public void Every_condition_is_listed()
        => Assert.Equal(
            [
                "# Conditions", "Livre requis: Armurerie experte I", "Quête: Une quête", "Habileté requise: 1 391", "Contrôle requis: 374", "Qualité requise: 13 500",
                "Équipement requis: Gants", "État requis: Installation", "Spécialiste: Forgeron", "# Ingrédients",
            ],
            Lines(Hard).SkipWhile(l => l != "# Conditions").Take(10));

    [Fact]
    [Trait("Spec", "R-712")]
    public void Known_conditions_are_coloured_and_lead_somewhere()
    {
        var rows = Rows(Hard).ToLookup(r => r.Label);
        Assert.Equal([false, true, false, null], new[] { "Job", "Livre requis", "Quête", "Habileté requise" }.Select(l => l == "Job" ? rows[l].First().Beside?.Met : rows[l].First().Met)); // R-864: the level, beside the job
        Assert.Equal([new InfoTarget(InfoKind.Item, 7), new InfoTarget(InfoKind.Item, 6)], new[] { "Livre requis", "Équipement requis" }.Select(l => rows[l].Single().Inside));
        Assert.Equal(8u, rows["Quête"].Single().Quest);
    }

    [Fact]
    [Trait("Spec", "R-711")]
    public void Gear_is_owned_but_is_not_an_ingredient()
    {
        var stock = new Stock(new Dictionary<uint, int> { [2] = 1 }, new Dictionary<uint, int> { [2] = 3 });
        Assert.Equal(4, stock.Owned(2));
        Assert.Equal(1, stock.Craftable([new(F63Data.Item(2), 1, false)]));
    }

    [Fact]
    [Trait("Spec", "R-710")]
    public void An_adjusted_recipe_says_for_which_level() => Assert.Contains("Difficulté: 1 420 (au niveau 100)", Lines(Simple with { AdjustedAt = 100 }));

    [Property]
    [Trait("Spec", "I-710")]
    public bool One_more_would_lack_something(byte[] needs, ushort[] held)
    {
        var parts = needs.Where(n => n > 0).Select((n, i) => new RecipePart(F63Data.Item((uint)(i % 4) + 1), n, false)).ToList();
        var stock = Bags([.. held.Take(4).Select((h, i) => ((uint)i + 1, (int)h))]);
        var times = stock.Craftable(parts);
        bool Enough(int n) => parts.GroupBy(p => p.Item.Id).All(g => (long)g.Sum(p => p.Count) * n <= stock.Owned(g.Key));
        return parts.Count == 0 ? times == 0 : Enough(times) && !Enough(times + 1);
    }

    [Fact]
    [Trait("Spec", "R-711")]
    [Trait("Category", "Adversarial")]
    public void The_same_ingredient_twice_is_added_up() => Assert.Equal(1, Bags((2, 5)).Craftable([new(F63Data.Item(2), 2, false), new(F63Data.Item(2), 2, false)]));

    [Fact]
    [Trait("Spec", "R-711")]
    [Trait("Category", "Adversarial")]
    public void Without_character_the_counts_are_left_out() => Assert.DoesNotContain(Lines(Simple), l => l.Contains("Possédés", StringComparison.Ordinal) || l.Contains("Réalisables", StringComparison.Ordinal));

    [Fact]
    [Trait("Spec", "R-711")]
    [Trait("Category", "Adversarial")]
    public void Nothing_held_is_zero() => Assert.Equal(["Possédés: 0", "Réalisables: 0"], Lines(Simple, Bags()).Where(l => l.EndsWith(": 0", StringComparison.Ordinal)));

    [Fact]
    [Trait("Spec", "R-711")]
    [Trait("Category", "Adversarial")]
    public void A_missing_crystal_blocks_the_recipe() => Assert.Contains("Réalisables: 0", Lines(Simple, Bags((2, 99))));

    [Fact]
    [Trait("Spec", "R-710")]
    [Trait("Category", "Adversarial")]
    public void Zero_figures_are_left_out() => Assert.DoesNotContain(Lines(Simple with { Difficulty = 0, Durability = 0, Quality = 0 }), l => l.Contains("Difficulté", StringComparison.Ordinal) || l.Contains("Solidité", StringComparison.Ordinal) || l.Contains("Qualité", StringComparison.Ordinal) || l == ": ");

    [Fact]
    [Trait("Spec", "R-712")]
    [Trait("Category", "Adversarial")]
    public void Nameless_conditions_leave_no_header()
        => Assert.DoesNotContain("# Conditions", Lines(Simple with { Book = new RecipeNeed(" ", 7), Quest = new RecipeNeed(""), Status = " ", Specialist = "" }));
}

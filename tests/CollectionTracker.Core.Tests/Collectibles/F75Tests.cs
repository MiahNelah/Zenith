using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F75")]
public sealed class F75Tests
{
    private static QuestInfoRow Title(string text) => new(text) { IsHeader = true };

    [Fact]
    [Trait("Spec", "R-772")]
    public void Headings_alone_are_no_content()
    {
        Assert.False(InfoPages.Useful([]));
        Assert.False(InfoPages.Useful([Title("x"), Title("y")]));
        Assert.True(InfoPages.Useful([Title("x"), new QuestInfoRow("", "z")]));
    }

    [Theory]
    [Trait("Spec", "R-773")]
    [InlineData(new int[0], new int[0])]
    [InlineData(new[] { 0, 1 }, new[] { 0, 1, Loot.Coffers, Loot.Elsewhere })]
    [InlineData(new[] { 0, 2, Loot.Elsewhere }, new[] { 0, 1, 2, Loot.Coffers, Loot.Elsewhere })]
    [InlineData(new[] { 2, Loot.Coffers }, new[] { 0, 1, 2, Loot.Coffers, Loot.Elsewhere })]
    [InlineData(new[] { Loot.Coffers, Loot.Elsewhere }, new[] { Loot.Coffers, Loot.Elsewhere })]
    public void Empty_categories_are_kept(int[] parts, int[] slots) => Assert.Equal(slots, Loot.Slots(parts));

    [Property]
    [Trait("Spec", "I-770")]
    public bool No_category_is_lost(byte[] fights)
    {
        var parts = fights.Select(f => f % 9 is var n && n == 8 ? Loot.Coffers : n).Distinct().Order().ToList();
        var slots = Loot.Slots(parts);
        return parts.All(slots.Contains) && slots.SequenceEqual(slots.Distinct().Order());
    }

    [Fact]
    [Trait("Spec", "R-777")]
    public void Materia_and_dyes_can_be_grouped_by_origin()
    {
        MiscRow Row(uint id, uint type) => new(id, $"o{id}", 1, type, "t", 1, 1);
        var tabs = MiscItems.BuildAll([Row(1, 58), Row(2, 58), Row(3, 55), Row(4, 44)], new HashSet<uint>(), id => id == 2 ? [] : [OriginKind.Quest, OriginKind.Exchange], Language.French);
        foreach (var kind in new[] { CollectibleKind.Materia, CollectibleKind.Dye })
        {
            var choices = Groupings.For(tabs[kind].Facets, false, false);
            Assert.Equal(Groupings.None, choices[0]); // R-844
            Assert.Contains(Origins.OriginFacet, choices);
        }

        Assert.DoesNotContain(Origins.OriginFacet, Groupings.For(tabs[CollectibleKind.Consumable].Facets, false, false));
        var facet = tabs[CollectibleKind.Materia].Facets.Single(f => f.Id == Origins.OriginFacet);
        var rows = Groupings.Rows([.. new uint[] { 1, 2 }.Select(i => new ItemRow(i, 1, $"o{i}", RowStatus.Unknown, "", ""))], facet, Language.French);
        Assert.Equal(["Échange (1)", "o1", "Quête (1)", "o1", "Autres (1)", "o2"], rows.Select(r => r.Name));
        Assert.Equal("Par provenance", Loc.Get(Language.French, Groupings.Label(Origins.OriginFacet, false)));
    }

    [Fact]
    [Trait("Spec", "R-771")]
    [Trait("Category", "Adversarial")]
    public void A_source_without_text_is_in_the_unknown_group()
        => Assert.Equal(
            ["Unknown source (1)", "a"],
            DisplayRows.GroupBySource([new ItemRow(1, 1, "a", RowStatus.Missing, "", "") { SourceList = [new Core.Sources.SetSource("Item", "")] }], s => s.Label, Language.English, System.Globalization.CultureInfo.InvariantCulture).Select(r => r.Name));
}

[Trait("Feature", "F76")]
public sealed class F76Tests
{
    private static string[] Page(WorkshopFacts project) => [.. WorkshopInfo.Rows(project, Language.French).Select(r => r.IsHeader ? $"# {r.Label}" : $"{r.Quantity}|{r.Value}")];

    private static (LootItem Item, int Count) Part(uint id, int count) => (F63Data.Item(id), count);

    [Fact]
    [Trait("Spec", "R-780")]
    public void A_project_has_its_plan_and_its_phases()
        => Assert.Equal(
            ["# Coque", "# Plan : prototype I", "6x|Objet 1", "# Phase 1", "18x|Objet 2", "1x|Objet 3", "# Phase 2", "3x|Objet 2"],
            Page(new WorkshopFacts("Coque") { Plan = "prototype I", PlanParts = [Part(1, 6)], Phases = [[Part(2, 18), Part(3, 1)], [Part(2, 3)]] }));

    [Fact]
    [Trait("Spec", "R-780")]
    public void Each_material_leads_to_its_page()
        => Assert.Equal([new InfoTarget(InfoKind.Item, 2)], WorkshopInfo.Rows(new WorkshopFacts("x") { Phases = [[Part(2, 1)]] }, Language.French).Where(r => !r.IsHeader).Select(r => r.Inside));

    [Fact]
    [Trait("Spec", "R-780")]
    [Trait("Category", "Adversarial")]
    public void Without_plan_or_with_an_empty_phase_nothing_is_said()
    {
        Assert.Equal(["# x", "# Phase 2", "1x|Objet 2"], Page(new WorkshopFacts("x") { Plan = " ", Phases = [[], [Part(2, 1)]] }));
        Assert.Equal(["# x"], Page(new WorkshopFacts("x")));
        Assert.Equal(["# x", "# Ingrédients", "2x|Objet 2"], Page(new WorkshopFacts("x") { Phases = [[Part(2, 2), Part(4, 0)]] }));
    }

    [Fact]
    [Trait("Spec", "R-781")]
    public void A_part_gives_its_figures()
        => Assert.Equal(
            ["Rang: 15", "Exploration: +60", "Distance: -15", "Faveur: 0", "Capacité: 9", "Réparation: 2"],
            WorkshopInfo.Rows(new VesselPart("Rang : ", 15, [("Exploration", 60), ("Distance", -15), ("Faveur", 0)], "Capacité", 9, 2), Language.French).SelectMany(F80Tests.Both).Select(r => $"{r.Label}: {r.Value}"));

    [Fact]
    [Trait("Spec", "R-781")]
    [Trait("Category", "Adversarial")]
    public void A_nameless_figure_is_left_out()
        => Assert.Equal(["Rang"], WorkshopInfo.Rows(new VesselPart("Rang", 1, [(" ", 60)], "", 9, 0), Language.French).Select(r => r.Label));

    [Fact]
    [Trait("Spec", "R-780")]
    [Trait("Category", "Adversarial")]
    public void The_workshop_is_an_origin_after_the_craft()
        => Assert.Equal(["Artisanat", "Atelier de compagnie"], F64Data.Rows(F64Data.Way(OriginKind.Workshop, "b"), F64Data.Way(OriginKind.Craft, "a")).Skip(1).Where(r => r.IsHeader).Select(r => r.Label));
}

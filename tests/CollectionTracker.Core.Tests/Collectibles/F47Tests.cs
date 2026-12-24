using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F47Data
{
    /// <summary>Two jobs, three stages: 11 12 | 21 22 | 31 32; stages 2 and 3 share an achievement.</summary>
    public static readonly RelicSeries Series = new("Anima Weapons", 1, 2, [11, 12, 21, 22, 31, 32], [0, 0, 501, 502, 501, 502]);

    public static readonly WeaponRow[] Rows =
    [
        .. Series.Items.Select(id => new WeaponRow(id, $"relic {id}", 100 + id, 60, 200, "Gladiator's Arm", [id % 10 == 1 ? "paladin" : "moine"])),
        new(90, "épée en fer", 190, 12, 20, "Gladiator's Arm", ["paladin"]),
        new(91, "vieille épée", 191, 1, 1, "Gladiator's Arm", ["paladin"], Legacy: true),
    ];

    public static RelicCatalog Catalog() => Weapons.Build([Series], Rows, false, ["paladin", "moine", "sage"], Language.French);

    /// <summary>R-510: weapons and tools mixed in the input, as in the game data.</summary>
    public static RelicCatalog Split(bool tools) => Weapons.Build(
        [Series, new RelicSeries("Skysteel Tools", 3, 1, [61, 71], [0, 0])],
        [
            .. Rows,
            new(61, "pic", 1, 80, 400, Weapons.Gathering, ["mineur"]),
            new(71, "pic +1", 1, 80, 410, Weapons.Gathering, ["mineur"]),
            new(95, "couteau", 1, 1, 1, Weapons.Crafting, ["tanneur"]),
            new(96, "vieux couteau", 1, 1, 1, Weapons.Crafting, ["tanneur"], Legacy: true),
        ],
        tools, ["paladin", "moine", "tanneur", "mineur"], Language.French);

    public static HashSet<uint> Obtained(uint[] owned, params uint[] achieved) => Relics.Obtained([Series], owned.Contains, achieved.Contains);

    public static IReadOnlyList<ItemRow> Lines(IReadOnlySet<uint>? owned, CollectibleQuery? query = null, string grouping = "", OwnershipFilter state = OwnershipFilter.All, Func<uint, int?>? expansionOf = null)
    {
        var c = Catalog();
        var view = F44Data.View(CollectibleKind.Weapon, c.Rows, c.Sources, owned);
        var rows = DisplayRows.Items(view, query ?? CollectibleQuery.Neutral, s => s.Label, Language.French);
        return RelicRows.Build(view, c.Lines, rows, s => s, Language.French, grouping, state, expansionOf, e => e is { } x ? $"x{x}" : "?");
    }
}

[Trait("Feature", "F47")]
public sealed class F47Tests
{
    [Fact]
    [Trait("Spec", "R-502")]
    public void A_later_stage_proves_the_earlier_ones_of_its_job()
        => Assert.Equal([11u, 21u], F47Data.Obtained([21]).Order());

    [Fact]
    [Trait("Spec", "R-503")]
    public void A_shared_achievement_proves_its_last_stage()
        => Assert.Equal([12u, 22u, 32u], F47Data.Obtained([], 502).Order());

    [Property]
    [Trait("Spec", "R-502")]
    public bool Obtained_is_monotonic_and_closed(bool[] flags)
    {
        var owned = F47Data.Series.Items.Where((_, i) => i < (flags?.Length ?? 0) && flags![i]).ToArray();
        var all = F47Data.Obtained(owned);
        return owned.All(all.Contains) && all.SetEquals(F47Data.Obtained([.. all])) && all.All(id => id < 20 || all.Contains(id - 10));
    }

    [Fact]
    [Trait("Spec", "R-505")]
    public void One_line_per_job_with_its_stages()
    {
        var rows = F47Data.Lines(new HashSet<uint> { 11, 21 });
        Assert.Equal(["Anima Weapons (2 / 6)", "Relic 21", "Relic 12"], rows.Select(r => r.Name));
        Assert.Equal(("paladin", "En cours", RowStatus.Available, 21u), (rows[1].Cells[0], rows[1].StatusText, rows[1].Status, rows[1].ItemId));
        Assert.Equal(("moine", "Manquant", RowStatus.Missing), (rows[2].Cells[0], rows[2].StatusText, rows[2].Status));
    }

    [Fact]
    [Trait("Spec", "R-505")]
    public void A_line_with_every_stage_is_finished()
        => Assert.Equal(("Terminé", RowStatus.Owned), F47Data.Lines(new HashSet<uint> { 11, 21, 31 }).Skip(1).Select(r => (r.StatusText, r.Status)).First());

    [Fact]
    [Trait("Spec", "R-505")]
    public void The_last_stage_reached_is_shown_whatever_is_missing_before()
        => Assert.Equal("Relic 31", F47Data.Lines(new HashSet<uint> { 11, 31 })[1].Name);

    [Fact]
    [Trait("Spec", "R-510")]
    public void Weapons_and_facets()
    {
        var c = F47Data.Catalog();
        Assert.Equal(8, c.Rows.Count);
        Assert.Equal(new SetSource("Gladiator's Arm", "Niv. 12, niv. d'objet 20"), c.Sources.For(90).Single());
        Assert.Equal(SourceCategories.Legacy, c.Sources.For(91).Single().Category);
        Assert.Equal("3.0", c.Patches[11]);
        Assert.Equal(["paladin", "moine"], c.Facets.Single(f => f.Id == Weapons.JobFacet).Options.Select(o => o.Key)); // no sage weapon
    }

    [Fact]
    [Trait("Spec", "R-510")]
    public void Weapons_and_tools_are_apart()
    {
        var weapons = F47Data.Split(false);
        var tools = F47Data.Split(true);
        Assert.Equal([11u, 12u, 21u, 22u, 31u, 32u, 90u, 91u], weapons.Rows.Select(r => r.Id).Order());
        Assert.Equal([61u, 71u, 95u, 96u], tools.Rows.Select(r => r.Id).Order());
        Assert.Equal(["Skysteel Tools"], tools.Lines.Select(l => l.Series));
        Assert.Equal(["mineur", "tanneur"], tools.Facets.Single(f => f.Id == Weapons.JobFacet).Options.Select(o => o.Key).Order());
        Assert.DoesNotContain("mineur", weapons.Facets.Single(f => f.Id == Weapons.JobFacet).Options.Select(o => o.Key));
    }

    [Property]
    [Trait("Spec", "R-512")]
    public bool The_two_categories_share_the_view_exactly(bool[] owned)
    {
        var c = F47Data.Catalog();
        var ids = c.Rows.Select(r => r.Id).Where((_, i) => i < (owned?.Length ?? 0) && owned![i]).ToHashSet();
        var view = F44Data.View(CollectibleKind.Weapon, c.Rows, c.Sources, ids);
        var stages = c.Lines.SelectMany(l => l.Stages).ToHashSet();
        var relics = CollectibleViewBuilder.Restrict(view, stages.Contains);
        var simple = CollectibleViewBuilder.Restrict(view, id => !stages.Contains(id));
        return relics.Total == 6 && simple.Total == 2 && relics.Owned + simple.Owned == view.Owned
               && relics.Entries.Concat(simple.Entries).ToHashSet().SetEquals(view.Entries)
               && relics.Categories.SequenceEqual(["Anima Weapons"]) && !simple.Categories.Contains("Anima Weapons");
    }

    [Fact]
    [Trait("Spec", "R-507")]
    public void The_global_total_leaves_ordinary_weapons_out()
    {
        var recap = RecapBuilder.Build(["Weapon"], [new("Weapon", 11, true, 1), new("Weapon", 90, true, 0, InTotal: false)], new HashSet<string> { "Weapon" });
        Assert.Equal(new Progress(1, 1), recap.Global);
        Assert.Equal(new Progress(2, 2), recap.Sections.Single().Progress);
        Assert.Equal([(int?)1], recap.Expansions.Select(e => e.Expansion));
    }
}

[Trait("Feature", "F47")]
[Trait("Category", "Adversarial")]
public sealed class F47AdversarialTests
{
    private const string Head = """{"results":[""";

    private static string Entry(int id, int order, string type, int jobs, string achievement = "null")
        => $$$"""{"id":{{{id}}},"order":{{{order}}},"achievement_id":{{{achievement}}},"type":{"name":"{{{type}}}","jobs":{{{jobs}}},"expansion":3}}""";

    [Fact]
    [Trait("Spec", "R-512")]
    public void A_category_counts_neither_excluded_items_nor_an_unknown_character()
    {
        var c = F47Data.Catalog();
        var catalog = CollectibleCatalogBuilder.Build(CollectibleKind.Weapon, c.Rows);
        var view = CollectibleViewBuilder.Build(catalog, null, c.Sources, null, new ContentExclusion(false, false, true));
        var simple = CollectibleViewBuilder.Restrict(view, id => id >= 90);
        Assert.Equal((false, 0, 1, 1), (simple.Known, simple.Owned, simple.Total, simple.Excluded)); // the 1.0 sword is excluded
        Assert.DoesNotContain(SourceCategories.Legacy, simple.Categories);
    }

    [Fact]
    [Trait("Spec", "R-512")]
    public void An_empty_category_is_a_valid_view()
    {
        var c = F47Data.Catalog();
        var none = CollectibleViewBuilder.Restrict(F44Data.View(CollectibleKind.Weapon, c.Rows, c.Sources, new HashSet<uint> { 11 }), _ => false);
        Assert.Equal((0, 0, 0), (none.Entries.Count, none.Owned, none.Total));
        Assert.Empty(none.Categories);
    }

    [Fact]
    [Trait("Spec", "R-510")]
    public void Every_known_series_is_in_exactly_one_tab()
        => Assert.Equal(5, Relics.Keys.Count(Relics.IsTool));

    [Fact]
    [Trait("Spec", "R-502")]
    public void Another_job_proves_nothing() => Assert.DoesNotContain(11u, F47Data.Obtained([32]));

    [Fact]
    [Trait("Spec", "R-503")]
    public void Achievement_zero_never_counts() => Assert.Empty(Relics.Obtained([F47Data.Series], _ => false, id => id == 0));

    [Fact]
    [Trait("Spec", "R-505")]
    public void Without_character_nothing_is_claimed()
    {
        var rows = F47Data.Lines(null);
        Assert.Equal("Anima Weapons (? / 6)", rows[0].Name);
        Assert.Equal((RowStatus.Unknown, null, "Relic 11", "paladin"), (rows[1].Status, rows[1].StatusText, rows[1].Name, rows[1].Cells[0]));
    }

    [Fact]
    [Trait("Spec", "R-505")]
    public void Filters_hide_lines_but_not_the_real_progress()
    {
        var rows = F47Data.Lines(new HashSet<uint> { 11, 21, 31 }, new CollectibleQuery(Text: "relic 22"));
        Assert.Equal(["Anima Weapons (3 / 6)", "Relic 12"], rows.Select(r => r.Name));
        Assert.Equal("Manquant", rows[1].StatusText);
        Assert.Empty(F47Data.Lines(new HashSet<uint>(), new CollectibleQuery(Text: "zzz")));
    }

    [Fact]
    [Trait("Spec", "R-500")]
    public void Missing_item_does_not_shift_the_others()
    {
        var c = Weapons.Build([F47Data.Series], F47Data.Rows.Where(r => r.Id != 21), false, ["paladin"], Language.French);
        Assert.Equal([[11u, 31u], [12u, 22u, 32u]], c.Lines.Select(l => l.Stages.ToArray()));
        Assert.EndsWith("étape 3/3", c.Sources.For(31).Single().Label, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nope")]
    [InlineData("[]")]
    [InlineData("""{"version":2,"series":[]}""")]
    [InlineData("""{"version":1,"series":[1,{"key":"x","expansion":0,"jobs":0,"items":[1],"achievements":[0]}]}""")]
    [InlineData("""{"version":1,"series":[{"key":"x","expansion":0,"jobs":2,"items":[1,2,3],"achievements":[0,0,0]}]}""")]
    [InlineData("""{"version":1,"series":[{"key":"x","expansion":0,"jobs":1,"items":[-1],"achievements":[0]}]}""")]
    [Trait("Spec", "R-500")]
    public void Invalid_resource_is_empty(string? json) => Assert.Empty(Relics.Parse(json));

    [Fact]
    [Trait("Spec", "R-500")]
    public void Resource_round_trips()
    {
        var back = Assert.Single(Relics.Parse(Relics.Serialize([F47Data.Series])));
        Assert.Equal((F47Data.Series.Key, 1, 2, 3), (back.Key, back.Expansion, back.Jobs, back.Stages));
        Assert.Equal(F47Data.Series.Items, back.Items);
        Assert.Equal(F47Data.Series.Achievements, back.Achievements);
    }

    [Fact]
    [Trait("Spec", "R-500")]
    public void Generator_refuses_partial_stages()
        => Assert.Throws<FormatException>(() => Relics.FromFfxivCollect(Head + Entry(1, 1, "A Relic Reborn", 2) + "]}"));

    [Fact]
    [Trait("Spec", "R-500")]
    public void Every_series_has_a_name_in_every_language()
        => Assert.All(Relics.Keys, k => Assert.All(Enum.GetValues<Language>(), l => Assert.False(string.IsNullOrWhiteSpace(Loc.Get(l, Relics.Label(k)!.Value)))));
}

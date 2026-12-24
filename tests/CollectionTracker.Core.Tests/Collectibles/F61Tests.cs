using System.Text.Json;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F61Data
{
    public const string Key = "Eureka Armor";

    /// <summary>Two pieces (11 and 12), three stages.</summary>
    public static readonly RelicSeries Series = new(Key, 2, 2, [11, 12, 21, 22, 31, 32], [0, 0, 0, 0, 0, 0]);

    public static ArmourCatalog Build(params RelicSeries[] series) => Armours.Build(
        new uint[] { 11, 21, 31 }.Select(id => F59Data.Piece(id, EquipSlot.Head, 70, jobs: ["Paladin", "Moine"]))
            .Concat(new uint[] { 12, 22, 32 }.Select(id => F59Data.Piece(id, EquipSlot.Body, 70, jobs: ["Paladin"])))
            .Append(F59Data.Piece(1)),
        [], ["Paladin", "Moine"], Language.French, series.Length == 0 ? [Series] : series);

    public static IReadOnlyList<ItemRow> Lines(ArmourCatalog c, IReadOnlySet<uint> owned, string grouping = Groupings.None)
    {
        var view = F44Data.View(CollectibleKind.Armour, c.Rows, c.Sources, owned);
        var rows = DisplayRows.Items(view, new CollectibleQuery(), s => s.Label, Language.French, new ItemRowOptions { TypeOf = c.Types.GetValueOrDefault });
        return RelicRows.Build(view, c.Lines, rows, s => s, Language.French, grouping);
    }

    /// <summary>A whole FFXIV Collect document, one item per slot and stage; <paramref name="count"/> changes the size of a type.</summary>
    public static string Document(Func<string, int, int>? count = null)
    {
        (string Name, int Size, int Jobs)[] types =
        [
            .. new[] { "A Relic Reborn", "Anima Weapons", "Eureka Weapons", "Resistance Weapons", "Manderville Weapons", "Phantom Weapons", "Lucis Tools", "Skysteel Tools", "Resplendent Tools", "Splendorous Tools", "Cosmic Tools" }.Select(t => (t, 2, 1)),
            .. new[] { "Eureka Job Armor", "Eureka Job Armor +1", "Eureka Job Armor +2", "Eureka Anemos Armor", "Elemental Armor", "Elemental Armor +1", "Elemental Armor +2", "Idealized Armor", "Bozjan Armor", "Augmented Bozjan Armor",
                "Law's Order", "Augmented Law's Order", "Blade's Armor", "Arcanaut's Armor", "Arcanaut's Armor +1", "Arcanaut's Armor +2", "Phantom Vision", "Phantom Vision +1", "Phantom Vision +2", "Phantom Vision +3", "GARO Armor" }.Select(t => (t, 10, 2)),
        ];
        var id = 0;
        return JsonSerializer.Serialize(new
        {
            results = types.SelectMany(t => Enumerable.Range(1, count?.Invoke(t.Name, t.Size) ?? t.Size)
                .Select(order => new { id = ++id, order, achievement_id = (int?)null, type = new { name = t.Name, jobs = t.Jobs, expansion = 4 } })),
        });
    }
}

[Trait("Feature", "F61")]
public sealed class F61Tests
{
    [Fact]
    [Trait("Spec", "R-660")]
    public void Eight_series_of_armour_follow_the_weapons_and_tools()
    {
        Assert.Equal(8, Relics.Keys.Count(Relics.IsArmour));
        Assert.Equal("Armures d'Eurêka", Loc.Get(Language.French, Relics.Label(F61Data.Key)!.Value));
        Assert.DoesNotContain(Relics.Keys, k => Relics.IsArmour(k) && Relics.IsTool(k));
    }

    [Fact]
    [Trait("Spec", "R-661")]
    public void A_piece_is_a_line_with_its_type_and_its_stages()
    {
        var rows = F61Data.Lines(F61Data.Build(), new HashSet<uint> { 11, 21 });
        Assert.Equal([$"{F61Data.Key} (2 / 6)", "P21", "P12"], rows.Select(r => r.Name)); // the last stage reached, else the first
        Assert.Equal(("Tête", "En cours", ""), (rows[1].SectionLabel, rows[1].StatusText, rows[1].Sources));
        Assert.Equal([true, true, false], rows[1].Steps);
        Assert.Equal(("Torse", "Manquant"), (rows[2].SectionLabel, rows[2].StatusText));
    }

    [Fact]
    [Trait("Spec", "R-662")]
    public void The_types_of_a_series_are_put_end_to_end()
    {
        var series = Relics.FromFfxivCollect(F61Data.Document());
        Assert.Equal(Relics.Keys, series.Select(s => s.Key));
        Assert.Equal([(10, 4), (10, 3), (10, 1), (10, 2), (10, 2), (10, 1), (10, 3), (10, 4)], series.Where(s => Relics.IsArmour(s.Key)).Select(s => (s.Jobs, s.Stages)));
        var eureka = series.Single(s => s.Key == F61Data.Key).Items;
        Assert.Equal(Enumerable.Range((int)eureka[0], 40).Select(i => (uint)i), eureka);
    }

    [Fact]
    [Trait("Spec", "R-664")]
    public void By_job_the_header_names_every_job_of_the_piece()
        => Assert.Equal(["Paladin, Moine (0 / 3)", "P11", "Paladin (0 / 3)", "P12"], F61Data.Lines(F61Data.Build(), new HashSet<uint>(), FacetBuilder.JobFacet).Select(r => r.Name));

    [Theory]
    [Trait("Spec", "R-665")]
    [InlineData(new[] { 5, 95, 100 }, new[] { "1–9", "90–99", "100" })]
    [InlineData(new[] { 90, 98 }, new[] { "90–99" })]
    [InlineData(new[] { 100, 105 }, new[] { "100–109" })]
    [InlineData(new[] { 1 }, new[] { "1–9" })]
    [InlineData(new[] { 0 }, new string[0])]
    public void The_maximum_level_has_its_own_name(int[] levels, string[] labels)
    {
        var facet = Weapons.LevelFacetOf([.. levels.Select((l, i) => ((uint)i + 1, l))]);
        Assert.Equal(labels, facet.Options.Select(o => o.Label));
        Assert.All(facet.Values.Where(v => levels[v.Key - 1] > 0), v => Assert.Contains(Assert.Single(v.Value), facet.Options.Select(o => o.Key)));
    }

    [Property]
    [Trait("Spec", "I-660")]
    public bool Regular_and_relic_pieces_make_every_piece(uint[] owned)
    {
        var c = F61Data.Build();
        var view = F44Data.View(CollectibleKind.Armour, c.Rows, c.Sources, owned.Select(i => i % 40).ToHashSet());
        var stages = c.Lines.SelectMany(l => l.Stages).ToHashSet();
        var relics = CollectibleViewBuilder.Restrict(view, stages.Contains);
        var simple = CollectibleViewBuilder.Restrict(view, id => !stages.Contains(id));
        return relics.Total == 6 && simple.Total == 1 && relics.Owned + simple.Owned == view.Owned && relics.Categories.SequenceEqual([F61Data.Key]) && !simple.Categories.Contains(F61Data.Key);
    }
}

[Trait("Feature", "F61")]
[Trait("Category", "Adversarial")]
public sealed class F61AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-663")]
    public void A_later_stage_proves_only_the_same_piece()
        => Assert.Equal([12u, 22u], Relics.Obtained([F61Data.Series], id => id == 22, _ => false).Order());

    [Theory]
    [Trait("Spec", "R-662")]
    [InlineData("Eureka Job Armor +1", 5)] // whole jobs, but fewer pieces than the first stage
    [InlineData("Eureka Anemos Armor", 0)]
    [InlineData("Phantom Vision +3", 11)]
    public void Types_that_do_not_match_are_refused(string type, int size)
        => Assert.Throws<FormatException>(() => Relics.FromFfxivCollect(F61Data.Document((t, n) => t == type ? size : n)));

    [Fact]
    [Trait("Spec", "I-660")]
    public void Armour_series_stay_out_of_the_weapons_and_tools()
    {
        var weapon = new WeaponRow(11, "Épée", 1, 1, 1, Weapons.Combat, ["Paladin"]);
        Assert.Empty(Weapons.Build([F61Data.Series], [weapon], false, ["Paladin"], Language.French).Lines);
        Assert.Empty(Weapons.Build([F61Data.Series], [weapon with { Category = Weapons.Crafting }], true, ["Paladin"], Language.French).Lines);
    }

    [Fact]
    [Trait("Spec", "I-660")]
    public void Weapon_series_stay_out_of_the_armour()
        => Assert.Empty(F61Data.Build(F61Data.Series with { Key = "Eureka Weapons" }).Lines);

    [Fact]
    [Trait("Spec", "R-661")]
    public void Unknown_items_are_skipped_without_losing_the_line()
    {
        var c = F61Data.Build(F61Data.Series with { Items = [999, 12, 21, 998, 31, 32] });
        Assert.Equal([[21u, 31u], [12u, 32u]], c.Lines.Select(l => l.Stages.ToArray()));
        Assert.Equal("P21", c.Lines[0].Name);
        Assert.Empty(F61Data.Build(F61Data.Series with { Items = [991, 992, 993, 994, 995, 996] }).Lines);
    }

    [Fact]
    [Trait("Spec", "R-661")]
    public void A_single_stage_piece_is_done_at_once()
    {
        var row = F61Data.Lines(F61Data.Build(new RelicSeries("Blade's Armor", 3, 1, [11], [0])), new HashSet<uint> { 11 })[1];
        Assert.Equal(("P11", "Terminé", 1), (row.Name, row.StatusText, row.Steps.Count));
    }

    [Fact]
    [Trait("Spec", "R-641")]
    public void Relic_pieces_keep_their_type_and_facets()
    {
        var c = F61Data.Build();
        Assert.Equal("Tête", c.Types[31]);
        Assert.Equal([11u, 12u, 21u, 22u, 31u, 32u], c.Rows.Select(r => r.Id).Where(id => Facets.Matches(c.Facets, F44Data.Choose(Weapons.LevelFacet, "7"), id)).Order());
        Assert.Equal(2, Expansions.FromPatch(c.Patches[31]));
    }

    [Fact]
    [Trait("Spec", "R-660")]
    public void Without_series_the_tab_has_one_category()
        => Assert.Empty(Armours.Build([F59Data.Piece(1)], [], [], Language.French).Lines);
}

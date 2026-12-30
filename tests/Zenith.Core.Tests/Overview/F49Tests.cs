using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using Zenith.Core.Tests.Collectibles;
using FsCheck.Xunit;

namespace Zenith.Core.Tests.Overview;

internal static class F49Data
{
    public static readonly Facet Job = new("job", Text.FacetJob, [new("p", "Paladin"), new("m", "Moine"), new("all", "Tous")],
        new Dictionary<uint, IReadOnlyList<string>> { [1] = ["p", "all"], [2] = ["m", "p"], [3] = [] }) { NotGroup = "all" };

    public static ItemRow Row(uint id, RowStatus status = RowStatus.Missing, string? text = null) => new(id, 1, $"r{id}", status, "", "") { StatusText = text };

    public static SetRow Set(uint id, CompletionState state = CompletionState.NotStarted) => new(id, 1, $"s{id}", "0/5", 0, state, WishState.None);

    public static string[] Names(IEnumerable<ItemRow> rows) => [.. rows.Select(r => r.Name)];
}

[Trait("Feature", "F49")]
public sealed class F49Tests
{
    [Fact]
    [Trait("Spec", "R-530")]
    public void Default_order_is_gear_then_duties_then_the_rest()
    {
        Assert.Equal(["Outfit", "Armour", "Weapon", "Tool", "Craft", "Instance", "Dungeon", "VariantDungeon", "DeepDungeon", "TreasureDungeon", "Trial", "Raid", "AllianceRaid", "Leve"], Sections.DefaultOrder.Take(14));
        Assert.Equal(Enum.GetNames<CollectibleKind>().Where(k => k is not ("FieldOperation" or "Diadem" or "Firmament" or "IslandSanctuary" or "SoulCrystal")).Append(Sections.Outfit).Order(), Sections.DefaultOrder.Order());
    }

    [Fact]
    [Trait("Spec", "R-532")]
    public void Items_go_under_each_of_their_groups_and_the_rest_last()
        => Assert.Equal(["Paladin (2)", "r2", "r1", "Moine (1)", "r2", "Autres (2)", "r3", "r9"],
            F49Data.Names(Groupings.Rows([F49Data.Row(3), F49Data.Row(2), F49Data.Row(9), F49Data.Row(1)], F49Data.Job, Language.French)));

    [Fact]
    [Trait("Spec", "R-533")]
    public void States_start_with_what_is_under_way()
        => Assert.Equal(["Débloqué (1)", "r3", "Manquant (2)", "r2", "r4", "Obtenu (1)", "r1"],
            F49Data.Names(Groupings.RowsByState([F49Data.Row(1, RowStatus.Owned), F49Data.Row(2), F49Data.Row(3, RowStatus.Available, "Débloqué"), F49Data.Row(4)], Language.French)));

    [Property]
    [Trait("Spec", "I-530")]
    public bool Grouping_keeps_every_row(byte[] ids)
    {
        var rows = (ids ?? []).Distinct().Select(i => F49Data.Row(i, (RowStatus)(i % 4))).ToList();
        var facet = Groupings.Rows(rows, F49Data.Job, Language.French);
        var state = Groupings.RowsByState(rows, Language.French).Where(r => !r.IsHeader).ToList();
        return facet.Where(r => !r.IsHeader).ToHashSet().SetEquals(rows) && state.Count == rows.Count && state.ToHashSet().SetEquals(rows)
               && (rows.Count > 0 || facet.Count == 0);
    }

    [Fact]
    [Trait("Spec", "R-531")]
    public void Offered_groupings_follow_the_facets()
    {
        Assert.Equal(["", "expansion", "state", "job"], Groupings.For([F49Data.Job], false));
        Assert.Equal(["", "expansion", "state", "job"], Groupings.For([F49Data.Job], true));
        Assert.Equal(["", "expansion", "state"], Groupings.For([], false));
        Assert.Equal(["region", "company", "level", "job"], Groupings.For(F44Data.Build(F44Data.Leve(1)).Facets, false).Skip(3));
    }

    [Fact]
    [Trait("Spec", "R-531")]
    public void Outfits_are_grouped_too()
    {
        Assert.Equal(["Paladin (1)", "s1", "Autres (1)", "s8"], Groupings.Sets([F49Data.Set(1), F49Data.Set(8)], F49Data.Job, Language.French).Select(s => s.Name));
        Assert.Equal(["InProgress (1)", "s2", "NotStarted (1)", "s1"], Groupings.SetsByState([F49Data.Set(1), F49Data.Set(2, CompletionState.InProgress)], s => s.ToString()).Select(s => s.Name));
        Assert.Equal(["x0 (1)", "s2", "x1 (1)", "s1"], Groupings.SetsByExpansion([F49Data.Set(1), F49Data.Set(2)], id => id == 1 ? 1 : 0, e => $"x{e}").Select(s => s.Name));
    }

    [Fact]
    [Trait("Spec", "R-535")]
    public void Outfit_jobs_keep_their_order_and_other_categories_follow()
    {
        var facets = OutfitFacets.Build([(1, ["Toutes les classes"], 1), (2, ["Moine"], 60), (3, ["Paladin", "Moine"], 90)], ["Paladin", "Moine", "Sage"]);
        Assert.Equal(["Paladin", "Moine", "Toutes les classes"], facets[0].Options.Select(o => o.Label));
        Assert.Equal(["1–9", "60–69", "90"], facets[1].Options.Select(o => o.Label));
        Assert.All(facets, f => Assert.False(f.GroupOnly || f.FilterOnly)); // R-1662
    }

    [Fact]
    [Trait("Spec", "R-534")]
    public void Relics_by_job_or_by_state()
    {
        var owned = new HashSet<uint> { 11, 21 };
        Assert.Equal(["paladin (2 / 3)", "Relic 21 (Anima Weapons)", "moine (0 / 3)", "Relic 12 (Anima Weapons)"], F49Data.Names(F47Data.Lines(owned, grouping: "job")));
        Assert.Equal(["En cours (1)", "Relic 21 (Anima Weapons)", "Manquant (1)", "Relic 12 (Anima Weapons)"], F49Data.Names(F47Data.Lines(owned, grouping: "state")));
    }

    [Fact]
    [Trait("Spec", "R-536")]
    public void A_relic_line_gives_each_stage()
        => Assert.Equal([true, false, false], F47Data.Lines(new HashSet<uint> { 11 })[1].Steps);
}

[Trait("Feature", "F49")]
[Trait("Category", "Adversarial")]
public sealed class F49AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-532")]
    public void Every_company_is_not_a_group()
    {
        var c = F44Data.Build(F44Data.Leve(1, 13), F44Data.Leve(2));
        var facet = c.Facets.Single(f => f.Id == Leves.CompanyFacet);
        Assert.Equal(["Maelstrom (1)", "r1", "Hors Grande Compagnie (1)", "r2"], F49Data.Names(Groupings.Rows([F49Data.Row(1), F49Data.Row(2)], facet, Language.French)));
    }

    [Fact]
    [Trait("Spec", "R-532")]
    public void Old_headers_are_replaced_and_nothing_gives_nothing()
    {
        var once = Groupings.Rows([F49Data.Row(1)], F49Data.Job, Language.French);
        Assert.Equal(once, Groupings.Rows(once, F49Data.Job, Language.French));
        Assert.Empty(Groupings.Rows([], F49Data.Job, Language.French));
        Assert.Empty(Groupings.RowsByState([], Language.French));
        Assert.Empty(Groupings.Sets([], F49Data.Job, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-533")]
    public void An_unknown_state_is_a_group_of_its_own()
        => Assert.Equal(["? (1)", "r1"], F49Data.Names(Groupings.RowsByState([F49Data.Row(1, RowStatus.Unknown)], Language.French)));

    [Fact]
    [Trait("Spec", "R-532")]
    public void A_repeated_key_does_not_repeat_the_row()
    {
        var facet = F49Data.Job with { Values = new Dictionary<uint, IReadOnlyList<string>> { [1] = ["p", "p"] } };
        Assert.Equal(["Paladin (1)", "r1"], F49Data.Names(Groupings.Rows([F49Data.Row(1)], facet, Language.French)));
    }

    [Fact]
    [Trait("Spec", "R-532")]
    public void An_item_only_in_the_overlapping_option_goes_with_the_others()
    {
        var facet = F49Data.Job with { Values = new Dictionary<uint, IReadOnlyList<string>> { [1] = ["all"] } };
        Assert.Equal(["Autres (1)", "r1"], F49Data.Names(Groupings.Rows([F49Data.Row(1)], facet, Language.French)));
    }

    [Fact]
    [Trait("Spec", "R-531")]
    public void Every_grouping_has_a_name_and_group_only_facets_never_filter()
    {
        var c = F44Data.Build(F44Data.Leve(1));
        Assert.Equal(["Par extension", "Par état", "Par région", "Par Grande Compagnie", "Par tranche de niveau", "Par classe/métier"],
            Groupings.For(c.Facets, false).Skip(1).Select(g => Loc.Get(Language.French, Groupings.Label(g, false))));
        Assert.Equal("Par série", Loc.Get(Language.French, Groupings.Label("", true)));
        Assert.Equal(["job"], c.Facets.Where(f => f.GroupOnly).Select(f => f.Id));
    }

    [Fact]
    [Trait("Spec", "R-534")]
    public void Relic_groups_work_without_character()
    {
        Assert.Equal(["? (2)", "Relic 11 (Anima Weapons)", "Relic 12 (Anima Weapons)"], F49Data.Names(F47Data.Lines(null, grouping: "state")));
        Assert.All(F47Data.Lines(null)[1].Steps, s => Assert.False(s));
    }

    [Fact]
    [Trait("Spec", "R-535")]
    public void Outfit_without_job_or_level_is_in_no_group()
    {
        var facets = OutfitFacets.Build([(1, [], 0)], []);
        Assert.All(facets, f => Assert.Empty(f.Options));
        Assert.Equal(["Autres (1)", "s1"], Groupings.Sets([F49Data.Set(1)], facets[0], Language.French).Select(s => s.Name));
    }
}

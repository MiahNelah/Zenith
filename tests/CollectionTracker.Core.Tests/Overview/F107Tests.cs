using System.Globalization;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F107")]
public sealed class F107Tests
{
    private static readonly IReadOnlyList<WishColumn> All = WishColumns.All(CultureInfo.InvariantCulture);
    private static readonly Dictionary<string, string> Any = [];

    private static WishLine Line(uint id, string name, string tab = "Montures", string[]? sources = null, int level = 0, ItemTraits traits = default)
        => new(new ItemRow(id, id, name, RowStatus.Missing, string.Empty, string.Empty) { Section = tab }, tab) { Categories = sources ?? [], Details = [.. (sources ?? []).Select(s => $"détail {s}")], Item = level == 0 ? null : new ItemProperties(traits, Level: level) };

    private static WishColumn By(Text heading) => All.Single(c => c.Column.Heading == heading && c.Column.Facet is null);

    private static IReadOnlyList<WishColumn> Usual => [.. All.Where(c => !c.Column.Optional)];

    private static string[] Shown(IReadOnlyList<WishLine> lines, WishColumn? by = null, HeadingSort? sort = null, IReadOnlyList<WishColumn>? columns = null)
        => [.. WishColumns.Rows(lines, columns ?? Usual, by, sort ?? HeadingSorts.None, Language.French).Select(r => r.IsHeader ? $"# {r.Name}" : r.Name)];

    [Fact]
    [Trait("Spec", "R-1090")]
    public void The_columns_shown_at_first()
    {
        Assert.Equal([Text.ColumnTab, Text.ColumnSource, Text.ColumnDetail], Usual.Select(c => c.Column.Heading));
        Assert.Equal(["Montures", "Boutique, Raid", "détail Boutique; détail Raid"], WishColumns.Rows([Line(1, "a", sources: ["Boutique", "Raid"])], Usual, null, HeadingSorts.None, Language.French)[0].Cells);
        Assert.Equal(All.Count, All.Select(c => c.Column.Id).Distinct().Count());
    }

    [Fact]
    [Trait("Spec", "R-1090")]
    [Trait("Category", "Adversarial")]
    public void An_empty_column_is_not_offered()
    {
        Assert.Equal(Usual, WishColumns.Offered(All, []));
        var offered = WishColumns.Offered(All, [Line(1, "a", level: 90) with { Patch = " " }]).Select(c => c.Column.Heading).ToList();
        Assert.Contains(Text.ColumnItemLevel, offered);
        Assert.DoesNotContain(Text.ColumnPatch, offered);
        Assert.DoesNotContain(Text.ColumnSellPrice, offered);
        Assert.DoesNotContain(offered, h => h is Text.ColumnStatus or Text.ColumnProgress);
    }

    [Fact]
    [Trait("Spec", "R-1091")]
    public void Under_each_of_its_values()
        => Assert.Equal(["# Boutique (2)", "a", "b", "# Raid (1)", "a", "# Source inconnue (1)", "c"], Shown([Line(1, "a", sources: ["Raid", "Boutique"]), Line(2, "b", sources: ["Boutique"]), Line(3, "c")], By(Text.ColumnSource)));

    [Fact]
    [Trait("Spec", "R-1091")]
    [Trait("Category", "Adversarial")]
    public void A_sort_moves_the_sections()
    {
        WishLine[] lines = [Line(1, "b", "Cartes"), Line(2, "a", "Montures"), Line(3, "c", "Cartes")];
        Assert.Equal(["# Montures (1)", "a", "# Cartes (2)", "b", "c"], Shown(lines, By(Text.ColumnTab), new HeadingSort(nameof(Text.ColumnName), false)));
        Assert.Equal(["# Cartes (2)", "c", "b", "# Montures (1)", "a"], Shown(lines, By(Text.ColumnTab), new HeadingSort(nameof(Text.ColumnName), true)));
        Assert.Equal(["# Cartes (2)", "b", "c", "# Montures (1)", "a"], Shown(lines, By(Text.ColumnTab), new HeadingSort("hidden", true)));
    }

    [Fact]
    [Trait("Spec", "R-1091")]
    [Trait("Category", "Adversarial")]
    public void Numbers_are_not_sorted_as_texts()
    {
        WishLine[] lines = [Line(1, "a", level: 90), Line(2, "b", level: 700), Line(3, "c"), Line(4, "d", level: 1000)];
        var level = By(Text.ColumnItemLevel);
        Assert.Equal(["a", "b", "d", "c"], Shown(lines, sort: new HeadingSort(level.Column.Id, false), columns: [level]));
        Assert.Equal(["d", "b", "a", "c"], Shown(lines, sort: new HeadingSort(level.Column.Id, true), columns: [level]));
        Assert.Equal(["# Niveau d'objet : 90 (1)", "# Niveau d'objet : 700 (1)", "# Niveau d'objet : 1,000 (1)", "# Autres (1)"], Shown(lines, level).Where(l => l[0] == '#').Select(l => l.Replace("Niv. objet", "Niveau d'objet", StringComparison.Ordinal)));
    }

    [Fact]
    [Trait("Spec", "R-1091")]
    [Trait("Category", "Adversarial")]
    public void An_answer_says_to_what()
    {
        var dye = All.Single(c => c.Column.Facet == ItemFilters.IdOf(ItemTraits.Dye));
        var rows = Shown([Line(1, "a", level: 5, traits: ItemTraits.Dye), Line(2, "b", level: 5)], dye);
        Assert.Equal([$"# {Loc.Get(Language.French, Text.TraitDye)} : Oui (1)", "a", $"# {Loc.Get(Language.French, Text.TraitDye)} : Non (1)", "b"], rows);
    }

    [Fact]
    [Trait("Spec", "R-1092")]
    public void The_filters()
    {
        WishLine[] lines = [Line(1, "Épée", "Armes", ["Raid"]), Line(2, "chocobo", "Montures", ["Boutique"]), Line(3, "mog", "Montures", ["Raid"]) with { Outfit = "Tenue d'hiver" }];
        string[] Left(Dictionary<string, string> chosen, string search = "", IReadOnlyList<WishColumn>? offered = null) => [.. WishColumns.Filter(lines, offered ?? All, chosen, search).Select(l => l.Row.Name)];
        Assert.Equal(["chocobo", "mog"], Left(new() { [nameof(Text.ColumnTab)] = "Montures" }));
        Assert.Equal(["mog"], Left(new() { [nameof(Text.ColumnTab)] = "Montures", [nameof(Text.ColumnSource)] = "Raid" }));
        Assert.Equal(["Épée"], Left(Any, " EPEE "));
        Assert.Equal(["mog"], Left(Any, "hiver"));
        Assert.Equal(["chocobo"], Left(Any, "détail bout"));
    }

    [Fact]
    [Trait("Spec", "R-1092")]
    [Trait("Category", "Adversarial")]
    public void A_filter_that_is_no_longer_offered_hides_nothing()
    {
        WishLine[] lines = [Line(1, "a")];
        Dictionary<string, string> chosen = new() { [nameof(Text.NativeExpansion)] = "Stormblood", ["ghost"] = "x" };
        Assert.Single(WishColumns.Filter(lines, WishColumns.Offered(All, lines), chosen, string.Empty));
        Assert.Empty(WishColumns.Filter(lines, All, chosen, string.Empty));
    }

    [Property]
    [Trait("Spec", "I-1090")]
    [Trait("Category", "Adversarial")]
    public bool Every_wish_is_shown(byte[] seeds, byte by, byte sort, bool descending)
    {
        WishLine[] lines = [.. (seeds ?? []).Select((s, i) => Line((uint)i + 1, $"n{s % 7}", $"t{s % 3}", [.. Enumerable.Range(0, s % 4).Select(k => $"s{k}")], s % 5 * 100, (ItemTraits)s) with { ExpansionName = s % 2 == 0 ? null : "x", Expansion = s % 2 })];
        var offered = WishColumns.Offered(All, lines);
        var group = by % (offered.Count + 1) is var g && g == offered.Count ? null : offered[g];
        var rows = WishColumns.Rows(WishColumns.Filter(lines, offered, Any, string.Empty), offered, group, new HeadingSort(offered[sort % offered.Count].Column.Id, descending), Language.French);
        return rows.Where(r => !r.IsHeader).Select(r => r.Id).ToHashSet().SetEquals(lines.Select(l => l.Row.Id)) && rows.Where(r => !r.IsHeader).All(r => r.Cells!.Count == offered.Count) && rows.Any(r => r.IsHeader) == (group is not null && lines.Length > 0);
    }
}

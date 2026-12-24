using System.Globalization;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F97")]
public sealed class F97Tests
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly IReadOnlyList<ItemStat> Stats = [new(12, "Dégâts physiques"), new(14, "Délai", StatFormat.Seconds), new(1, "Force"), new(6571, "Distance", StatFormat.WithSign), new(99, "Personne")];

    private static readonly Dictionary<uint, StatValue[]> Values = new()
    {
        [1] = [new(12, 9), new(14, 2800), new(6571, -15)],
        [2] = [new(12, 100), new(6571, 0)],
        [3] = [new(1, 5), new(6571, 40)],
    };

    private static IReadOnlyList<ListCell> Offered(CollectibleKind kind = CollectibleKind.Weapon) => ColumnChoices.Optional(
        kind, RowCells.Of(kind),
        new OptionalFacts([], _ => null, _ => null, _ => null, French) { Stats = Stats, StatsOf = id => Values.GetValueOrDefault(id) ?? [] }, [1, 2, 3, 4]);

    private static RowFacts Row(uint id) => new([], null, c => c, s => s.Label) { Id = id };

    private static uint[] Sorted(string column, bool descending)
        => [.. RowSorts.Apply(new uint[] { 4, 1, 2, 3 }, RowSorts.Choices(Offered(), new SortColumns(_ => null), true).Single(c => c.Column.Id == column), descending, Row)];

    [Fact]
    [Trait("Spec", "R-981")]
    public void One_hidden_column_per_statistic_that_a_line_has()
    {
        var offered = Offered();
        Assert.Equal(["Dégâts physiques", "Délai", "Force", "Distance"], offered.Select(c => c.Column.Title(Language.French)));
        Assert.Equal(["stat.12", "stat.14", "stat.1", "stat.6571"], offered.Select(c => c.Column.Id));
        Assert.All(offered, c => Assert.True(c.Column is { Optional: true, Right: true, Stat: not null }));
    }

    [Fact]
    [Trait("Spec", "R-980")]
    public void A_cell_tells_the_value_of_its_line()
        => Assert.Equal(["9", "2,80", "", "-15"], Offered().Select(c => c.Value(Row(1))));

    [Fact]
    [Trait("Spec", "R-982")]
    [Trait("Category", "Adversarial")]
    public void Numbers_sort_by_value_and_nothing_goes_last()
    {
        Assert.Equal([1u, 2u, 4u, 3u], Sorted("stat.12", false)); // 9 before 100
        Assert.Equal([2u, 1u, 4u, 3u], Sorted("stat.12", true));
    }

    [Fact]
    [Trait("Spec", "R-982")]
    [Trait("Category", "Adversarial")]
    public void A_negative_value_and_zero_are_values()
    {
        Assert.Equal([1u, 2u, 3u, 4u], Sorted("stat.6571", false));
        Assert.Equal([3u, 2u, 1u, 4u], Sorted("stat.6571", true));
    }

    [Theory]
    [Trait("Spec", "R-980")]
    [Trait("Category", "Adversarial")]
    [InlineData(-15, StatFormat.WithSign, "-15")]
    [InlineData(0, StatFormat.WithSign, "0")]
    [InlineData(60, StatFormat.WithSign, "+60")]
    [InlineData(3120, StatFormat.Seconds, "3,12")]
    [InlineData(847, StatFormat.Plain, "847")]
    public void A_value_in_words(int value, StatFormat format, string expected) => Assert.Equal(expected, ItemStats.Text(value, format, French));

    [Fact]
    [Trait("Spec", "R-980")]
    [Trait("Category", "Adversarial")]
    public void The_best_quality_without_the_empty_rows_of_the_sheet()
        => Assert.Equal([new StatValue(12, 78), new StatValue(1, 90), new StatValue(3, 7)],
            ItemStats.Best([new(12, 70), new(21, 0), new(1, 79), new(0, 5)], [new(12, 8), new(1, 11), new(3, 7), new(0, 9)]));

    [Property]
    [Trait("Spec", "R-980")]
    [Trait("Category", "Adversarial")]
    public bool Each_statistic_once_with_its_whole_value((byte Stat, byte Value)[] values, (byte Stat, byte Value)[] better)
    {
        StatValue[] all = [.. (values ?? []).Select(v => new StatValue(v.Stat, v.Value))], more = [.. (better ?? []).Select(v => new StatValue(v.Stat, v.Value))];
        var best = ItemStats.Best(all, more);
        return best.Select(v => v.Stat).Distinct().Count() == best.Count
               && best.All(v => v.Stat != 0 && v.Value == all.Concat(more).Where(o => o.Stat == v.Stat).Sum(o => o.Value) && ItemStats.Of(best, v.Stat) == v.Value)
               && all.Concat(more).Where(o => o.Stat != 0 && o.Value > 0).All(o => ItemStats.Of(best, o.Stat) is not null);
    }

    [Fact]
    [Trait("Spec", "R-981")]
    public void The_statistics_follow_the_other_columns_under_a_title()
    {
        ColumnLine<string>[] expected = [new(null, "a"), new(null, "b"), new("Stats", null), new(null, "x"), new(null, "y")];
        Assert.Equal(expected, ColumnLines.Of<string>(["a", "b"], ["x", "y"], "Stats"));
    }

    [Property]
    [Trait("Spec", "R-981")]
    [Trait("Category", "Adversarial")]
    public bool No_column_is_lost_nor_a_title_alone(byte columns, byte stats)
    {
        string[] own = [.. Enumerable.Range(0, columns % 50).Select(i => $"c{i}")], more = [.. Enumerable.Range(0, stats % 50).Select(i => $"s{i}")];
        var lines = ColumnLines.Of<string>(own, more, "Stats");
        return lines.Select(l => l.Item).OfType<string>().SequenceEqual(own.Concat(more))
               && lines.Count(l => l.Title is not null) == (own.Length > 0 && more.Length > 0 ? 1 : 0);
    }

    [Fact]
    [Trait("Spec", "R-912")]
    [Trait("Category", "Adversarial")]
    public void Two_statistics_are_chosen_apart()
    {
        var saved = new Dictionary<string, bool>();
        ColumnChoices.Set(saved, Offered()[0].Column, true);
        Assert.Equal(["stat.12"], ColumnChoices.Chosen(Offered(), saved).Select(c => c.Column.Id));
    }
}

using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Tests.Outfits;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F100")]
public sealed class F100Tests
{
    private const string Natural = "game";

    [Fact]
    [Trait("Spec", "R-1011")]
    public void Up_then_down_then_nothing()
    {
        var now = new HeadingSort(Natural, false);
        HeadingSort[] seen = [now = HeadingSorts.Next(now, "a", Natural), now = HeadingSorts.Next(now, "a", Natural), HeadingSorts.Next(now, "a", Natural)];
        Assert.Equal([new("a", false), new("a", true), new(Natural, false)], seen);
    }

    [Theory]
    [Trait("Spec", "R-1011")]
    [Trait("Category", "Adversarial")]
    [InlineData(true)]
    [InlineData(false)]
    public void Another_column_starts_up(bool descending) => Assert.Equal(new HeadingSort("b", false), HeadingSorts.Next(new HeadingSort("a", descending), "b", Natural));

    [Fact]
    [Trait("Spec", "R-1012")]
    [Trait("Category", "Adversarial")]
    public void The_column_of_the_game_order_goes_both_ways()
    {
        Assert.Equal(new HeadingSort(Natural, true), HeadingSorts.Next(new HeadingSort(Natural, false), Natural, Natural));
        Assert.Equal(new HeadingSort(Natural, false), HeadingSorts.Next(new HeadingSort(Natural, true), Natural, Natural));
    }

    [Property]
    [Trait("Spec", "R-1011")]
    [Trait("Category", "Adversarial")]
    public bool Three_clicks_always_end_without_sort(bool descending, byte column)
    {
        var start = new HeadingSort("other", descending);
        var id = $"c{column}";
        return HeadingSorts.Next(HeadingSorts.Next(HeadingSorts.Next(start, id, Natural), id, Natural), id, Natural) == new HeadingSort(Natural, false);
    }

    [Theory]
    [Trait("Spec", "R-1012")]
    [InlineData("a", false, "▲ Nom")]
    [InlineData("a", true, "▼ Nom")]
    [InlineData("b", true, "Nom")]
    public void Only_the_sorting_column_has_a_mark(string sorting, bool descending, string expected) => Assert.Equal(expected, HeadingSorts.Title("Nom", "a", new HeadingSort(sorting, descending)));

    [Fact]
    [Trait("Spec", "R-1012")]
    [Trait("Category", "Adversarial")]
    public void No_mark_without_sort() => Assert.Equal("Nom", HeadingSorts.Title("Nom", "a", null));

    [Theory]
    [Trait("Spec", "R-1014")]
    [Trait("Category", "Adversarial")]
    [InlineData(true, new[] { SetSortOrder.Name, SetSortOrder.Progress, SetSortOrder.State })]
    [InlineData(false, new[] { SetSortOrder.Name, SetSortOrder.Pieces })]
    public void Outfits_not_followed_do_not_sort_by_what_is_owned(bool followed, SetSortOrder[] expected)
        => Assert.Equal(expected, OutfitColumns.Sets.Select(c => HeadingSorts.OutfitSort(c, followed)).OfType<SetSortOrder>());

    [Theory]
    [Trait("Spec", "R-1014")]
    [Trait("Category", "Adversarial")]
    [InlineData(SetSortOrder.Progress, false, SetSortOrder.Pieces)]
    [InlineData(SetSortOrder.State, false, SetSortOrder.SetId)]
    [InlineData(SetSortOrder.Pieces, true, SetSortOrder.Progress)]
    [InlineData(SetSortOrder.State, true, SetSortOrder.State)]
    [InlineData(SetSortOrder.Name, false, SetSortOrder.Name)]
    public void A_saved_sort_never_tells_what_is_owned(SetSortOrder saved, bool followed, SetSortOrder expected) => Assert.Equal(expected, HeadingSorts.Effective(saved, followed));

    [Theory]
    [Trait("Spec", "R-1014")]
    [Trait("Category", "Adversarial")]
    [InlineData(false, new uint[] { 3, 1, 4, 2 })]
    [InlineData(true, new uint[] { 2, 1, 4, 3 })]
    public void Outfits_by_number_of_pieces_whatever_is_owned(bool descending, uint[] expected)
        => Assert.Equal(expected, QueryTestData.Ids(SetQueryEngine.Apply([QueryTestData.Entry(1, "a", acquired: 5, total: 5), QueryTestData.Entry(2, "b", total: 11), QueryTestData.Entry(3, "c", acquired: 2), QueryTestData.Entry(4, "d", total: 5)],
            new SetQuery(Sort: SetSortOrder.Pieces, Descending: descending), null)));

    [Theory]
    [Trait("Spec", "R-1013")]
    [Trait("Category", "Adversarial")]
    [InlineData(false)]
    [InlineData(true)]
    public void Outfits_by_state_without_counted_piece_last(bool descending)
    {
        var sorted = SetQueryEngine.Apply(Enum.GetValues<CompletionState>().Concat(Enum.GetValues<CompletionState>()).Select((s, i) => QueryTestData.Entry((uint)i + 1, $"s{i}", s)), new SetQuery(Sort: SetSortOrder.State, Descending: descending), null).Select(e => e.Progress.Completion).ToList();
        CompletionState[] order = descending ? [CompletionState.NotStarted, CompletionState.InProgress, CompletionState.Complete, CompletionState.NotApplicable]
            : [CompletionState.Complete, CompletionState.InProgress, CompletionState.NotStarted, CompletionState.NotApplicable];
        Assert.Equal(sorted.OrderBy(s => Array.IndexOf(order, s)), sorted);
        Assert.Equal(8, sorted.Count);
    }
}

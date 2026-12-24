using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;
using static CollectionTracker.Core.Tests.Outfits.OwnershipTestData;

namespace CollectionTracker.Core.Tests.Outfits;

internal static class QueryTestData
{
    public static SetEntry Entry(uint id, string name, CompletionState state = CompletionState.NotStarted, int acquired = 0, int total = 2,
        SetGender gender = SetGender.Unisex, string[]? pieceNames = null, params SetSource[] sources)
    {
        var pieces = (pieceNames ?? ["Piece"]).Select((n, i) => new OutfitPiece((uint)(id * 100 + i), n, (EquipSlot)i, GenderRestriction.Unisex)).ToArray();
        var set = new OutfitSet(id, name, pieces);
        return new SetEntry(new SetProgress(set, [], total, acquired, acquired, state), gender, sources);
    }

    public static HashSet<string> Cats(params string[] c) => [.. c];

    public static IReadOnlyList<uint> Ids(IEnumerable<SetEntry> entries) => [.. entries.Select(e => e.Set.SetId)];

    public static List<SetEntry> Sample() =>
    [
        Entry(1, "Tenue d'Éclat", CompletionState.Complete, 2, 2, sources: new SetSource("Event", "Moonfire")),
        Entry(2, "Tenue onirique", CompletionState.InProgress, 1, 2, SetGender.Female, sources: new SetSource("Premium", "Mog Station")),
        Entry(3, "Ensemble estival", CompletionState.NotStarted, 0, 2, SetGender.Male, ["Débardeur rouge", "Short"], new SetSource("Dungeon", "X")),
        Entry(4, "Armure a.*b", CompletionState.InProgress, 1, 4),
    ];
}

[Trait("Feature", "F8")]
public sealed class SetQueryTests
{
    [Fact]
    [Trait("Spec", "R-70")]
    public void Text_matches_set_or_piece_names()
    {
        Assert.Equal([2u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery("onirique"), null)));
        Assert.Equal([3u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery("débardeur"), null)));
    }

    [Fact]
    [Trait("Spec", "R-72")]
    public void States_filter()
    {
        var q = new SetQuery(States: new HashSet<CompletionState> { CompletionState.InProgress });
        Assert.Equal([2u, 4u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), q, null)));
    }

    [Fact]
    [Trait("Spec", "R-54")]
    public void Gender_filter_uses_character()
    {
        var q = new SetQuery(Gender: GenderFilter.OppositeOnly);
        Assert.Equal([3u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), q, Gender.Female)));
    }

    [Fact]
    [Trait("Spec", "R-73")]
    public void Include_and_exclude_categories()
    {
        var include = new SetQuery(IncludeCategories: QueryTestData.Cats("Event", "Premium"));
        var exclude = new SetQuery(ExcludeCategories: QueryTestData.Cats("Premium", "Event"));

        Assert.Equal([1u, 2u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), include, null)));
        Assert.Equal([3u, 4u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), exclude, null)));
    }

    [Theory]
    [Trait("Spec", "R-75")]
    [InlineData(SetSortOrder.Name, false, new uint[] { 4, 3, 1, 2 })]
    [InlineData(SetSortOrder.Progress, true, new uint[] { 1, 2, 4, 3 })]
    [InlineData(SetSortOrder.SetId, true, new uint[] { 4, 3, 2, 1 })]
    public void Sorting(SetSortOrder sort, bool descending, uint[] expected)
        => Assert.Equal(expected, QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery(Sort: sort, Descending: descending), null)));

    private static List<SetEntry> RandomEntries(byte[] seeds)
        => [.. (seeds ?? []).Select((b, i) => QueryTestData.Entry(
            (uint)i + 1,
            (b % 4) switch { 0 => "Éclat", 1 => "eclat", 2 => "Tenue", _ => "Armure" },
            (CompletionState)(b % 4),
            b % 3,
            2,
            (SetGender)(b % 4),
            null,
            new SetSource((b % 5) switch { 0 => "Event", 1 => "Premium", 2 => "Dungeon", 3 => "PvP", _ => "Quest" }, "")))];

    private static SetQuery RandomQuery(byte q) => new(
        Text: (q % 4) switch { 0 => null, 1 => "eclat", 2 => "TEN", _ => " " },
        States: q % 3 == 0 ? null : new HashSet<CompletionState> { (CompletionState)(q % 4) },
        Gender: (GenderFilter)(q % 3),
        IncludeCategories: q % 5 == 0 ? QueryTestData.Cats("Event", "PvP") : null,
        ExcludeCategories: q % 7 == 0 ? QueryTestData.Cats("premium") : null,
        Sort: (SetSortOrder)(q % 3),
        Descending: q % 2 == 0);

    [Property]
    [Trait("Spec", "I-70")]
    public bool Filter_is_a_restriction(byte[] seeds, byte q, bool female)
    {
        var entries = RandomEntries(seeds);
        var result = SetQueryEngine.Apply(entries, RandomQuery(q), female ? Gender.Female : Gender.Male);
        return result.All(entries.Contains) && result.Distinct().Count() == result.Count;
    }

    [Property]
    [Trait("Spec", "I-71")]
    public bool Neutral_query_keeps_everything(byte[] seeds)
        => SetQueryEngine.Apply(RandomEntries(seeds), SetQuery.Neutral, Gender.Male).Count == (seeds?.Length ?? 0);

    [Property]
    [Trait("Spec", "I-72")]
    public bool Filter_is_idempotent(byte[] seeds, byte q, bool female)
    {
        var character = female ? Gender.Female : Gender.Male;
        var query = RandomQuery(q);
        var once = SetQueryEngine.Apply(RandomEntries(seeds), query, character);
        return once.SequenceEqual(SetQueryEngine.Apply(once, query, character));
    }
}

[Trait("Feature", "F8")]
[Trait("Category", "Adversarial")]
public sealed class SetQueryAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-71")]
    public void Regex_metacharacters_are_literal()
    {
        Assert.Equal([4u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery("a.*b"), null)));
        Assert.Equal([4u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery(".*"), null)));
        Assert.Empty(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery("[("), null));
    }

    [Theory]
    [Trait("Spec", "R-70")]
    [InlineData("eclat")]
    [InlineData("ÉCLAT")]
    [InlineData("e\u0301clat")] // decomposed é
    [InlineData("  éclat  ")]
    public void Case_diacritics_and_padding_are_ignored(string text)
        => Assert.Equal([1u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery(text), null)));

    [Theory]
    [Trait("Spec", "R-70")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Blank_text_matches_everything(string text)
        => Assert.Equal(4, SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery(text), null).Count);

    [Fact]
    [Trait("Spec", "R-74")]
    public void Exclude_wins_over_include_regardless_of_case()
    {
        var q = new SetQuery(IncludeCategories: QueryTestData.Cats("PREMIUM"), ExcludeCategories: QueryTestData.Cats("premium"));
        Assert.Empty(SetQueryEngine.Apply(QueryTestData.Sample(), q, null));
    }

    [Fact]
    [Trait("Spec", "R-73")]
    public void Set_without_metadata_has_the_unknown_category()
    {
        Assert.Equal([4u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery(IncludeCategories: QueryTestData.Cats("unknown")), null)));
        Assert.DoesNotContain(4u, QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery(IncludeCategories: QueryTestData.Cats("Premium")), null)));
        Assert.DoesNotContain(4u, QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery(ExcludeCategories: QueryTestData.Cats(SourceCategories.Unknown)), null)));
    }

    [Fact]
    [Trait("Spec", "R-75")]
    public void Ties_are_broken_by_set_id_in_both_directions()
    {
        List<SetEntry> entries = [QueryTestData.Entry(30, "Same"), QueryTestData.Entry(10, "same"), QueryTestData.Entry(20, "Sàme")];

        Assert.Equal([10u, 20u, 30u], QueryTestData.Ids(SetQueryEngine.Apply(entries, new SetQuery(Sort: SetSortOrder.Name), null)));
        Assert.Equal([10u, 20u, 30u], QueryTestData.Ids(SetQueryEngine.Apply(entries, new SetQuery(Sort: SetSortOrder.Name, Descending: true), null)));
        Assert.Equal([10u, 20u, 30u], QueryTestData.Ids(SetQueryEngine.Apply(entries, new SetQuery(Sort: SetSortOrder.Progress, Descending: true), null)));
    }

    [Fact]
    public void Huge_and_exotic_text_does_not_throw()
    {
        Assert.Empty(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery(new string('x', 100_000)), null));
        Assert.Empty(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery("\uD800"), null)); // lone surrogate
    }

    [Theory]
    [Trait("Spec", "R-70")]
    [InlineData("\0")]
    [InlineData("\u00AD")] // soft hyphen (Cf)
    [InlineData("\u200D\u0007")] // zero-width joiner + bell
    public void Ignorable_only_text_counts_as_blank(string text)
        => Assert.Equal(4, SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery(text), null).Count);

    [Fact]
    [Trait("Spec", "R-70")]
    public void Ignorable_characters_inside_text_are_stripped()
        => Assert.Equal([2u], QueryTestData.Ids(SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery("oni\u00ADrique\0"), null)));

    [Fact]
    public void Empty_state_set_means_all_states_and_null_args_are_rejected()
    {
        Assert.Equal(4, SetQueryEngine.Apply(QueryTestData.Sample(), new SetQuery(States: new HashSet<CompletionState>()), null).Count);
        Assert.Throws<ArgumentNullException>(() => SetQueryEngine.Apply(null!, SetQuery.Neutral, null));
        Assert.Throws<ArgumentNullException>(() => SetQueryEngine.Apply([], null!, null));
    }
}

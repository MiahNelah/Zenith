using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F55")]
public sealed class F55Tests
{
    internal static QuestCatalog Build(params QuestRow[] rows) => Quests.Build(rows, [], Language.French, e => $"X{e}");

    internal static QuestRow[] Companies() =>
    [
        F54Data.Named(1, "En bonne compagnie (Vipères)") with { Locks = [2, 3] },
        F54Data.Named(2, "En bonne compagnie (Maelstrom)") with { Locks = [1, 3] },
        F54Data.Named(3, "En bonne compagnie (Immortels)") with { Locks = [1, 2] },
        F54Data.Named(11, "Gridania", 1), F54Data.Named(12, "Limsa", 2), F54Data.Named(13, "Ul'dah", 3),
        F54Data.Named(20, "Suite", 11, 12, 13) with { AnyPrevious = true },
    ];

    [Fact]
    [Trait("Spec", "R-590")]
    public void One_line_for_the_three_companies()
    {
        var c = Build(Companies());
        Assert.Equal(["En bonne compagnie", "Gridania", "Limsa", "Ul'dah", "Suite"], c.Rows.Select(r => r.Name));
        Assert.Equal([1u, 2u, 3u], c.Variants[1].Order());
    }

    [Fact]
    [Trait("Spec", "R-591")]
    public void What_follows_the_other_companies_goes_away()
    {
        var c = Build(Companies());
        Assert.Equal([1u, 12u, 20u], c.Rows.Select(r => r.Id).Where(id => c.Possible(id, F52Data.Done(2))).Order());
        Assert.Equal([1u, 11u, 12u, 13u, 20u], c.Rows.Select(r => r.Id).Where(id => c.Possible(id, F52Data.Done())).Order());
    }

    [Fact]
    [Trait("Spec", "R-590")]
    public void Company_quests_of_three_genres_are_one()
    {
        QuestRow Of(uint id, uint company) => F54Data.Named(id, $"Opération (C{company})") with { Company = company, CompanyName = $"C{company}", Genre = 200 + id, GenreName = $"Quêtes C{company}", Category = 96, CategoryName = "Compagnies" };
        var c = Build(Of(1, 1), Of(2, 2), Of(3, 3));
        Assert.Equal("Opération", Assert.Single(c.Rows).Name);
        Assert.Null(c.Rows[0].Description);
        Assert.Equal("Compagnies, Niv. 1", c.Sources.For(1).Single().Label);
        Assert.True(c.Counted(1, F52Data.Done(), 3));
        Assert.Contains(1u, c.Available(F52Data.Progress([], company: 3)));
    }

    [Fact]
    [Trait("Spec", "R-592")]
    public void Sources_by_expansion_in_order()
    {
        var c = Build(F52Data.Quest(1) with { Expansion = 2 }, F52Data.Quest(2) with { Expansion = 0 }, F52Data.Side(3) with { Section = 4, Expansion = 1 }, F52Data.Side(4), F52Data.Side(5) with { Event = true });
        string Source(uint id) => c.Sources.For(id).Single().Category;
        Assert.Equal("Épopée — X2", c.SourceNames[Source(1)]);
        Assert.Equal("Épopée — X0", c.SourceNames[Source(2)]);
        Assert.True(StringComparer.OrdinalIgnoreCase.Compare(Source(2), Source(1)) < 0);
        Assert.Equal("Tribus — X1", c.SourceNames[Source(3)]);
        Assert.Equal("Sidequests", Source(4));
        Assert.Equal(SourceCategories.Event, Source(5));
        Assert.Equal(["Épopée — X0", "Épopée — X2", "Quêtes annexes", "Tribus — X1", "Événement saisonnier"], c.Facets.Single(f => f.Id == FacetBuilder.TypeFacet).Options.Select(o => o.Label));
    }

    [Fact]
    [Trait("Spec", "R-592")]
    public void Events_can_be_excluded_everywhere()
        => Assert.True(new ContentExclusion(false, true).Excludes(Build(F52Data.Side(5) with { Event = true }).Sources.For(5)));

    [Property]
    [Trait("Spec", "R-568")]
    public bool Every_state_group_opens_then_closes(byte[] seeds)
    {
        RowStatus[] all = [RowStatus.Owned, RowStatus.Available, RowStatus.Missing];
        var rows = (seeds ?? []).Select((n, i) => new ItemRow((uint)i + 1, 0, $"q{i}", all[n % 3], string.Empty, string.Empty)).ToList();
        var grouped = Groupings.RowsByState(rows, Language.French);
        var open = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<ItemRow> Shown() => GroupFolds.Apply(grouped, open, false, true, null, GroupFolds.States(grouped, null));
        var closed = Shown();
        foreach (var header in closed)
        {
            open.Add(GroupFolds.Key(header)); // what a click does
        }

        var opened = Shown();
        foreach (var header in opened.Where(r => r.IsHeader))
        {
            open.Remove(GroupFolds.Key(header));
        }

        return closed.All(r => r.IsHeader) && opened.Count(r => !r.IsHeader) == rows.Count && open.Count == 0 && Shown().SequenceEqual(closed);
    }

    [Property]
    [Trait("Spec", "I-580")]
    public bool Merging_still_loses_nothing(byte[] seeds)
    {
        var rows = (seeds ?? []).Select((n, i) => F54Data.Named((uint)i + 1, $"q{n % 3} (v{i})") with { Company = (uint)(n / 3 % 4), Genre = (uint)(n % 5) + 1 }).ToList();
        return Build([.. rows]).Variants.Values.SelectMany(v => v).Order().SequenceEqual(rows.Select(r => r.Id));
    }
}

[Trait("Feature", "F55")]
[Trait("Category", "Adversarial")]
public sealed class F55AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-590")]
    public void Two_parts_are_not_variants()
        => Assert.Equal(2, F55Tests.Build(F54Data.Named(1, "Science (première partie)"), F54Data.Named(2, "Science (deuxième partie)", 1)).Rows.Count);

    [Fact]
    [Trait("Spec", "R-590")]
    public void Without_exclusion_they_stay_apart()
        => Assert.Equal(2, F55Tests.Build(F54Data.Named(1, "Un présent (Brumée)"), F54Data.Named(2, "Un présent (La Coupe)")).Rows.Count);

    [Fact]
    [Trait("Spec", "R-590")]
    public void A_lock_one_way_is_not_an_exclusion()
        => Assert.Equal(2, F55Tests.Build(F54Data.Named(1, "A (x)") with { Locks = [2] }, F54Data.Named(2, "A (y)")).Rows.Count);

    [Fact]
    [Trait("Spec", "R-590")]
    public void Twice_the_same_company_is_not_an_exclusion()
        => Assert.Equal(2, F55Tests.Build(F54Data.Named(1, "A (x)") with { Company = 1 }, F54Data.Named(2, "A (y)") with { Company = 1 }).Rows.Count);

    [Fact]
    [Trait("Spec", "R-590")]
    public void A_name_that_is_only_a_parenthesis_is_kept()
        => Assert.Equal("(x)", F55Tests.Build(F54Data.Named(1, "(x)") with { Locks = [2] }, F54Data.Named(2, "(y)") with { Locks = [1] }).Rows[0].Name);

    [Fact]
    [Trait("Spec", "R-591")]
    public void Different_names_that_exclude_each_other_keep_their_lines()
    {
        var c = F55Tests.Build(F54Data.Named(1, "Ronka conquérant") with { Locks = [2] }, F54Data.Named(2, "Ronka bienveillant") with { Locks = [1] }, F54Data.Named(3, "Stèle", 2));
        Assert.Equal(3, c.Rows.Count);
        Assert.False(c.Possible(3, F52Data.Done(1)));
        Assert.True(c.Possible(3, F52Data.Done()));
    }

    [Fact]
    [Trait("Spec", "R-592")]
    public void Unknown_expansion_has_a_source_too()
    {
        var c = F55Tests.Build(F52Data.Quest(1) with { Expansion = null });
        Assert.Equal("Épopée", c.SourceNames[c.Sources.For(1).Single().Category]);
    }
}

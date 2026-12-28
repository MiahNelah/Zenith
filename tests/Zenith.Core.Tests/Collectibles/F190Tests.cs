using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F190")]
public sealed class F190Tests
{
    private static QuestRow Tribal(uint id, bool daily) => F52Data.Quest(id) with { Section = 4, SectionKey = "Tribal Quests", Category = 40, CategoryName = "Tribus", Genre = daily ? 41u : 40u, GenreName = "Amalj'aa", Repeatable = daily };

    private static readonly QuestCatalog Catalog = Quests.Build([Tribal(1, false), Tribal(2, true), F52Data.Side(3) with { Repeatable = true }], [], Language.French);

    [Fact]
    [Trait("Spec", "R-1800")]
    public void The_daily_quests_of_the_tribes_have_no_line()
    {
        Assert.Equal([1u, 3u], Catalog.Rows.Select(r => r.Id).Order());
        Assert.Null(Catalog.LineOf(2));
    }

    [Fact]
    [Trait("Spec", "R-1800")]
    [Trait("Category", "Adversarial")]
    public void They_are_still_known_for_their_sheet_and_the_spoilers()
    {
        Assert.Contains(2u, Catalog.Graph.Rows.Keys);
        Assert.Contains(2u, Catalog.Raw.Rows.Keys);
        Assert.True(Catalog.Patches.ContainsKey(2));
    }
}

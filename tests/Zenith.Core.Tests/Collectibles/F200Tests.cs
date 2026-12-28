using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Collectibles;

[Trait("Feature", "F200")]
public sealed class F200Tests
{
    private static IReadOnlyList<QuestInfoRow> Rows(Func<uint, bool>? route, Func<uint, bool>? version = null, bool? done = null) => Duties.RouteRows(F53Data.Variant, route, version, done, Language.French);

    [Fact]
    [Trait("Spec", "R-1900")]
    public void Each_route_and_each_version_has_its_state()
    {
        var rows = Rows(id => id == 2, id => id == 37001, true);
        Assert.Equal(["Voies : 1 / 3", "Difficultés : 2 / 3"], rows.Where(r => r.IsHeader).Skip(1).Select(r => r.Label));
        Assert.Equal([RowStatus.Missing, RowStatus.Owned, RowStatus.Missing, RowStatus.Owned, RowStatus.Owned, RowStatus.Missing], rows.Where(r => !r.IsHeader).Select(r => r.Status!.Value));
        Assert.Equal(["À trouver", "Trouvée", "À trouver", "Terminé", "Terminé", "À faire"], rows.Where(r => !r.IsHeader).Select(r => r.StatusText));
    }

    [Fact]
    [Trait("Spec", "R-1901")]
    public void Only_a_route_that_is_found_leads_to_its_story()
        => Assert.Equal([new InfoTarget(InfoKind.Route, 2)], Rows(id => id == 2).Select(r => r.Inside).OfType<InfoTarget>());

    [Fact]
    [Trait("Spec", "R-1900")]
    [Trait("Category", "Adversarial")]
    public void Nothing_is_told_of_what_is_not_read()
    {
        var rows = Rows(null);
        Assert.Equal(["Voies", "Difficultés"], rows.Where(r => r.IsHeader).Skip(1).Select(r => r.Label));
        Assert.All(rows, r => Assert.True(r is { Status: null, StatusText: null, Inside: null }));
        Assert.Single(Duties.RouteRows(F53Data.Variant with { Routes = [], Versions = [] }, _ => true, _ => true, true, Language.French)); // only the title
    }

    [Fact]
    [Trait("Spec", "R-1901")]
    [Trait("Category", "Adversarial")]
    public void A_story_waits_for_its_route()
    {
        Assert.True(Duties.StoryRows("Voie", " Récit. ", true, Language.French)[1] is { Label: "Récit", Value: "Récit.", Wraps: true });
        Assert.Single(Duties.StoryRows("Voie", "Récit.", false, Language.French));
        Assert.Single(Duties.StoryRows("Voie", " ", true, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-1902")]
    public void Their_loot_is_called_rewards()
    {
        var deep = new DutyRow(5, 5, "Palais des morts", 0, 60, 21, "Deep Dungeons", 5, 0, "the Palace of the Dead");
        Assert.All([F53Data.Variant, deep], d => Assert.Equal("Récompenses", Loot.PartLabel(Loot.Elsewhere, d, Language.French)));
        Assert.Equal("Articles", Loot.PartLabel(Loot.Bought, deep, Language.French));
        Assert.Equal("Complétion", Loot.PartLabel(Loot.Elsewhere, new DutyRow(1, 1, "Sastasha", 0, 15, 2, "Dungeons", 1, 0, "Sastasha") { Contents = [1] }, Language.French));
    }
}

using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F51")]
public sealed class F51Tests
{
    [Fact]
    [Trait("Spec", "R-550")]
    public void Relics_by_expansion_name_their_series()
        => Assert.Equal(["x1 (1 / 6)", "Relic 11 (Anima Weapons)", "Relic 12 (Anima Weapons)"],
            F47Data.Lines(new HashSet<uint> { 11 }, grouping: Groupings.Expansion, expansionOf: _ => 1).Select(r => r.Name));

    [Property]
    [Trait("Spec", "R-550")]
    public bool Every_grouping_keeps_every_relic_line(bool first, bool second)
    {
        var owned = new HashSet<uint>();
        if (first)
        {
            owned.Add(11);
        }

        if (second)
        {
            owned.UnionWith([12, 22, 32]);
        }

        return Groupings.For([], true).All(g => F47Data.Lines(owned, grouping: g, expansionOf: id => id % 10 == 1 ? 2 : null)
            .Where(r => r.Expandable).Select(r => r.Id).Order().SequenceEqual([11u, 12u]));
    }

    [Theory]
    [InlineData(CollectibleKind.Dungeon)]
    [InlineData(CollectibleKind.Trial)]
    [InlineData(CollectibleKind.Raid)]
    [Trait("Spec", "R-552")]
    public void An_unlocked_duty_opens_in_the_duty_finder(CollectibleKind kind)
    {
        Assert.Equal([ItemAction.OpenDuty], ItemMenus.KindActions(kind, RowStatus.Available));
        Assert.Equal([ItemAction.OpenDuty], ItemMenus.KindActions(kind, RowStatus.Owned));
    }
}

[Trait("Feature", "F51")]
[Trait("Category", "Adversarial")]
public sealed class F51AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-550")]
    public void Expansions_are_in_order_and_the_unknown_one_is_last()
    {
        Assert.Equal(["x0 (0 / 3)", "x4 (0 / 3)"], Headers(id => id % 10 == 1 ? 4 : 0));
        Assert.Equal(["x4 (0 / 3)", "? (0 / 3)"], Headers(id => id % 10 == 1 ? null : 4));

        static IEnumerable<string> Headers(Func<uint, int?> of)
            => F47Data.Lines(new HashSet<uint>(), grouping: Groupings.Expansion, expansionOf: of).Where(r => r.IsHeader).Select(r => r.Name);
    }

    [Fact]
    [Trait("Spec", "R-550")]
    public void Without_expansion_data_nothing_is_lost()
        => Assert.Equal(["? (0 / 6)", "Relic 11 (Anima Weapons)", "Relic 12 (Anima Weapons)"],
            F47Data.Lines(new HashSet<uint>(), grouping: Groupings.Expansion).Select(r => r.Name));

    [Fact]
    [Trait("Spec", "R-550")]
    public void The_count_ignores_the_state_filter()
        => Assert.Equal(["x1 (1 / 6)", "Relic 11 (Anima Weapons)"],
            F47Data.Lines(new HashSet<uint> { 11 }, grouping: Groupings.Expansion, state: OwnershipFilter.Available, expansionOf: _ => 1).Select(r => r.Name));

    [Theory]
    [InlineData(RowStatus.Missing)]
    [InlineData(RowStatus.Unknown)]
    [Trait("Spec", "R-552")]
    public void A_locked_or_unknown_duty_offers_nothing(RowStatus status)
        => Assert.All(new[] { CollectibleKind.Dungeon, CollectibleKind.Trial, CollectibleKind.Raid }, k => Assert.Empty(ItemMenus.KindActions(k, status)));

    [Fact]
    [Trait("Spec", "R-552")]
    public void Only_duties_open_in_the_duty_finder()
        => Assert.All(Enum.GetValues<CollectibleKind>().Where(k => !Duties.IsDuty(k)),
            k => Assert.All(Enum.GetValues<RowStatus>(), s => Assert.DoesNotContain(ItemAction.OpenDuty, ItemMenus.KindActions(k, s))));

    [Fact]
    [Trait("Spec", "R-552")]
    public void The_menu_shows_without_item()
        => Assert.Equal([ItemAction.OpenDuty], ItemMenus.Entries(0, new ItemFacts(true, true), false, kindActions: [ItemAction.OpenDuty]));
}

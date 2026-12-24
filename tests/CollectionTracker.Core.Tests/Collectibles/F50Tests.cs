using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

internal static class F50Data
{
    public static DutyRow Trial(uint id, string? ui, string? english = null) => F45Data.Duty(id, 4, ui) with { EnglishName = english };

    public static string[] States(CollectibleKind kind, bool restorable = false, bool relics = false)
        => [.. StateFilters.For(kind, restorable, relics).Select(f => Loc.Get(Language.French, StateFilters.Label(f, kind, relics)))];

    public static string[] Names(IEnumerable<ItemRow> rows) => [.. rows.Where(r => r.Expandable).Select(r => r.Name)];
}

[Trait("Feature", "F50")]
public sealed class F50Tests
{
    [Fact]
    [Trait("Spec", "R-540")]
    public void Trials_have_their_categories()
    {
        DutyRow[] rows =
        [
            F50Data.Trial(1, "Trials (Endwalker)"), F50Data.Trial(2, "High-end Trials (Endwalker)", "the Minstrel's Ballad: Endsinger's Aria"),
            F50Data.Trial(3, "High-end Trials (Dawntrail)", "Shinryu's Domain (Unreal)"), F45Data.Duty(4, 28, ""),
        ];
        var c = Duties.Build(CollectibleKind.Trial, rows, Language.French);
        Assert.Equal([Duties.NormalTrial, Duties.ExtremeTrial, Duties.UnrealTrial, Duties.UltimateRaid], F44Data.View(CollectibleKind.Trial, c.Rows, c.Sources, null).Entries.Select(e => e.Sources.Single().Category));
        Assert.Equal(21, (int)CollectibleKind.Trial);
    }

    [Theory]
    [InlineData(CollectibleKind.Dungeon)]
    [InlineData(CollectibleKind.Trial)]
    [InlineData(CollectibleKind.Raid)]
    [Trait("Spec", "R-541")]
    public void Duties_are_locked_unlocked_or_done(CollectibleKind kind)
    {
        Assert.Equal(["Tous", "Verrouillé", "Débloqué", "Fait"], F50Data.States(kind));
        Assert.Equal(["Verrouillé", "Débloqué", "Fait"], new[] { RowStatus.Missing, RowStatus.Available, RowStatus.Owned }.Select(s => Loc.Get(Language.French, DisplayRows.StatusLabel(kind, s)!.Value)));
    }

    [Fact]
    [Trait("Spec", "R-542")]
    public void Relics_offer_their_three_states()
        => Assert.Equal(["Tous", "Manquant", "En cours", "Terminé"], F50Data.States(CollectibleKind.Weapon, relics: true));

    [Fact]
    [Trait("Spec", "R-542")]
    public void A_relic_under_way_is_not_finished()
    {
        var owned = new HashSet<uint> { 11, 12, 22, 32 };
        Assert.Equal(["Relic 32"], F50Data.Names(F47Data.Lines(owned, state: OwnershipFilter.Owned)));
        Assert.Equal(["Relic 11"], F50Data.Names(F47Data.Lines(owned, state: OwnershipFilter.Available)));
        Assert.Empty(F47Data.Lines(owned, state: OwnershipFilter.Missing));
    }

    [Property]
    [Trait("Spec", "I-540")]
    public bool States_share_the_relic_lines(bool[] flags)
    {
        uint[] ids = [11, 12, 21, 22, 31, 32];
        var owned = ids.Where((_, i) => i < (flags?.Length ?? 0) && flags![i]).ToHashSet();
        var each = StateFilters.For(CollectibleKind.Weapon, false, true).Skip(1).SelectMany(f => F50Data.Names(F47Data.Lines(owned, state: f)));
        return each.Order(StringComparer.Ordinal).SequenceEqual(F50Data.Names(F47Data.Lines(owned)).Order(StringComparer.Ordinal));
    }

    [Property]
    [Trait("Spec", "I-540")]
    public bool States_share_the_duties(byte[] done, byte[] unlocked)
    {
        var c = Duties.Build(CollectibleKind.Raid, Enumerable.Range(1, 9).Select(i => F45Data.Duty((uint)i, 5)), Language.French);
        var view = F44Data.View(CollectibleKind.Raid, c.Rows, c.Sources, (done ?? []).Select(b => (uint)b % 10).ToHashSet(), (unlocked ?? []).Select(b => (uint)b % 10).ToHashSet());
        var each = StateFilters.For(CollectibleKind.Raid, false, false).Skip(1)
            .SelectMany(f => CollectibleQueryEngine.Apply(view.Entries, new CollectibleQuery(Ownership: f), true).Select(e => e.Item.Id)).ToList();
        return each.Count == 9 && each.Distinct().Count() == 9;
    }
}

[Trait("Feature", "F50")]
[Trait("Category", "Adversarial")]
public sealed class F50AdversarialTests
{
    [Fact]
    [Trait("Spec", "R-540")]
    public void Special_events_are_dropped_but_not_an_unreal_without_category()
        => Assert.Equal([3u], Duties.Build(CollectibleKind.Trial,
            [F50Data.Trial(1, "", "Special Event I"), F50Data.Trial(2, null), F50Data.Trial(3, "", "X (UNREAL)")], Language.French).Rows.Select(r => r.Id));

    [Fact]
    [Trait("Spec", "R-540")]
    public void Unreal_wins_over_high_end_and_only_for_trials()
    {
        Assert.Equal(Duties.UnrealTrial, Duties.Category(4, "High-end Trials (Dawntrail)", "A (Unreal)"));
        Assert.Equal(Duties.NormalRaid, Duties.Category(5, "Raids (Dawntrail)", "A (Unreal)"));
    }

    [Fact]
    [Trait("Spec", "R-543")]
    public void A_saved_state_no_longer_offered_means_all()
    {
        Assert.Equal(OwnershipFilter.All, StateFilters.Normalize(OwnershipFilter.Missing, StateFilters.For(CollectibleKind.Raid, false, false)));
        Assert.Equal(OwnershipFilter.All, StateFilters.Normalize(OwnershipFilter.Available, StateFilters.For(CollectibleKind.Weapon, false, false)));
        Assert.Equal(OwnershipFilter.All, StateFilters.Normalize((OwnershipFilter)99, StateFilters.For(CollectibleKind.Mount, false, false)));
        Assert.Equal(OwnershipFilter.Owned, StateFilters.Normalize(OwnershipFilter.Owned, StateFilters.For(CollectibleKind.Raid, false, false)));
    }

    [Fact]
    [Trait("Spec", "R-542")]
    public void Without_character_the_relic_state_has_no_effect()
        => Assert.Equal(2, F50Data.Names(F47Data.Lines(null, state: OwnershipFilter.Owned)).Length);

    [Fact]
    [Trait("Spec", "R-542")]
    public void An_unfolded_relic_under_way_shows_every_stage()
        => Assert.Equal(1, F47Data.Lines(new HashSet<uint> { 11 }, state: OwnershipFilter.Available).Count(r => !r.IsHeader));

    [Fact]
    [Trait("Spec", "R-542")]
    public void The_state_filter_works_with_the_state_grouping()
        => Assert.Equal(["En cours (1)", "Relic 11 (Anima Weapons)"], F47Data.Lines(new HashSet<uint> { 11 }, grouping: Groupings.State, state: OwnershipFilter.Available).Select(r => r.Name));

    [Fact]
    [Trait("Spec", "R-541")]
    public void Other_lists_keep_their_filters()
    {
        Assert.Equal(["Tous", "Faits", "À faire"], F50Data.States(CollectibleKind.Leve));
        Assert.Equal([OwnershipFilter.All, OwnershipFilter.Owned, OwnershipFilter.Missing], StateFilters.For(CollectibleKind.Weapon, false, false));
        Assert.Contains(OwnershipFilter.Restorable, StateFilters.For(CollectibleKind.Orchestrion, true, false));
        Assert.DoesNotContain(OwnershipFilter.Restorable, StateFilters.For(CollectibleKind.Mount, false, false));
    }
}

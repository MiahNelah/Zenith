using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Outfits;
using Zenith.Core.Overview;
using Zenith.Core.Sources;
using FsCheck.Xunit;
using static Zenith.Core.Tests.Outfits.OwnershipTestData;

namespace Zenith.Core.Tests.Overview;

[Trait("Feature", "F110")]
public sealed class F110Tests
{
    private const TrackingRule Every = (TrackingRule)255;

    private static readonly TrackingState Hero = new(new HashSet<uint> { 1, 19 }, 2, 1);

    private static Collectible C(uint id) => new(CollectibleKind.Quest, id, $"q{id}", 0, (int)id, 0, [id]);

    private static CollectibleView View(Func<uint, bool>? owned, Func<uint, TrackingRule>? rules) => CollectibleViewBuilder.Build([C(1), C(2), C(3), C(4)], owned, SourceMetadata.Empty, rulesOf: rules);

    [Theory]
    [Trait("Spec", "R-1122")]
    [InlineData(1, TrackingRule.White)]
    [InlineData(2, TrackingRule.Green)]
    [InlineData(3, TrackingRule.Blue)]
    [InlineData(4, TrackingRule.Purple)]
    [InlineData(7, TrackingRule.Pink)]
    [InlineData(0, TrackingRule.None)]
    [InlineData(5, TrackingRule.None)]
    [InlineData(-1, TrackingRule.None)]
    public void The_colour(int rarity, TrackingRule expected) => Assert.Equal(expected, TrackingRules.Why(Every, new TrackedSubject(rarity, null, null), Hero));

    [Fact]
    [Trait("Spec", "R-1122")]
    public void The_class_and_the_expansion()
    {
        TrackingRule Of(uint[]? jobs, int? expansion) => TrackingRules.Why(Every, new TrackedSubject(0, jobs, expansion), Hero);
        Assert.Equal(TrackingRule.LockedClass, Of([5, 6], null));
        Assert.Equal(TrackingRule.None, Of([5, 19], 1));
        Assert.Equal(TrackingRule.OpenExpansion, Of([], 2));
        Assert.Equal(TrackingRule.OpenExpansion | TrackingRule.NewExpansion, Of(null, 3));
    }

    [Fact]
    [Trait("Spec", "R-1124")]
    [Trait("Category", "Adversarial")]
    public void What_is_not_known_is_followed()
    {
        var subject = new TrackedSubject(1, [5], 9);
        Assert.Equal(TrackingRule.None, TrackingRules.Why(Every, subject, null));
        Assert.Equal(TrackingRule.White, TrackingRules.Why(Every, subject, new TrackingState(null, null, null)));
        Assert.Equal(TrackingRule.White, TrackingRules.Why(Every, subject, new TrackingState(new HashSet<uint>(), null, null)));
        Assert.Equal(TrackingRule.None, TrackingRules.Why(TrackingRule.None, subject, Hero));
    }

    [Fact]
    [Trait("Spec", "R-1121")]
    public void Listed_but_not_counted()
    {
        var view = View(id => id is 1 or 2, id => id is 2 or 3 ? TrackingRule.White | TrackingRule.Pink : TrackingRule.None);
        Assert.Equal((1, 2, 0), (view.Owned, view.Total, view.Excluded));
        var rows = DisplayRows.Items(view, CollectibleQuery.Neutral, s => s.Label, Language.French);
        Assert.Equal([RowStatus.Owned, RowStatus.Unknown, RowStatus.Unknown, RowStatus.Missing], rows.Select(r => r.Status));
        Assert.Equal("Non suivi", rows[1].StatusText);
        Assert.True(view.Entries[1].Owned); // R-1126
        var footer = DisplayRows.Footer(null, view.Effects, Language.French);
        Assert.Equal(("2 non suivis", "Listés mais non suivis :\n• Équipement blanc : 2\n• Équipement rose : 2"), (footer.Excluded, footer.Tooltip));
    }

    [Theory]
    [Trait("Spec", "R-1121")]
    [Trait("Category", "Adversarial")]
    [InlineData(OwnershipFilter.Owned)]
    [InlineData(OwnershipFilter.Missing)]
    [InlineData(OwnershipFilter.Available)]
    [InlineData(OwnershipFilter.Locked)]
    public void In_no_filter_of_state(OwnershipFilter filter)
        => Assert.Empty(CollectibleQueryEngine.Apply(View(id => id > 2, _ => TrackingRule.Green).Entries, CollectibleQuery.Neutral with { Ownership = filter }, true));

    [Fact]
    [Trait("Spec", "R-1121")]
    [Trait("Category", "Adversarial")]
    public void A_group_counts_what_is_followed()
    {
        static ItemRow Row(uint id, RowStatus status, bool untracked = false) => new(id, 0, $"q{id}", status, string.Empty, string.Empty) { Untracked = untracked };
        var header = new ItemRow(0, 0, "G (3)", RowStatus.Unknown, string.Empty, string.Empty) { IsHeader = true };
        Assert.Equal(RowStatus.Owned, GroupFolds.State([Row(1, RowStatus.Owned), Row(2, RowStatus.Unknown, true)], null));
        Assert.Equal(RowStatus.Unknown, GroupFolds.State([Row(2, RowStatus.Unknown, true)], null));
        Assert.EndsWith("(1 / 2)", GroupFolds.Apply([header, Row(1, RowStatus.Owned), Row(2, RowStatus.Missing), Row(3, RowStatus.Unknown, true)], new HashSet<string>(), false, true)[0].Name, StringComparison.Ordinal);
        Assert.EndsWith("(1)", GroupFolds.Apply([header, Row(3, RowStatus.Unknown, true)], new HashSet<string>(), false, true)[0].Name, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Spec", "R-2321")]
    public void The_box_of_a_colour_says_what_it_does()
    {
        Assert.All(TrackingRules.OfGear, r => Assert.StartsWith("Ne pas suivre ", Loc.Get(Language.French, TrackingRules.Setting(r)), StringComparison.Ordinal));
        Assert.All(TrackingRules.OfAll, r => Assert.NotEqual(TrackingRules.Label(r), TrackingRules.Setting(r))); // R-2400
        Assert.Equal(8, TrackingRules.All.Select(TrackingRules.Setting).Distinct().Count());
    }

    [Fact]
    [Trait("Spec", "R-2320")]
    public void The_colours_can_spare_the_outfits_and_nothing_else_does()
    {
        TrackedSubject white = new(1, null, null), locked = new(1, [40], null);
        Assert.Equal(Every, TrackingRules.Sparing(Every, false));
        var spared = TrackingRules.Sparing(Every, true);
        Assert.Equal(TrackingRules.OfAll, TrackingRules.All.Where(r => spared.HasFlag(r)));
        Assert.Equal(TrackingRule.None, TrackingRules.OfOutfit(spared, 0, [white, white], Hero));
        Assert.Equal(TrackingRule.LockedClass, TrackingRules.OfOutfit(spared, 0, [locked], Hero));
        Assert.Equal(TrackingRule.None, TrackingRules.Why(spared, white, Hero));
    }

    [Fact]
    [Trait("Spec", "R-1123")]
    public void An_outfit_with_one_followed_piece_is_followed()
    {
        TrackedSubject white = new(1, null, null), green = new(2, null, null);
        Assert.Equal(TrackingRule.None, TrackingRules.OfOutfit(TrackingRule.White, 0, [white, green], Hero));
        Assert.Equal(TrackingRule.White, TrackingRules.OfOutfit(TrackingRule.White, 0, [white, white], Hero));
        Assert.Equal(TrackingRule.NewExpansion, TrackingRules.OfOutfit(TrackingRules.FirstDefault, 3, [white, green], Hero));
        Assert.Equal(TrackingRule.None, TrackingRules.OfOutfit(Every, null, [], Hero));
    }

    [Fact]
    [Trait("Spec", "R-1121")]
    [Trait("Category", "Adversarial")]
    public void An_outfit_that_is_not_followed_counts_nowhere()
    {
        var sets = new[] { Set(10, P(1, EquipSlot.Body)), Set(20, P(2, EquipSlot.Body)) };
        var view = CollectionViewBuilder.Build(sets, new OwnershipResolver(sets), OwnershipSnapshot.Empty, ProgressOptions.Default, SourceMetadata.Empty, null, s => s.SetId == 10 ? TrackingRule.White : TrackingRule.None);
        Assert.Equal(1, view.Summary.Sets);
        var rows = OutfitRows.Sets(view, new SetQuery("", null, GenderFilter.Any, null, null, SetSortOrder.State, false), null, _ => 0, new SetRowOptions());
        Assert.Equal([(20u, true), (10u, false)], rows.Select(r => (r.SetId, r.Followed)));
        Assert.Equal([20u], SetQueryEngine.Apply(view.Entries, new SetQuery("", Enum.GetValues<CompletionState>().ToHashSet(), GenderFilter.Any, null, null, SetSortOrder.Name, false), null).Select(e => e.Set.SetId));
    }

    [Fact]
    [Trait("Spec", "R-1122")]
    public void How_far_the_story_is()
    {
        static (int?, int?) At(int current) => TrackingRules.Story(new EpicView([new(0, "2.0", 1, 1), new(0, "2.1", 1, 1), new(1, "3.0", 0, 1), new(2, "4.0", 0, 1)], current));
        Assert.Equal((null, null), TrackingRules.Story(null));
        Assert.Equal((null, null), TrackingRules.Story(new EpicView([], 0)));
        Assert.Equal((0, -1), At(1));
        Assert.Equal((1, 0), At(2));
        Assert.Equal((2, 2), At(4));
    }

    [Property]
    [Trait("Spec", "R-1121")]
    [Trait("Category", "Adversarial")]
    public bool Never_more_than_the_active_rules(byte active, byte rarity, byte job, sbyte expansion)
    {
        var why = TrackingRules.Why((TrackingRule)active, new TrackedSubject(rarity, [job], expansion), Hero);
        return (why & ~(TrackingRule)active) == 0;
    }

    [Theory]
    [Trait("Spec", "R-1127")]
    [Trait("Category", "Adversarial")]
    [InlineData(RowStatus.Missing, RowStatus.Unknown, RowStatus.Missing, RowStatus.Owned)]
    [InlineData(RowStatus.Owned, RowStatus.Unknown, RowStatus.Owned)]
    [InlineData(RowStatus.Unknown, RowStatus.Unknown)]
    public void A_precursor_goes_by_what_is_followed(RowStatus expected, params RowStatus[] made)
        => Assert.Equal(expected, CraftRecipes.StateOf(made.Select(s => new QuestState(s, "", new WishLink("x", 0, "x"))))!.Status);

    [Fact]
    [Trait("Spec", "R-1120")]
    [Trait("Spec", "R-2290")]
    [Trait("Category", "Adversarial")]
    public void Eight_rules_each_with_its_name()
    {
        Assert.Equal(8, TrackingRules.All.Count);
        Assert.Equal(8, TrackingRules.All.Select(TrackingRules.Label).Distinct().Count());
        Assert.Equal(TrackingRules.All.Except([TrackingRule.OpenExpansion]), TrackingRules.All.Where(r => TrackingRules.Default.HasFlag(r)));
        Assert.All(TrackingRules.All, r => Assert.StartsWith("Ne pas suivre ", Loc.Get(Language.French, TrackingRules.Setting(r)), StringComparison.Ordinal)); // R-2400
    }
}

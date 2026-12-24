using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;
using FsCheck.Xunit;
using static CollectionTracker.Core.Tests.Outfits.OwnershipTestData;

namespace CollectionTracker.Core.Tests.Overview;

[Trait("Feature", "F109")]
public sealed class F109Tests
{
    private static readonly ContentExclusion All = new(true, true, true) { OppositeGender = true, GameMaster = true, Character = Gender.Male };

    private static SetSource S(string category) => new(category, string.Empty);

    private static Collectible C(uint id) => new(CollectibleKind.Weapon, id, $"w{id}", 0, (int)id, 0, [id]);

    [Fact]
    [Trait("Spec", "R-1111")]
    public void What_an_item_is_counts_as_much_as_its_line()
    {
        Assert.Equal(GlobalFilter.Premium, All.Why([S("combat")], new ItemNature([S("Premium")])));
        Assert.Equal(GlobalFilter.GameMaster, All.Why([S("combat")], new ItemNature([], GameMaster: true)));
        Assert.Equal(GlobalFilter.OppositeGender, All.Why([], new ItemNature([], Restriction: GenderRestriction.FemaleOnly)));
        Assert.Equal(GlobalFilter.Legacy | GlobalFilter.Events, All.Why([S("Legacy"), S("Event")]));
    }

    [Theory]
    [Trait("Spec", "R-1111")]
    [Trait("Category", "Adversarial")]
    [InlineData("Premium", "Quest")]
    [InlineData("Quest", "Legacy")]
    [InlineData("combat", "combat")]
    public void Another_way_keeps_it(string one, string other)
    {
        Assert.Equal(GlobalFilter.None, All.Why([S(one), S(other)]));
        Assert.Equal(GlobalFilter.None, All.Why([S("combat")], new ItemNature([S(one), S(other)])));
    }

    [Fact]
    [Trait("Spec", "R-1112")]
    [Trait("Category", "Adversarial")]
    public void Without_character_no_gender_is_the_opposite_one()
    {
        var nature = new ItemNature([], Restriction: GenderRestriction.FemaleOnly);
        Assert.Equal(GlobalFilter.None, (All with { Character = null }).Why([], nature));
        Assert.Equal(GlobalFilter.None, (All with { Character = Gender.Female }).Why([], nature));
        Assert.Equal(GlobalFilter.None, All.Why([], new ItemNature([])));
    }

    [Property]
    [Trait("Spec", "R-1110")]
    [Trait("Category", "Adversarial")]
    public bool A_filter_that_is_off_excludes_nothing(bool premium, bool events, bool legacy, bool gender, bool master)
    {
        var exclusion = new ContentExclusion(premium, events, legacy) { OppositeGender = gender, GameMaster = master, Character = Gender.Male };
        GlobalFilter Of(string category) => exclusion.Why([S(category)], new ItemNature([], true, GenderRestriction.FemaleOnly));
        return Of("Premium").HasFlag(GlobalFilter.Premium) == premium && Of("Event").HasFlag(GlobalFilter.Events) == events && Of("Legacy").HasFlag(GlobalFilter.Legacy) == legacy
               && Of("Quest").HasFlag(GlobalFilter.OppositeGender) == gender && Of("Quest").HasFlag(GlobalFilter.GameMaster) == master;
    }

    [Fact]
    [Trait("Spec", "R-1114")]
    public void The_tooltip_tells_each_filter()
    {
        var nature = new Dictionary<uint, ItemNature> { [1] = new([], true, GenderRestriction.FemaleOnly), [2] = new([], true) };
        var view = CollectibleViewBuilder.Build([C(1), C(2), C(3)], _ => true, SourceMetadata.Empty, exclusion: All, natureOf: nature.GetValueOrDefault);
        Assert.Equal((2, 1, 1), (view.Excluded, view.Total, view.Owned));
        var footer = DisplayRows.Footer(null, view.Effects, Language.French);
        Assert.Equal("2 exclus par les paramètres généraux", footer.Excluded);
        Assert.Equal("Exclus par les filtres globaux :\n• Genre opposé : 1\n• Réservé aux GM : 2", footer.Tooltip);
        Assert.Equal((1, 1), (CollectibleViewBuilder.Restrict(view, id => id > 1).Excluded, CollectibleViewBuilder.Restrict(view, id => id > 1).Effects.Excluded));
    }

    [Fact]
    [Trait("Spec", "R-1114")]
    [Trait("Category", "Adversarial")]
    public void Nothing_to_tell_has_no_tooltip() => Assert.Equal(string.Empty, DisplayRows.Footer(null, GlobalEffects.None, Language.German).Tooltip);

    [Fact]
    [Trait("Spec", "R-1112")]
    [Trait("Category", "Adversarial")]
    public void A_set_of_the_other_gender_is_excluded_but_not_a_mixed_one()
    {
        var sets = new[] { Set(10, P(1, EquipSlot.Body, GenderRestriction.FemaleOnly)), Set(20, P(2, EquipSlot.Body, GenderRestriction.FemaleOnly), P(3, EquipSlot.Head)) };
        var options = new ProgressOptions(ArmoirePolicy.CountAsAcquired, OppositeGenderPolicy.Exclude, Gender.Male);
        var view = CollectionViewBuilder.Build(sets, new OwnershipResolver(sets), OwnershipSnapshot.Empty, options, SourceMetadata.Empty, All);
        Assert.Equal([10u], view.Entries.Where(e => e.Excluded).Select(e => e.Set.SetId));
        Assert.Equal((GlobalFilter.OppositeGender, 1), Assert.Single(view.Effects.Filters));
    }
}

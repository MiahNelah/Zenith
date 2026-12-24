using CollectionTracker.Core.Outfits;
using static CollectionTracker.Core.Tests.Outfits.OwnershipTestData;

namespace CollectionTracker.Core.Tests.Outfits;

[Trait("Feature", "F6")]
public sealed class GenderRulesTests
{
    [Theory]
    [Trait("Spec", "R-50")]
    [InlineData(GenderRestriction.FemaleOnly, Gender.Male, true)]
    [InlineData(GenderRestriction.MaleOnly, Gender.Female, true)]
    [InlineData(GenderRestriction.MaleOnly, Gender.Male, false)]
    [InlineData(GenderRestriction.Unisex, Gender.Male, false)]
    [InlineData(GenderRestriction.Unisex, Gender.Female, false)]
    public void Opposite_gender_detection(GenderRestriction restriction, Gender character, bool expected)
        => Assert.Equal(expected, GenderRules.IsOppositeGender(restriction, character));

    [Theory]
    [Trait("Spec", "R-53")]
    [InlineData(new[] { GenderRestriction.Unisex, GenderRestriction.Unisex }, SetGender.Unisex)]
    [InlineData(new[] { GenderRestriction.MaleOnly, GenderRestriction.Unisex }, SetGender.Male)]
    [InlineData(new[] { GenderRestriction.FemaleOnly, GenderRestriction.FemaleOnly }, SetGender.Female)]
    [InlineData(new[] { GenderRestriction.FemaleOnly, GenderRestriction.MaleOnly }, SetGender.Mixed)]
    public void Set_classification(GenderRestriction[] restrictions, SetGender expected)
    {
        var set = Set(1, restrictions.Select((r, i) => P((uint)(i + 10), (EquipSlot)i, r)).ToArray());
        Assert.Equal(expected, GenderRules.Classify(set));
    }

    [Theory]
    [Trait("Spec", "R-54")]
    [InlineData(SetGender.Female, GenderFilter.Wearable, Gender.Female, true)]
    [InlineData(SetGender.Male, GenderFilter.Wearable, Gender.Female, false)]
    [InlineData(SetGender.Unisex, GenderFilter.Wearable, Gender.Female, true)]
    [InlineData(SetGender.Mixed, GenderFilter.Wearable, Gender.Male, true)]
    [InlineData(SetGender.Male, GenderFilter.OppositeOnly, Gender.Female, true)]
    [InlineData(SetGender.Male, GenderFilter.Any, Gender.Female, true)]
    public void Set_filter(SetGender setGender, GenderFilter filter, Gender character, bool expected)
        => Assert.Equal(expected, GenderRules.Matches(setGender, filter, character));

    [Fact]
    [Trait("Spec", "R-51")]
    public void Exclude_policy_marks_opposite_pieces()
    {
        var set = Set(1, P(10, EquipSlot.Head, GenderRestriction.FemaleOnly), P(11, EquipSlot.Body, GenderRestriction.MaleOnly), P(12, EquipSlot.Feet));
        var p = ProgressHelpers.Progress(set, OwnershipSnapshot.Empty, new ProgressOptions(OppositeGender: OppositeGenderPolicy.Exclude, Character: Gender.Male));

        Assert.Equal(new[] { PieceCounting.ExcludedGender, PieceCounting.Counted, PieceCounting.Counted }, p.Pieces.Select(x => x.Counting));
        Assert.Equal(2, p.Total);
    }
}

[Trait("Feature", "F6")]
[Trait("Category", "Adversarial")]
public sealed class GenderRulesAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-52")]
    public void Unknown_character_excludes_nothing()
    {
        var set = Set(1, P(10, EquipSlot.Head, GenderRestriction.FemaleOnly), P(11, EquipSlot.Body, GenderRestriction.MaleOnly));
        var p = ProgressHelpers.Progress(set, OwnershipSnapshot.Empty, new ProgressOptions(OppositeGender: OppositeGenderPolicy.Exclude, Character: null));

        Assert.All(p.Pieces, x => Assert.Equal(PieceCounting.Counted, x.Counting));
        Assert.False(GenderRules.IsOppositeGender(GenderRestriction.FemaleOnly, null));
    }

    [Theory]
    [Trait("Spec", "R-54")]
    [InlineData(GenderFilter.Wearable)]
    [InlineData(GenderFilter.OppositeOnly)]
    public void Unknown_character_makes_set_filters_neutral(GenderFilter filter)
        => Assert.All(Enum.GetValues<SetGender>(), g => Assert.True(GenderRules.Matches(g, filter, null)));

    [Theory]
    [Trait("Spec", "R-54")]
    [InlineData(SetGender.Mixed)]
    [InlineData(SetGender.Unisex)]
    [InlineData(SetGender.Female)]
    public void Opposite_only_rejects_non_opposite_sets_for_a_female_character(SetGender setGender)
        => Assert.False(GenderRules.Matches(setGender, GenderFilter.OppositeOnly, Gender.Female));

    [Fact]
    [Trait("Spec", "R-50")]
    public void Include_policy_never_excludes_even_with_known_character()
    {
        var set = Set(1, P(10, EquipSlot.Head, GenderRestriction.FemaleOnly));
        var p = ProgressHelpers.Progress(set, OwnershipSnapshot.Empty, new ProgressOptions(Character: Gender.Male));

        Assert.Equal(PieceCounting.Counted, Assert.Single(p.Pieces).Counting);
    }

    [Fact]
    [Trait("Spec", "R-53")]
    public void Classification_ignores_unisex_pieces_even_when_majority()
    {
        var set = Set(1, P(10, EquipSlot.Head), P(11, EquipSlot.Body), P(12, EquipSlot.Hands), P(13, EquipSlot.Feet, GenderRestriction.FemaleOnly));
        Assert.Equal(SetGender.Female, GenderRules.Classify(set));
    }

    [Fact]
    public void Undefined_enum_values_do_not_count_as_opposite()
    {
        Assert.False(GenderRules.IsOppositeGender((GenderRestriction)99, Gender.Male));
        Assert.False(GenderRules.IsOppositeGender(GenderRestriction.FemaleOnly, (Gender)42));
    }

    [Fact]
    public void Empty_set_classifies_as_unisex_and_null_is_rejected()
    {
        Assert.Equal(SetGender.Unisex, GenderRules.Classify(Set(1)));
        Assert.Throws<ArgumentNullException>(() => GenderRules.Classify(null!));
    }
}

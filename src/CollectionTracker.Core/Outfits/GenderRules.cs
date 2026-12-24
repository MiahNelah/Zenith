namespace CollectionTracker.Core.Outfits;

public enum SetGender : byte
{
    Unisex,
    Male,
    Female,
    Mixed,
}

public enum GenderFilter : byte
{
    Any,
    Wearable,
    OppositeOnly,
}

/// <summary>Spec F6.</summary>
public static class GenderRules
{
    /// <summary>R-50. Undefined enum values are never considered opposite.</summary>
    public static bool IsForOther(IEnumerable<GenderRestriction> pieces, Gender? character)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        var all = pieces.ToList();
        return all.Count > 0 && all.TrueForAll(p => IsOppositeGender(p, character)); // R-1425
    }


    public static bool IsOppositeGender(GenderRestriction restriction, Gender? character) => (restriction, character) switch
    {
        (GenderRestriction.MaleOnly, Gender.Female) => true,
        (GenderRestriction.FemaleOnly, Gender.Male) => true,
        _ => false,
    };

    /// <summary>R-53.</summary>
    public static SetGender Classify(OutfitSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        var male = set.Pieces.Any(p => p.Restriction == GenderRestriction.MaleOnly);
        var female = set.Pieces.Any(p => p.Restriction == GenderRestriction.FemaleOnly);
        return (male, female) switch
        {
            (true, true) => SetGender.Mixed,
            (true, false) => SetGender.Male,
            (false, true) => SetGender.Female,
            _ => SetGender.Unisex,
        };
    }

    /// <summary>R-54.</summary>
    public static bool Matches(SetGender setGender, GenderFilter filter, Gender? character)
    {
        if (character is not { } g || filter == GenderFilter.Any)
        {
            return true;
        }

        var own = g == Gender.Male ? SetGender.Male : SetGender.Female;
        var opposite = g == Gender.Male ? SetGender.Female : SetGender.Male;
        return filter switch
        {
            GenderFilter.Wearable => setGender is SetGender.Unisex or SetGender.Mixed || setGender == own,
            GenderFilter.OppositeOnly => setGender == opposite,
            _ => true,
        };
    }
}

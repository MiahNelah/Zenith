using CollectionTracker.Core.Outfits;

namespace CollectionTracker.Core.Sources;

/// <summary>R-1110: the global filters, in the order of the settings.</summary>
[Flags]
public enum GlobalFilter
{
    None = 0,
    Legacy = 1,
    Premium = 1 << 1,
    Events = 1 << 2,
    OppositeGender = 1 << 3,
    GameMaster = 1 << 4,

    /// <summary>R-1162.</summary>
    PastEvents = 1 << 5,
}

/// <summary>R-1111 to R-1113: what is known of an item besides the sources of its line. <see cref="Ways"/>: where it comes from, empty when unknown.</summary>
public sealed record ItemNature(IReadOnlyList<SetSource> Ways, bool GameMaster = false, GenderRestriction Restriction = GenderRestriction.Unisex);

/// <summary>Spec F24, F109: content left out of the lists and of every count.</summary>
public sealed record ContentExclusion(bool Premium, bool Events, bool Legacy = false)
{
    public static ContentExclusion None { get; } = new(false, false);

    public bool OppositeGender { get; init; }

    public bool GameMaster { get; init; }

    /// <summary>R-1162: the events that ended before this day, null to leave them; those of <see cref="Events"/> are told there.</summary>
    public DateOnly? PastEvents { get; init; }

    /// <summary>R-1112: null without character.</summary>
    public Gender? Character { get; init; }

    /// <summary>R-231.</summary>
    public bool Excludes(IReadOnlyList<SetSource> sources) => Why(sources) != GlobalFilter.None;

    /// <summary>R-1114: every filter that leaves an item out.</summary>
    public GlobalFilter Why(IReadOnlyList<SetSource> sources, ItemNature? nature = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var why = Of(sources);
        if (nature is not null)
        {
            why |= Of(nature.Ways)
                | (GameMaster && nature.GameMaster ? GlobalFilter.GameMaster : GlobalFilter.None)
                | (OppositeGender && GenderRules.IsOppositeGender(nature.Restriction, Character) ? GlobalFilter.OppositeGender : GlobalFilter.None);
        }

        return why;
    }

    /// <summary>R-231: nothing unless all of them are excluded.</summary>
    private GlobalFilter Of(IReadOnlyList<SetSource> sources)
    {
        var why = GlobalFilter.None;
        if (!Premium && !Events && !Legacy && PastEvents is null)
        {
            return why;
        }

        foreach (var source in sources)
        {
            var filter = Of(source.Category) is var known and not GlobalFilter.None ? known
                : SourceCategories.IsEvent(source) && source.LastDay < PastEvents ? GlobalFilter.PastEvents
                : GlobalFilter.None;
            if (filter == GlobalFilter.None)
            {
                return GlobalFilter.None;
            }

            why |= filter;
        }

        return why;
    }

    private GlobalFilter Of(string category)
        => Premium && SourceCategories.Comparer.Equals(category, SourceCategories.Premium) ? GlobalFilter.Premium
            : Events && SourceCategories.Comparer.Equals(category, SourceCategories.Event) ? GlobalFilter.Events
            : Legacy && SourceCategories.Comparer.Equals(category, SourceCategories.Legacy) ? GlobalFilter.Legacy
            : GlobalFilter.None;
}

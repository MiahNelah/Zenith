using CollectionTracker.Core.Outfits;

namespace CollectionTracker.Core.Overview;

/// <summary>Spec R-312: every state (<see cref="All"/>), one state, or a mix set elsewhere (neither: custom).</summary>
public sealed record StateChoice(bool All, CompletionState? State)
{
    public static StateChoice Every { get; } = new(true, null);

    public static StateChoice Custom { get; } = new(false, null);

    public static StateChoice Of(CompletionState state) => new(false, state);
}

/// <summary>Spec R-312.</summary>
public static class StateChoices
{
    public static StateChoice Of(IReadOnlyList<CompletionState> states, Func<CompletionState, bool> shows)
    {
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(shows);
        var shown = states.Where(shows).ToList();
        return shown.Count == states.Count ? StateChoice.Every
            : shown.Count == 1 ? StateChoice.Of(shown[0])
            : StateChoice.Custom;
    }

    /// <summary>"All", each state, then "custom" only while it is the current choice.</summary>
    public static IReadOnlyList<StateChoice> Options(IReadOnlyList<CompletionState> states, StateChoice current)
    {
        ArgumentNullException.ThrowIfNull(states);
        IReadOnlyList<StateChoice> options = [StateChoice.Every, .. states.Select(StateChoice.Of)];
        return current == StateChoice.Custom ? [.. options, StateChoice.Custom] : options;
    }

    /// <summary>Which states to show; null for "custom" (nothing changes).</summary>
    public static Func<CompletionState, bool>? Apply(IReadOnlyList<CompletionState> states, StateChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        return choice.All ? _ => true
            : choice.State is { } only ? s => s == only
            : null;
    }
}

/// <summary>Spec R-313: one line of the sources or general settings.</summary>
public enum FilterChoice : byte
{
    Any,
    Include,
    Exclude,
}

/// <summary>Spec R-310, R-313.</summary>
public static class FilterChoices
{
    /// <summary>R-313: excluded wins over included (F23).</summary>
    public static FilterChoice Of(CategoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Excluded ? FilterChoice.Exclude : row.Included ? FilterChoice.Include : FilterChoice.Any;
    }

    /// <summary>R-723: how many excluded sources differ from the default.</summary>
    public static int Changed(IReadOnlySet<string> excluded, IReadOnlySet<string> byDefault)
    {
        ArgumentNullException.ThrowIfNull(excluded);
        ArgumentNullException.ThrowIfNull(byDefault);
        return excluded.Count(s => !byDefault.Contains(s)) + byDefault.Count(s => !excluded.Contains(s));
    }

    /// <summary>R-310: whether a filter differs from its default.</summary>
    public static bool Active(bool allStates, ExpansionChoice expansion, int included, int excluded)
        => !allStates || expansion is not { All: true } || included > 0 || excluded > 0;
}

/// <summary>Spec R-342: the card levels shown; an empty set means every level.</summary>
public static class LevelChoices
{
    public static bool Shown(IReadOnlySet<byte> levels, byte level)
    {
        ArgumentNullException.ThrowIfNull(levels);
        return levels.Count == 0 || levels.Contains(level);
    }

    /// <summary>A new set; every level or none checked means all (empty). Unknown levels change nothing.</summary>
    public static IReadOnlySet<byte> Toggle(IReadOnlySet<byte> levels, byte level, bool on, IReadOnlyList<byte> all)
    {
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(all);
        var result = levels.Count == 0 ? all.ToHashSet() : levels.ToHashSet();
        if (all.Contains(level))
        {
            if (on)
            {
                result.Add(level);
            }
            else
            {
                result.Remove(level);
            }
        }

        return result.Count == 0 || all.All(result.Contains) ? new HashSet<byte>() : result;
    }
}

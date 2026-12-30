namespace Zenith.Core.Overview;

/// <summary>R-1910: what the first opening needs, made ahead, one step at each update of the game.</summary>
/// <param name="steps">How many there are.</param>
/// <param name="pause">ms after a character appears: what it owns is read first.</param>
public sealed class WarmUp(int steps, long pause)
{
    private ulong character;
    private long since;
    private int next = int.MaxValue;

    /// <returns>The step to make now, null for none.</returns>
    /// <param name="current">0 without a character.</param>
    public int? Next(ulong current, long now)
    {
        if (current != character)
        {
            (character, since, next) = (current, now, current == 0 ? int.MaxValue : 0);
        }

        return next < steps && now - since >= pause ? next++ : null;
    }

    /// <summary>R-2382: every step was made for this character.</summary>
    public bool Ready(ulong current) => current != 0 && current == character && next >= steps;
}

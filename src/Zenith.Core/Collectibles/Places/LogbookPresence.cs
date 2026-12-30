namespace Zenith.Core.Collectibles;

/// <summary>Spec F234: whether the logbook may be there. In a duty where it is not wanted, it stays when the player asks for it, until they leave.</summary>
public sealed class LogbookPresence
{
    private bool asked;

    /// <summary>The player opened it, or closed it.</summary>
    public void Ask(bool open) => asked = open;

    /// <param name="wanted">R-2230: the logbook is used at all.</param>
    /// <param name="inDuties">R-2231: in the duties too.</param>
    /// <param name="duty">The character is in one.</param>
    public bool Allowed(bool wanted, bool inDuties, bool duty)
    {
        asked &= duty;
        return wanted && (inDuties || !duty || asked);
    }
}

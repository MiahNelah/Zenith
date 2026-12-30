namespace Zenith.Core.Ownership;

/// <summary>
/// R-2410: the items that the character has just received. What is obtained is first carried: an item that is only seen
/// in a storage (armoire, dresser, saddlebag, retainer) was already there, and one taken out of it is not new.
/// </summary>
/// <param name="contents">What an item holds that never is carried: the pieces of a whole outfit.</param>
public sealed class Arrivals(Func<uint, IEnumerable<uint>> contents)
{
    private readonly HashSet<uint> all = [];
    private ulong character;
    private HashSet<uint>? known; // everything seen, even gone since

    /// <summary>Since the last observation.</summary>
    public IReadOnlySet<uint> Latest { get; private set; } = new HashSet<uint>();

    /// <summary>Since the first observation of this character.</summary>
    public IReadOnlySet<uint> All => all;

    /// <param name="read">Whether the game gives what is carried: nothing starts before.</param>
    /// <param name="held">Everything owned, anywhere.</param>
    /// <returns>Whether what is known has started.</returns>
    public bool Observe(ulong current, bool read, IEnumerable<uint> held, IReadOnlySet<uint> carried)
    {
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(carried);
        if (current != character)
        {
            character = current;
            known = null;
            all.Clear();
        }

        Latest = new HashSet<uint>();
        if (known is null)
        {
            if (!read)
            {
                return false;
            }

            known = [.. held, .. carried];
            return true;
        }

        var latest = carried.Where(id => !known.Contains(id)).ToHashSet();
        latest.UnionWith(latest.SelectMany(contents).ToList());
        known.UnionWith(held);
        known.UnionWith(carried);
        all.UnionWith(latest);
        Latest = latest;
        return true;
    }
}

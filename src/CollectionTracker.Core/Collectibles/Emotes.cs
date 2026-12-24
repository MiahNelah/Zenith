using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1358: the emotes that every character has.</summary>
public static class Emotes
{
    /// <summary>The category of their source.</summary>
    public const string Base = "Base emote";

    /// <param name="link">What unlocks it, 0 for nothing.</param>
    /// <param name="command">Its text command, 0 for none.</param>
    /// <param name="order">Its place in the list of the game, 0 for none.</param>
    public static bool IsBase(uint link, uint command, int order) => link == 0 && command != 0 && order > 0;

    /// <summary>R-140, R-1358.</summary>
    public static bool IsListed(uint link, uint command, int order) => (link != 0 && command != 0) || IsBase(link, command, order);

    /// <summary>Says where the base ones come from, unless a source already does.</summary>
    public static SourceMetadata WithBase(SourceMetadata sources, IEnumerable<uint> emotes)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(emotes);
        var all = sources.Sets.ToDictionary(s => s.Key, s => s.Value);
        foreach (var id in emotes.Where(e => sources.For(e).Count == 0))
        {
            all[id] = [new SetSource(Base, string.Empty)];
        }

        return new SourceMetadata(all);
    }
}

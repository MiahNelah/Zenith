namespace Zenith.Core.Collectibles;

/// <summary>Spec F258: the item whose look a piece of gear has, from the name that the game shows: it tells no number that can be relied on.</summary>
public sealed class Glamours
{
    private readonly ILookup<string, (uint Item, uint Slot)> named;

    /// <param name="gear">What can be worn, with its slot (EquipSlotCategory row), in the language of the game.</param>
    public Glamours(IEnumerable<(uint Item, uint Slot, string Name)> gear)
        => named = gear.Where(g => Key(g.Name).Length > 0).ToLookup(g => Key(g.Name), g => (g.Item, g.Slot), StringComparer.Ordinal);

    /// <summary>R-2470: 0 when the piece has no glamour, or an unknown one.</summary>
    /// <param name="shown">The name of the glamour as the game gives it, with its signs.</param>
    /// <param name="slot">That of the piece: a name that two items share is that of the same slot.</param>
    public uint Of(string? shown, uint item, uint slot)
    {
        var found = named[Key(shown)].Where(g => g.Item != item).OrderBy(g => g.Slot != slot).ThenBy(g => g.Item).FirstOrDefault().Item;
        return item == 0 ? 0 : found;
    }

    private static string Key(string? name) => new([.. (name ?? string.Empty).Where(char.IsLetterOrDigit)]);
}

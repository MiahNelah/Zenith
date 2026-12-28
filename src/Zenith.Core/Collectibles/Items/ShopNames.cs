namespace Zenith.Core.Collectibles;

/// <summary>Spec F206: the items behind the names that a shop of the game writes, which may be broken over two lines or cut.</summary>
public sealed class ShopNames
{
    private const int Shortest = 6; // of what is left of a cut name
    private const byte Start = 2; // of a code in a text of the game

    private readonly Dictionary<string, List<uint>> items = new(StringComparer.Ordinal);
    private readonly List<string> sorted;

    public ShopNames(IEnumerable<(uint Id, string Name)> known)
    {
        ArgumentNullException.ThrowIfNull(known);
        foreach (var (id, name) in known)
        {
            if (Bare(name) is not { Length: > 0 } bare)
            {
                continue;
            }

            if (!items.TryGetValue(bare, out var same))
            {
                items[bare] = same = [];
            }

            same.Add(id);
        }

        sorted = [.. items.Keys.Order(StringComparer.Ordinal)];
    }

    /// <summary>Those the text may name: several for a shared name or a cut one, none when it names nothing.</summary>
    public IReadOnlyList<uint> Find(string? text)
    {
        var bare = Bare(text);
        if (items.TryGetValue(bare, out var exact))
        {
            return exact;
        }

        var kept = bare.TrimEnd('.', '\u2026');
        if (kept.Length == bare.Length || kept.Length < Shortest)
        {
            return [];
        }

        var at = sorted.BinarySearch(kept, StringComparer.Ordinal);
        return [.. sorted.Skip(at < 0 ? ~at : at).TakeWhile(n => n.StartsWith(kept, StringComparison.Ordinal)).SelectMany(n => items[n])];
    }

    /// <summary>R-1960: red only when that is true of every item it may be.</summary>
    public bool Lacks(string? text, Func<uint, bool> lacks)
    {
        ArgumentNullException.ThrowIfNull(lacks);
        return Find(text) is { Count: > 0 } found && found.All(lacks);
    }

    /// <summary>To read each text once.</summary>
    public static int KeyOf(ReadOnlySpan<byte> raw)
    {
        var hash = default(HashCode);
        hash.AddBytes(raw);
        return hash.ToHashCode();
    }

    /// <summary>Whether a raw text of the game has a colour of its own, which its node does not change.</summary>
    public static bool HasColour(ReadOnlySpan<byte> raw)
    {
        const byte Colour = 0x13;
        const byte Foreground = 0x48;
        for (var i = 0; i + 1 < raw.Length; i++)
        {
            if (raw[i] == Start && raw[i + 1] is Colour or Foreground)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Without spaces, line breaks, soft hyphens nor the glyphs of the game (high quality).</summary>
    private static string Bare(string? text)
        => new([.. (text ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c) && c is not '\u00AD' and not (>= '\uE000' and <= '\uF8FF'))]);
}

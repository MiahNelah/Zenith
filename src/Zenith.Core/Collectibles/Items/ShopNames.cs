namespace Zenith.Core.Collectibles;

/// <summary>Spec F206: the items behind the names that a shop of the game writes, which may be broken over two lines or cut.</summary>
public sealed class ShopNames
{
    private const int Shortest = 6; // of what is left of a cut name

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

    /// <summary>R-1960, R-2000: only what is said of every item it may be.</summary>
    public bool? Has(string? text, Func<uint, bool?> has)
    {
        ArgumentNullException.ThrowIfNull(has);
        bool?[] told = [.. Find(text).Select(has).Distinct()];
        return told is [var only] ? only : null;
    }

    /// <summary>R-2020: likewise, for the names of the duties.</summary>
    public NameMark Mark(string? text, Func<uint, NameMark> mark)
    {
        ArgumentNullException.ThrowIfNull(mark);
        NameMark[] told = [.. Find(text).Select(mark).Distinct()];
        return told is [var only] ? only : NameMark.None;
    }

    /// <summary>R-2010: one of the items that have this very name, or all those a cut one may be.</summary>
    public bool Wished(string? text, Func<uint, bool> wished)
    {
        ArgumentNullException.ThrowIfNull(wished);
        return items.TryGetValue(Bare(text), out var exact) ? exact.Exists(i => wished(i)) : Find(text) is { Count: > 0 } found && found.All(wished);
    }

    /// <summary>To read each text once.</summary>
    public static int KeyOf(ReadOnlySpan<byte> raw)
    {
        var hash = default(HashCode);
        hash.AddBytes(raw);
        return hash.ToHashCode();
    }

    /// <summary>Without spaces, line breaks, soft hyphens nor the glyphs of the game (high quality).</summary>
    private static string Bare(string? text)
        => new([.. (text ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c) && c is not '\u00AD' and not (>= '\uE000' and <= '\uF8FF'))]);
}

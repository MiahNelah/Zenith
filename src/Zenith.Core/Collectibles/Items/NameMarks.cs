namespace Zenith.Core.Collectibles;

/// <summary>What the star before a name says.</summary>
public enum NameMark
{
    None,
    Missing,
    Wished,
    Obtained,
}

/// <summary>Spec F209: a symbol before a name of the game, which keeps its letters and its colours.</summary>
public static class NameMarks
{
    private const byte Start = 2;
    private const byte End = 3;
    private const int Head = 3; // start, code, length
    private const byte Longest = 0xCF; // of a length in one byte

    // The colour (a row of UIColor, readable in every theme of the game), the star, then the colour before.
    private static ReadOnlySpan<byte> Missing => [Start, 0x48, 4, 0xF2, 0x01, 0xFC, End, 0xE2, 0x98, 0x86, Start, 0x48, 2, 1, End]; // 508, an empty star
    private static ReadOnlySpan<byte> Wished => [Start, 0x48, 4, 0xF2, 0x02, 0x2F, End, 0xE2, 0x98, 0x85, Start, 0x48, 2, 1, End]; // 559, a full star
    private static ReadOnlySpan<byte> Obtained => [Start, 0x48, 2, 0x2C, End, 0xE2, 0x98, 0x85, Start, 0x48, 2, 1, End]; // 43, a full star

    /// <summary>R-1990, R-2010: an empty red star for what is missing, a full one for the others, yellow or green.</summary>
    /// <returns>Null when there is nothing to say, or when the text is empty or cannot be read.</returns>
    public static byte[]? Of(ReadOnlySpan<byte> raw, NameMark mark)
    {
        raw = Bare(raw);
        for (var i = 0; i < raw.Length;)
        {
            var length = raw[i] == Start ? Length(raw[i..]) : 1;
            if (length == 0)
            {
                return null;
            }

            i += length;
        }

        return raw.IsEmpty || mark == NameMark.None ? null : [.. StarOf(mark), .. raw];
    }

    /// <summary>R-1991: without the stars put before it, for the game may write a name again with them.</summary>
    public static ReadOnlySpan<byte> Bare(ReadOnlySpan<byte> raw)
    {
        while (LengthOfStar(raw) is > 0 and var length)
        {
            raw = raw[length..];
        }

        return raw;
    }

    /// <summary>R-2010: the game wrote less of a name that had its star; what it was tells which item it is.</summary>
    public static bool IsCut(ReadOnlySpan<byte> name, ReadOnlySpan<byte> full)
    {
        var kept = name.TrimEnd((byte)'.');
        return kept.Length > 0 && kept.Length < name.Length && full.StartsWith(kept);
    }

    private static ReadOnlySpan<byte> StarOf(NameMark mark) => mark switch
    {
        NameMark.Obtained => Obtained,
        NameMark.Wished => Wished,
        _ => Missing,
    };

    private static int LengthOfStar(ReadOnlySpan<byte> raw)
        => raw.StartsWith(Missing) ? Missing.Length : raw.StartsWith(Wished) ? Wished.Length : raw.StartsWith(Obtained) ? Obtained.Length : 0;

    /// <summary>Of the code that starts there, 0 when it is not a whole one.</summary>
    private static int Length(ReadOnlySpan<byte> raw)
        => raw.Length > Head && raw[2] is >= 1 and <= Longest && Head + raw[2] - 1 is var end && end < raw.Length && raw[end] == End ? end + 1 : 0;
}

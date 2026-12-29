namespace Zenith.Core.Collectibles;

/// <summary>Spec F209: a symbol before a name of the game, which keeps its letters and its colours.</summary>
public static class NameMarks
{
    private const byte Start = 2;
    private const byte End = 3;
    private const int Head = 3; // start, code, length
    private const byte Longest = 0xCF; // of a length in one byte

    // The colour (a row of UIColor, readable in every theme of the game), the star, then the colour before.
    private static ReadOnlySpan<byte> Missing => [Start, 0x48, 4, 0xF2, 0x01, 0xFC, End, 0xE2, 0x98, 0x86, Start, 0x48, 2, 1, End]; // 508, an empty star
    private static ReadOnlySpan<byte> Obtained => [Start, 0x48, 2, 0x2C, End, 0xE2, 0x98, 0x85, Start, 0x48, 2, 1, End]; // 43, a full star

    /// <summary>R-1990.</summary>
    /// <param name="has">A full green star when the character has it, an empty red one when not.</param>
    /// <returns>Null when the text is empty or cannot be read.</returns>
    public static byte[]? Of(ReadOnlySpan<byte> raw, bool has)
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

        return raw.IsEmpty ? null : [.. has ? Obtained : Missing, .. raw];
    }

    /// <summary>R-1991: without the stars put before it, for the game may write a name again with them.</summary>
    public static ReadOnlySpan<byte> Bare(ReadOnlySpan<byte> raw)
    {
        while (true)
        {
            if (raw.StartsWith(Missing))
            {
                raw = raw[Missing.Length..];
            }
            else if (raw.StartsWith(Obtained))
            {
                raw = raw[Obtained.Length..];
            }
            else
            {
                return raw;
            }
        }
    }

    /// <summary>Of the code that starts there, 0 when it is not a whole one.</summary>
    private static int Length(ReadOnlySpan<byte> raw)
        => raw.Length > Head && raw[2] is >= 1 and <= Longest && Head + raw[2] - 1 is var end && end < raw.Length && raw[end] == End ? end + 1 : 0;
}

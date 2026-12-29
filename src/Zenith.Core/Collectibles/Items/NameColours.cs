namespace Zenith.Core.Collectibles;

/// <summary>Spec F209: other colour codes in a raw text of the game, whose letters never change.</summary>
public static class NameColours
{
    private const byte Start = 2;
    private const byte End = 3;
    private const byte Fill = 0x48;
    private const byte Edge = 0x49;
    private const byte Back = 1; // the colour before
    private const int Head = 3; // start, code, length
    private const byte Longest = 0xCF; // of a length in one byte

    // Rows of UIColor, readable in every theme of the game.
    private static ReadOnlySpan<byte> RedFill => [0xF2, 0x01, 0xFC]; // 508
    private static ReadOnlySpan<byte> GreenFill => [0x2C]; // 43
    private static ReadOnlySpan<byte> RedEdge => [0xF2, 0x02, 0x06]; // 518
    private static ReadOnlySpan<byte> GreenEdge => [0xF2, 0x02, 0x3A]; // 570

    /// <summary>R-1990: the name itself, or only its edge when its colour tells a rarity.</summary>
    /// <param name="has">Green when the character has it, red when not.</param>
    /// <returns>Null when the text cannot be read, or has nothing to change.</returns>
    public static byte[]? Of(ReadOnlySpan<byte> raw, bool rare, bool has)
    {
        var code = rare ? Edge : Fill;
        var colour = rare ? (has ? GreenEdge : RedEdge) : (has ? GreenFill : RedFill);
        List<byte> made = [];
        var changed = false;
        for (var i = 0; i < raw.Length;)
        {
            if (raw[i] != Start)
            {
                made.Add(raw[i++]);
                continue;
            }

            if (Length(raw[i..]) is not (> 0 and var length))
            {
                return null;
            }

            if (raw[i + 1] == code && length > Head + 1 && raw[i + Head] != Back)
            {
                Put(made, code, colour);
                changed = true;
            }
            else
            {
                made.AddRange(raw.Slice(i, length));
            }

            i += length;
        }

        if (!changed && rare && made.Count > 0)
        {
            List<byte> around = [];
            Put(around, code, colour);
            around.AddRange(made);
            Put(around, code, [Back]);
            made = around;
            changed = true;
        }

        return changed && Letters([.. made]).AsSpan().SequenceEqual(Letters(raw)) ? [.. made] : null;
    }

    /// <summary>What is left without the codes.</summary>
    public static byte[] Letters(ReadOnlySpan<byte> raw)
    {
        List<byte> letters = [];
        for (var i = 0; i < raw.Length;)
        {
            var length = raw[i] == Start ? Length(raw[i..]) : 0;
            if (length > 0)
            {
                i += length;
            }
            else
            {
                letters.Add(raw[i++]);
            }
        }

        return [.. letters];
    }

    /// <summary>Of the code that starts there, 0 when it is not a whole one.</summary>
    private static int Length(ReadOnlySpan<byte> raw)
        => raw.Length > Head && raw[2] is >= 1 and <= Longest && Head + raw[2] - 1 is var end && end < raw.Length && raw[end] == End ? end + 1 : 0;

    private static void Put(List<byte> made, byte code, ReadOnlySpan<byte> value)
    {
        made.AddRange([Start, code, (byte)(value.Length + 1)]);
        made.AddRange(value);
        made.Add(End);
    }
}

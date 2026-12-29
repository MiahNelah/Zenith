using System.Globalization;
using System.Text;

namespace Zenith.Core.Collectibles;

/// <summary>Spec F217: how much of what a container holds is obtained, on a line of its own before its description in the tooltip of the game.</summary>
public static class TextCounts
{
    private const int Compared = 24; // letters

    private static ReadOnlySpan<byte> Line => [2, 0x10, 1, 3];

    // The colours of the stars (NameMarks), readable in every theme of the game.
    private static ReadOnlySpan<byte> None => [2, 0x48, 4, 0xF2, 0x01, 0xFC, 3]; // 508
    private static ReadOnlySpan<byte> Some => [2, 0x48, 4, 0xF2, 0x02, 0x2F, 3]; // 559
    private static ReadOnlySpan<byte> All => [2, 0x48, 2, 0x2C, 3]; // 43
    private static ReadOnlySpan<byte> Before => [2, 0x48, 2, 1, 3];

    private static ReadOnlySpan<byte> Blank => "\u3000"u8; // what tells the room of a bar from any other empty line

    /// <summary>R-2070: the count, then the text; a count already there is replaced, wherever another plugin moved it.</summary>
    public static byte[] Of(ReadOnlySpan<byte> text, int owned, int total)
    {
        var colour = owned <= 0 ? None : owned >= total ? All : Some;
        return [.. colour, .. Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{owned} / {total}")), .. Before, .. Line, .. Bare(text)];
    }

    /// <summary>R-2072: two empty lines, where the bar is drawn, then the text.</summary>
    public static byte[] Room(ReadOnlySpan<byte> text) => [.. All, .. Blank, .. Before, .. Line, .. Line, .. Bare(text)];

    /// <summary>R-2072: the text starts with the room of the bar, whose place is then known.</summary>
    public static bool HasRoom(ReadOnlySpan<byte> text) => RoomLength(text) > 0;

    /// <summary>Without any of these lines.</summary>
    public static byte[] Bare(ReadOnlySpan<byte> text)
    {
        var kept = new List<byte>(text.Length);
        for (var i = 0; i < text.Length;)
        {
            if (Length(text[i..]) is > 0 and var length)
            {
                i += length;
            }
            else
            {
                kept.Add(text[i++]);
            }
        }

        return [.. kept];
    }

    /// <summary>The first line is one of these.</summary>
    public static bool Begins(ReadOnlySpan<byte> text) => Length(text) > 0;

    /// <summary>Whether the game shows this description: by its first letters, for other plugins add to it.</summary>
    public static bool Shows(string? text, string? description) => Letters(description) is { Length: > 0 } letters && Letters(text) == letters;

    private static int RoomLength(ReadOnlySpan<byte> text)
    {
        ReadOnlySpan<byte> room = [.. All, .. Blank, .. Before, .. Line, .. Line];
        return text.StartsWith(room) ? room.Length : 0;
    }

    /// <summary>Of the line that starts there, 0 for none.</summary>
    private static int Length(ReadOnlySpan<byte> text)
    {
        if (RoomLength(text) is > 0 and var room)
        {
            return room;
        }

        var at = text.StartsWith(None) ? None.Length : text.StartsWith(Some) ? Some.Length : text.StartsWith(All) ? All.Length : 0;
        if (at == 0 || Digits(text[at..]) is not (> 0 and var owned))
        {
            return 0;
        }

        at += owned;
        if (!text[at..].StartsWith(" / "u8) || Digits(text[(at + 3)..]) is not (> 0 and var total))
        {
            return 0;
        }

        at += 3 + total;
        return text[at..].StartsWith(Before) && text[(at + Before.Length)..].StartsWith(Line) ? at + Before.Length + Line.Length : 0;
    }

    private static int Digits(ReadOnlySpan<byte> text) => text.IndexOfAnyExceptInRange((byte)'0', (byte)'9') is >= 0 and var end ? end : text.Length;

    private static string Letters(string? text) => new([.. (text ?? string.Empty).Where(char.IsLetterOrDigit).Take(Compared)]);
}

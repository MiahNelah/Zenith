using System.Buffers;
using System.Text;

namespace Zenith.Core.Localization;

/// <summary>Spec R-1513: many texts, each kept once in UTF-8 and known by its number. The texts of the game are valid ones: a lone surrogate is not kept.</summary>
internal sealed class PackedTexts
{
    private readonly byte[] bytes;
    private readonly int[] starts; // and the end of the last one

    private PackedTexts(byte[] bytes, int[] starts) => (this.bytes, this.starts) = (bytes, starts);

    public string this[int text] => Encoding.UTF8.GetString(Bytes(text));

    /// <summary>In bytes.</summary>
    public long Size => bytes.Length + ((long)sizeof(int) * starts.Length);

    private ReadOnlySpan<byte> Bytes(int text) => bytes.AsSpan(starts[text]..starts[text + 1]);

    /// <summary>Whether it is this one, whatever the case.</summary>
    public bool Is(int text, ReadOnlySpan<char> other)
    {
        const int Short = 256;
        var kept = Bytes(text);
        var rented = kept.Length > Short ? ArrayPool<char>.Shared.Rent(kept.Length) : null;
        Span<char> room = rented ?? stackalloc char[Short];
        var same = other.Equals(room[..Encoding.UTF8.GetChars(kept, room)], StringComparison.OrdinalIgnoreCase);
        if (rented is not null)
        {
            ArrayPool<char>.Shared.Return(rented);
        }

        return same;
    }

    public sealed class Builder
    {
        private readonly Dictionary<string, int> numbers = new(StringComparer.Ordinal);
        private readonly ArrayBufferWriter<byte> written = new();
        private readonly List<int> starts = [0];

        public int Add(string text)
        {
            if (!numbers.TryGetValue(text, out var number))
            {
                numbers[text] = number = numbers.Count;
                Encoding.UTF8.GetBytes(text, written);
                starts.Add(written.WrittenCount);
            }

            return number;
        }

        public PackedTexts Build() => new(written.WrittenSpan.ToArray(), [.. starts]);
    }
}

/// <summary>Finds a number by its text, whatever the case.</summary>
internal sealed class TextIndex
{
    private readonly PackedTexts texts;
    private readonly int[] textOf; // empty: the numbers are those of the texts
    private readonly int[] slots; // the number + 1, 0 for none; a power of 2 of them, half empty

    /// <param name="found">No two with the same text.</param>
    /// <param name="textOf">Number → its text.</param>
    public TextIndex(PackedTexts texts, IReadOnlyCollection<(string Text, int Number)> found, int[]? textOf = null)
    {
        (this.texts, this.textOf) = (texts, textOf ?? []);
        slots = new int[(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(2, found.Count * 2))];
        foreach (var (text, number) in found)
        {
            var at = Slot(text);
            while (slots[at] != 0)
            {
                at = (at + 1) & (slots.Length - 1);
            }

            slots[at] = number + 1;
        }
    }

    /// <summary>In bytes.</summary>
    public long Size => (long)sizeof(int) * slots.Length;

    private int Slot(ReadOnlySpan<char> text) => string.GetHashCode(text, StringComparison.OrdinalIgnoreCase) & (slots.Length - 1);

    /// <summary>-1 for none.</summary>
    public int Find(ReadOnlySpan<char> text)
    {
        for (var at = Slot(text); slots[at] is not 0 and var next; at = (at + 1) & (slots.Length - 1))
        {
            if (texts.Is(textOf.Length == 0 ? next - 1 : textOf[next - 1], text))
            {
                return next - 1;
            }
        }

        return -1;
    }
}

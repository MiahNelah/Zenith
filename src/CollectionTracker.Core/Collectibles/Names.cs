using System.Buffers;
using System.Text;

namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec R-300.</summary>
public static class Names
{
    /// <summary>Upper-cases (invariant) the first code point when it is a lowercase letter; the rest is unchanged.</summary>
    public static string? Capitalize(string? text)
    {
        if (string.IsNullOrEmpty(text)
            || Rune.DecodeFromUtf16(text, out var first, out var length) != OperationStatus.Done
            || !Rune.IsLower(first))
        {
            return text;
        }

        var upper = Rune.ToUpperInvariant(first);
        return upper == first ? text : string.Concat(upper.ToString(), text.AsSpan(length));
    }
}

using System.Globalization;
using System.Text;
using Zenith.Core.Sources;

namespace Zenith.Core.Search;

/// <summary>Spec R-70/R-71: literal, culture-invariant search ignoring case and diacritics.</summary>
public static class TextSearch
{
    private const CompareOptions Folding = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
    private static readonly CompareInfo Invariant = CultureInfo.InvariantCulture.CompareInfo;

    /// <summary>Name ordering consistent with the search folding.</summary>
    public static StringComparer NameComparer { get; } = Invariant.GetStringComparer(Folding);

    /// <summary>Strips control/format characters (ignored by ICU, which would make them match anything), then trims.</summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (!char.IsControl(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Trim();
    }

    /// <summary><paramref name="cleanedText"/> must come from <see cref="Clean"/>; empty matches everything.</summary>
    public static bool Contains(string source, string cleanedText)
        => cleanedText.Length == 0 || Invariant.IndexOf(Compose(source), Compose(cleanedText), Folding) >= 0;

    /// <summary>R-2312: 0 for the very text, 1 at the start, 2 at the start of a word, 3 elsewhere; null when it is not there.</summary>
    /// <param name="cleanedText">From <see cref="Clean"/>, not empty.</param>
    public static int? Rank(string source, string cleanedText)
    {
        ArgumentNullException.ThrowIfNull(source);
        var whole = Compose(source);
        var at = Invariant.IndexOf(whole, Compose(cleanedText), Folding, out var length);
        return at < 0 ? null
            : at == 0 ? length == whole.Length ? 0 : 1
            : char.IsLetterOrDigit(whole[at - 1]) ? 3 : 2;
    }

    /// <summary>NFC-composes valid text; ill-formed UTF-16 (lone surrogates) is searched as-is instead of throwing.</summary>
    private static string Compose(string text)
    {
        try
        {
            return text.IsNormalized(NormalizationForm.FormC) ? text : text.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            return text;
        }
    }
}

/// <summary>Spec R-73/R-74: include/exclude source categories, case-insensitive; exclude wins.</summary>
public sealed class CategoryFilter
{
    private readonly HashSet<string>? include;
    private readonly HashSet<string>? exclude;

    public CategoryFilter(IReadOnlySet<string>? include, IReadOnlySet<string>? exclude)
    {
        this.include = include is { Count: > 0 } ? new HashSet<string>(include, SourceCategories.Comparer) : null;
        this.exclude = exclude is { Count: > 0 } ? new HashSet<string>(exclude, SourceCategories.Comparer) : null;
    }

    public bool Matches(IReadOnlyList<SetSource> sources)
    {
        if (include is null && exclude is null)
        {
            return true;
        }

        var categories = sources.Count == 0 ? [SourceCategories.Unknown] : sources.Select(s => s.Category).ToList();
        if (exclude is not null && categories.Exists(exclude.Contains))
        {
            return false;
        }

        return include is null || categories.Exists(include.Contains);
    }

    /// <summary>R-102: distinct categories (first spelling kept), sorted, with Unknown last when some item has no source.</summary>
    public static IReadOnlyList<string> Collect(IEnumerable<IReadOnlyList<SetSource>> sourceLists)
    {
        var categories = new Dictionary<string, string>(SourceCategories.Comparer);
        foreach (var sources in sourceLists)
        {
            foreach (var category in sources.Count == 0 ? [SourceCategories.Unknown] : sources.Select(x => x.Category))
            {
                categories.TryAdd(category, category);
            }
        }

        var sorted = categories.Values
            .Where(c => !SourceCategories.Comparer.Equals(c, SourceCategories.Unknown))
            .Order(SourceCategories.Comparer)
            .ToList();
        if (categories.ContainsKey(SourceCategories.Unknown))
        {
            sorted.Add(SourceCategories.Unknown);
        }

        return sorted;
    }
}

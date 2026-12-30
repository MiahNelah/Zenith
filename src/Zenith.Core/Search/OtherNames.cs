using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Search;

/// <summary>Spec F153: the names in the languages that the game is not shown in. Never changed: a new one is made for each language read.</summary>
public sealed class OtherNames
{
    private readonly Func<uint, IEnumerable<string>> items;
    private readonly Func<NameKey, IEnumerable<string>> things;
    private readonly IReadOnlyList<Func<CollectibleKind, uint, string?>> languages;

    /// <param name="items">The names of an item in the other languages.</param>
    /// <param name="things">R-2315: those of anything that a sheet names.</param>
    public OtherNames(Func<uint, IEnumerable<string>> items, Func<NameKey, IEnumerable<string>>? things = null)
        : this(items, things ?? (_ => []), [])
    {
    }

    private OtherNames(Func<uint, IEnumerable<string>> items, Func<NameKey, IEnumerable<string>> things, IReadOnlyList<Func<CollectibleKind, uint, string?>> languages)
        => (this.items, this.things, this.languages) = (items, things, languages);

    public static OtherNames None { get; } = new(_ => []);

    /// <summary>Changes with each language read.</summary>
    public int Version => languages.Count;

    /// <param name="language">The name of a line of a tab in one more language, null when unknown.</param>
    public OtherNames With(Func<CollectibleKind, uint, string?> language) => new(items, things, [.. languages, language]);

    /// <summary>R-2315.</summary>
    public IEnumerable<string> Names(CollectibleKind kind, uint id) => languages.Select(l => l(kind, id)).OfType<string>();

    public IEnumerable<string> Items(uint item) => item == 0 ? [] : items(item);

    public IEnumerable<string> Of(NameKey key) => things(key);

    /// <param name="cleanedText">From <see cref="TextSearch.Clean"/>; the empty one is never asked of the other languages.</param>
    public bool Has(CollectibleKind kind, uint id, string cleanedText)
        => cleanedText.Length > 0 && languages.Any(l => l(kind, id) is { } name && TextSearch.Contains(name, cleanedText));

    public bool HasItem(uint item, string cleanedText) => item != 0 && cleanedText.Length > 0 && items(item).Any(n => TextSearch.Contains(n, cleanedText));

    /// <summary>A line of the wishlist, whose tab is the name of its kind.</summary>
    public bool Has(string? section, uint id, string cleanedText) => Enum.TryParse<CollectibleKind>(section, out var kind) && Has(kind, id, cleanedText);
}

using CollectionTracker.Core.Collectibles;

namespace CollectionTracker.Core.Search;

/// <summary>Spec F153: the names in the languages that the game is not shown in. Never changed: a new one is made for each language read.</summary>
public sealed class OtherNames
{
    private readonly Func<uint, IEnumerable<string>> items;
    private readonly IReadOnlyList<IReadOnlyDictionary<(CollectibleKind Kind, uint Id), string>> languages;

    /// <param name="items">The names of an item in the other languages.</param>
    public OtherNames(Func<uint, IEnumerable<string>> items)
        : this(items, [])
    {
    }

    private OtherNames(Func<uint, IEnumerable<string>> items, IReadOnlyList<IReadOnlyDictionary<(CollectibleKind, uint), string>> languages) => (this.items, this.languages) = (items, languages);

    public static OtherNames None { get; } = new(_ => []);

    /// <summary>Changes with each language read.</summary>
    public int Version => languages.Count;

    public OtherNames With(IReadOnlyDictionary<(CollectibleKind Kind, uint Id), string> language) => new(items, [.. languages, language]);

    /// <summary>R-1441: the names that are not those of the client.</summary>
    public static IReadOnlyDictionary<(CollectibleKind Kind, uint Id), string> Differing(
        IReadOnlyDictionary<CollectibleKind, IReadOnlyList<Collectible>> client, IReadOnlyDictionary<CollectibleKind, IReadOnlyList<Collectible>> other)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(other);
        var kept = new Dictionary<(CollectibleKind, uint), string>();
        foreach (var (kind, lines) in client)
        {
            var theirs = other.GetValueOrDefault(kind, []).ToDictionary(l => l.Id, l => l.Name);
            foreach (var line in lines)
            {
                if (theirs.GetValueOrDefault(line.Id) is { Length: > 0 } name && name != line.Name)
                {
                    kept[(kind, line.Id)] = name;
                }
            }
        }

        return kept;
    }

    /// <param name="cleanedText">From <see cref="TextSearch.Clean"/>; the empty one is never asked of the other languages.</param>
    public bool Has(CollectibleKind kind, uint id, string cleanedText)
        => cleanedText.Length > 0 && languages.Any(l => l.TryGetValue((kind, id), out var name) && TextSearch.Contains(name, cleanedText));

    public bool HasItem(uint item, string cleanedText) => item != 0 && cleanedText.Length > 0 && items(item).Any(n => TextSearch.Contains(n, cleanedText));

    /// <summary>A line of the wishlist, whose tab is the name of its kind.</summary>
    public bool Has(string? section, uint id, string cleanedText) => Enum.TryParse<CollectibleKind>(section, out var kind) && Has(kind, id, cleanedText);
}

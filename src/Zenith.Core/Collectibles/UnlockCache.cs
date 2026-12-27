using System.Collections.Frozen;
using System.Text.Json;

namespace Zenith.Core.Collectibles;

/// <summary>Spec F17: every unlock ever read for a character, per kind.</summary>
public sealed class UnlockCache
{
    private const int Version = 1;
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
    private static readonly FrozenSet<uint> None = FrozenSet<uint>.Empty;

    public static UnlockCache Empty { get; } = new(new Dictionary<CollectibleKind, IEnumerable<uint>>());

    /// <param name="available">R-483: unlocked contents, done or not.</param>
    public UnlockCache(IReadOnlyDictionary<CollectibleKind, IEnumerable<uint>> unlocked, IReadOnlyDictionary<CollectibleKind, IEnumerable<uint>>? available = null)
    {
        ArgumentNullException.ThrowIfNull(unlocked);
        Unlocked = Freeze(unlocked);
        Available = available is null ? FrozenDictionary<CollectibleKind, IReadOnlySet<uint>>.Empty : Freeze(available);
    }

    private static FrozenDictionary<CollectibleKind, IReadOnlySet<uint>> Freeze(IReadOnlyDictionary<CollectibleKind, IEnumerable<uint>> ids)
        => ids
            .Select(kv => (kv.Key, Ids: kv.Value.Where(id => id != 0).ToFrozenSet()))
            .Where(p => p.Ids.Count > 0)
            .ToFrozenDictionary(p => p.Key, p => (IReadOnlySet<uint>)p.Ids);

    public IReadOnlyDictionary<CollectibleKind, IReadOnlySet<uint>> Unlocked { get; }

    /// <summary>R-483.</summary>
    public IReadOnlyDictionary<CollectibleKind, IReadOnlySet<uint>> Available { get; }

    public IReadOnlySet<uint> AvailableFor(CollectibleKind kind) => Available.GetValueOrDefault(kind) ?? None;

    public IReadOnlySet<uint> For(CollectibleKind kind) => Unlocked.GetValueOrDefault(kind) ?? None;

    /// <summary>R-160.</summary>
    public UnlockCache Merge(IReadOnlyDictionary<CollectibleKind, IReadOnlySet<uint>> live, IReadOnlyDictionary<CollectibleKind, IReadOnlySet<uint>>? available = null)
    {
        ArgumentNullException.ThrowIfNull(live);
        return new UnlockCache(Union(Unlocked, live), available is null ? Union(Available, Available) : Union(Available, available));
    }

    private static Dictionary<CollectibleKind, IEnumerable<uint>> Union(
        IReadOnlyDictionary<CollectibleKind, IReadOnlySet<uint>> a, IReadOnlyDictionary<CollectibleKind, IReadOnlySet<uint>> b)
        => a.Keys.Union(b.Keys).ToDictionary(k => k, k => (Standings.IsRanked(k) && b.ContainsKey(k) ? None /* R-1542 */ : a.GetValueOrDefault(k) ?? None).Concat(b.GetValueOrDefault(k) ?? None));

    public bool SameContent(UnlockCache other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Unlocked.Count == other.Unlocked.Count && Unlocked.All(kv => kv.Value.SetEquals(other.For(kv.Key)))
               && Available.Count == other.Available.Count && Available.All(kv => kv.Value.SetEquals(other.AvailableFor(kv.Key)));
    }

    /// <summary>R-162.</summary>
    public string Serialize()
    {
        static Dictionary<string, uint[]> Ids(IReadOnlyDictionary<CollectibleKind, IReadOnlySet<uint>> ids)
            => ids.OrderBy(kv => kv.Key).ToDictionary(kv => kv.Key.ToString(), kv => kv.Value.Order().ToArray());

        var document = new Dictionary<string, object> { ["version"] = Version, ["unlocked"] = Ids(Unlocked) };
        if (Available.Count > 0)
        {
            document["available"] = Ids(Available); // R-483
        }

        return JsonSerializer.Serialize(document, Indented);
    }

    /// <summary>R-162: never throws; null when the document is not a valid cache.</summary>
    public static UnlockCache? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt32(out var v) || v != Version
                || !root.TryGetProperty("unlocked", out var unlocked) || unlocked.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return new UnlockCache(
                ReadIds(unlocked),
                root.TryGetProperty("available", out var available) && available.ValueKind == JsonValueKind.Object ? ReadIds(available) : null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Dictionary<CollectibleKind, IEnumerable<uint>> ReadIds(JsonElement ids)
    {
        var result = new Dictionary<CollectibleKind, List<uint>>();
        foreach (var property in ids.EnumerateObject())
        {
            // Names only: Enum.TryParse would also accept numbers and other casings.
            if (!Enum.GetNames<CollectibleKind>().Contains(property.Name, StringComparer.Ordinal)
                || property.Value.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var kind = Enum.Parse<CollectibleKind>(property.Name);
            result.TryAdd(kind, []);
            foreach (var id in property.Value.EnumerateArray())
            {
                if (id.ValueKind == JsonValueKind.Number && id.TryGetUInt32(out var value) && value != 0)
                {
                    result[kind].Add(value);
                }
            }
        }

        return result.ToDictionary(kv => kv.Key, kv => (IEnumerable<uint>)kv.Value);
    }
}

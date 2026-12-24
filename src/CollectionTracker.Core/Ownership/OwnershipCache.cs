using System.Globalization;
using System.Text;
using System.Text.Json;
using CollectionTracker.Core.Outfits;

namespace CollectionTracker.Core.Ownership;

public static class SourceKeys
{
    public const string Dresser = "dresser";
    public const string Armoire = "armoire";
    public const string Inventory = "inventory";
    public const string Armory = "armory"; // R-407
    public const string Equipped = "equipped";
    public const string Gearsets = "gearsets"; // R-408
    public const string Saddlebag = "saddlebag";
    public const string RetainerPrefix = "retainer:";
    public const string RetainerGearPrefix = "retainergear:"; // R-409

    public static string RetainerGear(ulong retainerId) => RetainerGearPrefix + retainerId.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static string Retainer(ulong retainerId) => RetainerPrefix + retainerId.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>A source that the game has loaded right now (spec F9 <c>Loaded</c>). Absence from the live map means <c>Unavailable</c>.</summary>
/// <param name="Label">R-414: a display name (a retainer's), or null.</param>
public sealed record LiveReading(IReadOnlyCollection<uint> Items, IReadOnlyDictionary<uint, SlotMask>? SetSlots = null, string? Label = null);

public sealed record SourceEntry(IReadOnlyCollection<uint> Items, IReadOnlyDictionary<uint, SlotMask> SetSlots, DateTimeOffset CapturedAt, string? Label = null);

public sealed record OwnershipCache(ulong ContentId, IReadOnlyDictionary<string, SourceEntry> Sources)
{
    public static OwnershipCache Empty(ulong contentId) => new(contentId, new Dictionary<string, SourceEntry>());
}

/// <summary>Spec F9.</summary>
public static class OwnershipCacheMerger
{
    public static OwnershipCache Merge(OwnershipCache? cached, ulong contentId, IReadOnlyDictionary<string, LiveReading> live, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(live);

        // R-82: a cache belonging to another character is ignored.
        var sources = cached is not null && cached.ContentId == contentId
            ? new Dictionary<string, SourceEntry>(cached.Sources, StringComparer.Ordinal)
            : new Dictionary<string, SourceEntry>(StringComparer.Ordinal);

        // R-80/R-81: every Loaded reading (even empty) replaces the entry; absent keys (Unavailable) keep it.
        foreach (var (key, reading) in live)
        {
            sources[key] = new SourceEntry(
                [.. reading.Items.Distinct()],
                new Dictionary<uint, SlotMask>(reading.SetSlots ?? new Dictionary<uint, SlotMask>()),
                now,
                reading.Label);
        }

        return new OwnershipCache(contentId, sources);
    }

    public static OwnershipSnapshot ToSnapshot(OwnershipCache cache)
    {
        ArgumentNullException.ThrowIfNull(cache);
        var unknown = new List<OwnershipSource>();

        IReadOnlyCollection<uint>? Items(string key, OwnershipSource source)
        {
            if (cache.Sources.TryGetValue(key, out var entry))
            {
                return entry.Items;
            }

            unknown.Add(source); // R-85
            return null;
        }

        var dresser = Items(SourceKeys.Dresser, OwnershipSource.Dresser);
        var armoire = Items(SourceKeys.Armoire, OwnershipSource.Armoire);
        var inventory = Items(SourceKeys.Inventory, OwnershipSource.Inventory);
        IReadOnlyCollection<uint>? Optional(string key) => cache.Sources.TryGetValue(key, out var entry) ? entry.Items : null;
        var saddlebag = Items(SourceKeys.Saddlebag, OwnershipSource.Saddlebag);

        // R-84: union of every well-formed "retainer:<id>" entry.
        var retainerEntries = cache.Sources.Where(kv => IsRetainerKey(kv.Key, SourceKeys.RetainerPrefix)).Select(kv => kv.Value).ToList();
        var retainerGear = cache.Sources.Where(kv => IsRetainerKey(kv.Key, SourceKeys.RetainerGearPrefix)).SelectMany(kv => kv.Value.Items).ToList();

        // R-414: each retainer apart, with its name, for the recommendations.
        var holdings = cache.Sources
            .Where(kv => IsRetainerKey(kv.Key, SourceKeys.RetainerPrefix))
            .Select(kv =>
            {
                var id = kv.Key[SourceKeys.RetainerPrefix.Length..];
                var gear = cache.Sources.TryGetValue(SourceKeys.RetainerGearPrefix + id, out var g) ? g.Items : [];
                return new RetainerHolding(kv.Value.Label, kv.Value.Items, gear);
            })
            .ToList();
        if (retainerEntries.Count == 0)
        {
            unknown.Add(OwnershipSource.Retainers);
        }

        return new OwnershipSnapshot(
            dresser: dresser,
            dresserSets: cache.Sources.TryGetValue(SourceKeys.Dresser, out var d) ? d.SetSlots : null,
            armoire: armoire,
            inventory: inventory,
            armory: Optional(SourceKeys.Armory),
            equipped: Optional(SourceKeys.Equipped),
            gearsets: Optional(SourceKeys.Gearsets),
            retainerGear: retainerGear,
            retainerHoldings: holdings,
            saddlebag: saddlebag,
            retainers: retainerEntries.SelectMany(e => e.Items),
            unknownSources: unknown);
    }


    /// <summary>Same character and same sources, items and set slots; capture times and item order are ignored.</summary>
    public static bool SameContent(OwnershipCache a, OwnershipCache? b)
    {
        ArgumentNullException.ThrowIfNull(a);
        return b is not null
               && a.ContentId == b.ContentId
               && a.Sources.Count == b.Sources.Count
               && a.Sources.All(kv => b.Sources.TryGetValue(kv.Key, out var other)
                   && kv.Value.Items.ToHashSet().SetEquals(other.Items)
                   && kv.Value.SetSlots.Count == other.SetSlots.Count
                   && kv.Value.SetSlots.All(slot => other.SetSlots.TryGetValue(slot.Key, out var mask) && mask == slot.Value));
    }

    private static bool IsRetainerKey(string key, string prefix)
        => key.StartsWith(prefix, StringComparison.Ordinal)
           && ulong.TryParse(key.AsSpan(prefix.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out _);
}

public static class OwnershipCacheSerializer
{
    public const int CurrentVersion = 1;

    public static string Serialize(OwnershipCache cache)
    {
        ArgumentNullException.ThrowIfNull(cache);
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
        {
            w.WriteStartObject();
            w.WriteNumber("version", CurrentVersion);
            w.WriteNumber("contentId", cache.ContentId);
            w.WriteStartObject("sources");
            foreach (var (key, entry) in cache.Sources.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                w.WriteStartObject(key);
                w.WriteStartArray("items");
                foreach (var id in entry.Items.Order())
                {
                    w.WriteNumberValue(id);
                }

                w.WriteEndArray();
                w.WriteStartObject("setSlots");
                foreach (var (setId, mask) in entry.SetSlots.OrderBy(kv => kv.Key))
                {
                    w.WriteNumber(setId.ToString(CultureInfo.InvariantCulture), mask.Bits);
                }

                w.WriteEndObject();
                w.WriteString("capturedAt", entry.CapturedAt.ToString("O", CultureInfo.InvariantCulture));
                if (entry.Label is { } label)
                {
                    w.WriteString("label", label); // R-414: optional, read when present
                }

                w.WriteEndObject();
            }

            w.WriteEndObject();
            w.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Returns null for any unreadable input (R-83); never throws.</summary>
    public static OwnershipCache? TryDeserialize(string? json)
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
                || !root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || version.GetInt32() != CurrentVersion
                || !root.TryGetProperty("contentId", out var contentId) || contentId.ValueKind != JsonValueKind.Number
                || !root.TryGetProperty("sources", out var sources) || sources.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var result = new Dictionary<string, SourceEntry>(StringComparer.Ordinal);
            foreach (var source in sources.EnumerateObject())
            {
                var e = source.Value;
                var items = e.GetProperty("items").EnumerateArray().Select(x => x.GetUInt32()).ToArray();
                var slots = new Dictionary<uint, SlotMask>();
                if (e.TryGetProperty("setSlots", out var s) && s.ValueKind == JsonValueKind.Object)
                {
                    foreach (var slot in s.EnumerateObject())
                    {
                        slots[uint.Parse(slot.Name, NumberStyles.None, CultureInfo.InvariantCulture)] = new SlotMask(slot.Value.GetUInt16());
                    }
                }

                var capturedAt = DateTimeOffset.ParseExact(e.GetProperty("capturedAt").GetString()!, "O", CultureInfo.InvariantCulture);
                var label = e.TryGetProperty("label", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null;
                result[source.Name] = new SourceEntry(items, slots, capturedAt, label);
            }

            return new OwnershipCache(contentId.GetUInt64(), result);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or KeyNotFoundException
                                     or OverflowException or ArgumentException)
        {
            return null;
        }
    }
}

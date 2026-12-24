using System.Text.Json;

namespace CollectionTracker.Core.Sources;

/// <summary>Spec R-65: builds metadata from FFXIV Collect's outfits API and the online store's list (DataGen, offline).</summary>
public static class SourceMetadataBuilder
{
    public const string MogStationLabel = "Mog Station";

    public static SourceParseResult FromFfxivCollect(string? outfitsJson, IReadOnlySet<uint> mogStationItemIds)
    {
        ArgumentNullException.ThrowIfNull(mogStationItemIds);
        var diagnostics = new List<string>();
        var result = new Dictionary<uint, IReadOnlyList<SetSource>>();
        try
        {
            using var doc = JsonDocument.Parse(outfitsJson ?? string.Empty);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("results", out var results)
                || results.ValueKind != JsonValueKind.Array)
            {
                diagnostics.Add("'results' array not found.");
                return new SourceParseResult(SourceMetadata.Empty, diagnostics);
            }

            foreach (var outfit in results.EnumerateArray())
            {
                if (outfit.ValueKind != JsonValueKind.Object || !TryGetSetId(outfit, out var setId))
                {
                    diagnostics.Add($"Skipped outfit without a valid id: {Truncate(outfit.GetRawText())}");
                    continue;
                }

                var sources = outfit.TryGetProperty("sources", out var s) && s.ValueKind == JsonValueKind.Array
                    ? SourceMetadataSerializer.ReadSources(s, "type", "text")
                    : [];

                if (!sources.Exists(SourceCategories.IsPremium) && PieceIds(outfit).Any(mogStationItemIds.Contains))
                {
                    sources.Add(new SetSource(SourceCategories.Premium, MogStationLabel));
                }

                if (sources.Count > 0)
                {
                    result[setId] = sources;
                }
            }
        }
        catch (JsonException e)
        {
            diagnostics.Add($"Invalid JSON: {e.Message}");
            return new SourceParseResult(SourceMetadata.Empty, diagnostics);
        }

        return new SourceParseResult(new SourceMetadata(result), diagnostics);
    }


    /// <summary>Spec F14: minions, mounts and Triple Triad cards, keyed by their sheet row (<c>id</c>, never <c>item_id</c>).</summary>
    /// <param name="keyProperty">Key of each entry: <c>id</c> (sheet row), or <c>item_id</c> for facewear (R-174).</param>
    public static SourceParseResult FromFfxivCollectCollectibles(string? json, string keyProperty = "id")
    {
        var diagnostics = new List<string>();
        var result = new Dictionary<uint, IReadOnlyList<SetSource>>();
        var seen = new HashSet<uint>();
        try
        {
            using var doc = JsonDocument.Parse(json ?? string.Empty);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("results", out var results)
                || results.ValueKind != JsonValueKind.Array)
            {
                diagnostics.Add("'results' array not found.");
                return new SourceParseResult(SourceMetadata.Empty, diagnostics);
            }

            foreach (var entry in results.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object
                    || !entry.TryGetProperty(keyProperty, out var idElement) || idElement.ValueKind != JsonValueKind.Number
                    || !idElement.TryGetUInt32(out var id) || id == 0) // R-130: "id" only
                {
                    diagnostics.Add($"Skipped entry without a valid id: {Truncate(entry.GetRawText())}");
                    continue;
                }

                if (!seen.Add(id))
                {
                    diagnostics.Add($"Duplicate id {id}: first entry kept.");
                    continue;
                }

                var sources = entry.TryGetProperty("sources", out var s) && s.ValueKind == JsonValueKind.Array
                    ? SourceMetadataSerializer.ReadSources(s, "type", "text")
                    : [];
                if (sources.Count > 0)
                {
                    result[id] = sources;
                }
            }
        }
        catch (JsonException e)
        {
            diagnostics.Add($"Invalid JSON: {e.Message}");
            return new SourceParseResult(SourceMetadata.Empty, diagnostics);
        }

        return new SourceParseResult(new SourceMetadata(result), diagnostics);
    }

    private static bool TryGetSetId(JsonElement outfit, out uint setId)
    {
        foreach (var name in (ReadOnlySpan<string>)["item_id", "id"])
        {
            if (outfit.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
                && value.TryGetUInt32(out setId) && setId != 0)
            {
                return true;
            }
        }

        setId = 0;
        return false;
    }

    private static IEnumerable<uint> PieceIds(JsonElement outfit)
    {
        if (!outfit.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("id", out var id)
                && id.ValueKind == JsonValueKind.Number && id.TryGetUInt32(out var value))
            {
                yield return value;
            }
        }
    }

    private static string Truncate(string text) => text.Length <= 80 ? text : text[..80] + "…";

    /// <summary>Spec R-182: English categories, localized labels where the entry is aligned.</summary>
    public static SourceMetadata Localize(SourceMetadata english, SourceMetadata localized)
    {
        ArgumentNullException.ThrowIfNull(english);
        ArgumentNullException.ThrowIfNull(localized);
        return new SourceMetadata(english.Sets.ToDictionary(kv => kv.Key, kv =>
        {
            var local = localized.For(kv.Key);
            return local.Count != kv.Value.Count
                ? kv.Value
                : (IReadOnlyList<SetSource>)[.. kv.Value.Select((s, i) => string.IsNullOrWhiteSpace(local[i].Label) ? s : s with { Label = local[i].Label.Trim() })];
        }));
    }

    /// <summary>Spec R-183: English category → localized name, learned from aligned entries (first by id wins).</summary>
    public static IReadOnlyDictionary<string, string> CategoryNames(SourceMetadata english, SourceMetadata localized)
    {
        ArgumentNullException.ThrowIfNull(english);
        ArgumentNullException.ThrowIfNull(localized);
        var names = new Dictionary<string, string>(SourceCategories.Comparer);
        foreach (var (id, sources) in english.Sets.OrderBy(kv => kv.Key))
        {
            var local = localized.For(id);
            if (local.Count != sources.Count)
            {
                continue;
            }

            for (var i = 0; i < sources.Count; i++)
            {
                var name = local[i].Category.Trim();
                if (name.Length > 0)
                {
                    names.TryAdd(sources[i].Category, name);
                }
            }
        }

        return names;
    }
}

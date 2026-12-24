using System.Globalization;
using System.Text.Json;

namespace CollectionTracker.Core.Sources;

/// <summary>Spec F7: embedded JSON format. Parsing never throws (R-60).</summary>
public static class SourceMetadataSerializer
{
    public const int CurrentVersion = 1;

    public static SourceParseResult Parse(string? json)
    {
        var diagnostics = new List<string>();
        if (string.IsNullOrWhiteSpace(json))
        {
            return Fail(diagnostics, "Empty document.");
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Fail(diagnostics, "Root is not an object.");
            }

            if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt32(out var v) || v != CurrentVersion)
            {
                return Fail(diagnostics, $"Unsupported or missing version (expected {CurrentVersion})."); // R-64
            }

            if (!root.TryGetProperty("sets", out var sets) || sets.ValueKind != JsonValueKind.Object)
            {
                return Fail(diagnostics, "'sets' is not an object.");
            }

            var result = new Dictionary<uint, IReadOnlyList<SetSource>>();
            foreach (var property in sets.EnumerateObject())
            {
                if (!TryParseSetId(property.Name, out var setId)) // R-61
                {
                    diagnostics.Add($"Invalid set id '{property.Name}'.");
                    continue;
                }

                if (property.Value.ValueKind != JsonValueKind.Array)
                {
                    diagnostics.Add($"Set {setId}: sources are not an array.");
                    continue;
                }

                var sources = ReadSources(property.Value, "category", "label");
                if (sources.Count > 0)
                {
                    result[setId] = sources;
                }
            }

            return new SourceParseResult(new SourceMetadata(result), diagnostics);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException)
        {
            return Fail(diagnostics, $"Invalid JSON: {e.Message}");
        }
    }

    public static string Serialize(SourceMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", CurrentVersion);
            writer.WriteStartObject("sets");
            foreach (var (setId, sources) in metadata.Sets.OrderBy(kv => kv.Key))
            {
                writer.WriteStartArray(setId.ToString(CultureInfo.InvariantCulture));
                foreach (var source in sources)
                {
                    writer.WriteStartObject();
                    writer.WriteString("category", source.Category);
                    writer.WriteString("label", source.Label);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Strict: digits only, no sign/space/decimal, fits in uint, non-zero.</summary>
    internal static bool TryParseSetId(string text, out uint setId)
        => uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out setId) && setId != 0;

    /// <summary>R-62: sources need a non-blank string category; a missing/non-string label becomes "".</summary>
    internal static List<SetSource> ReadSources(JsonElement array, string categoryName, string labelName)
    {
        var sources = new List<SetSource>();
        foreach (var element in array.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object
                || !element.TryGetProperty(categoryName, out var category)
                || category.ValueKind != JsonValueKind.String
                || category.GetString() is not { } c
                || string.IsNullOrWhiteSpace(c))
            {
                continue;
            }

            var label = element.TryGetProperty(labelName, out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() ?? string.Empty : string.Empty;
            sources.Add(new SetSource(c, label));
        }

        return sources;
    }

    private static SourceParseResult Fail(List<string> diagnostics, string message)
    {
        diagnostics.Add(message);
        return new SourceParseResult(SourceMetadata.Empty, diagnostics);
    }

    /// <summary>Spec R-183: <c>{"version": 1, "names": {"Premium": "Boutique"}}</c>.</summary>
    private static readonly JsonSerializerOptions IndentedNames = new() { WriteIndented = true };

    public static string SerializeCategoryNames(IReadOnlyDictionary<string, string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        var sorted = new SortedDictionary<string, string>(names.ToDictionary(kv => kv.Key, kv => kv.Value), StringComparer.Ordinal);
        return JsonSerializer.Serialize(new Dictionary<string, object> { ["version"] = 1, ["names"] = sorted }, IndentedNames);
    }

    /// <summary>Never throws; invalid documents or entries give nothing.</summary>
    public static IReadOnlyDictionary<string, string> ParseCategoryNames(string? json)
    {
        var result = new Dictionary<string, string>(SourceCategories.Comparer);
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt32(out var v) || v != 1
                || !root.TryGetProperty("names", out var names) || names.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (var property in names.EnumerateObject())
            {
                if (property.Name.Trim().Length > 0 && property.Value.ValueKind == JsonValueKind.String
                    && property.Value.GetString() is { } name && name.Trim().Length > 0)
                {
                    result.TryAdd(property.Name, name.Trim());
                }
            }
        }
        catch (JsonException)
        {
            result.Clear();
        }

        return result;
    }
}

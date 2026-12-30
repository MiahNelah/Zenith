using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zenith.Core.Collectibles;

/// <summary>R-2260: an unreal trial, as the game described it while it was the current one.</summary>
/// <param name="Instance">Its InstanceContent row.</param>
/// <param name="Duty">Its ContentFinderCondition row.</param>
/// <param name="Names">By language: en, fr, de, ja.</param>
/// <param name="GameVersion">That of the game when it was first seen.</param>
public sealed record UnrealTrial(uint Instance, uint Duty, uint Territory, uint Image, int Level, int Expansion, IReadOnlyDictionary<string, string> Names, DateOnly FirstSeen, string GameVersion)
{
    [JsonIgnore]
    public string EnglishName => Names?.GetValueOrDefault("en") ?? string.Empty;

    /// <summary>The game may use an instance again for another trial: the number alone does not tell which one it is.</summary>
    [JsonIgnore]
    public string Key => $"{Instance}:{EnglishName.ToUpperInvariant()}";
}

/// <summary>Spec F237: the unreal trials seen so far: the game only knows the current one.</summary>
public static class UnrealTrials
{
    private static readonly JsonSerializerOptions Written = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <returns>The same list when nothing is new. Nothing is ever taken out.</returns>
    public static IReadOnlyList<UnrealTrial> With(IReadOnlyList<UnrealTrial> known, IEnumerable<UnrealTrial> current)
    {
        ArgumentNullException.ThrowIfNull(known);
        ArgumentNullException.ThrowIfNull(current);
        var added = current.Where(c => c.Instance != 0 && c.EnglishName.Length > 0 && known.All(k => k.Key != c.Key)).ToList();
        return added.Count == 0 ? known : [.. known, .. added];
    }

    public static string Serialize(IReadOnlyList<UnrealTrial> trials) => JsonSerializer.Serialize(trials, Written);

    /// <returns>Null for a text that is not such a list.</returns>
    public static IReadOnlyList<UnrealTrial>? TryRead(string text) => Read<List<UnrealTrial>>(text) is { } read && read.All(t => t is { Names: not null }) ? read : null;

    public static string SerializeDone(IEnumerable<string> keys) => JsonSerializer.Serialize(keys.Order(StringComparer.Ordinal), Written);

    /// <summary>R-2261: the keys of those a character has completed.</summary>
    public static HashSet<string>? TryReadDone(string text) => Read<HashSet<string>>(text);

    private static T? Read<T>(string text)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

using System.Globalization;
using System.Text.RegularExpressions;
using CollectionTracker.Core.Collectibles;

namespace CollectionTracker.Core.Sources;

/// <summary>Spec R-706: places written at the end of a community text, "Morbol - Mor Dhona (15, 14)".</summary>
public static partial class PlaceTexts
{
    private const string Separator = " - ";

    /// <summary>The text without its coordinates; zone null when it has none.</summary>
    public static (string Text, string? Zone, double X, double Y) Split(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (Written().Match(text) is not { Success: true } at)
        {
            return (text, null, 0, 0);
        }

        var shown = text[..at.Index].TrimEnd();
        var cut = shown.LastIndexOf(Separator, StringComparison.Ordinal);
        return (shown, (cut < 0 ? shown : shown[(cut + Separator.Length)..]).Trim(), Number(at.Groups[1]), Number(at.Groups[2]));
    }

    /// <summary>A zone name whatever its case and its article, with the slips of the community's texts put right.</summary>
    public static string Key(string zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var key = Article().Replace(zone.Trim().Replace('’', '\'').ToUpperInvariant(), string.Empty);
        return key switch
        {
            "WESERN LA NOSCEA" => "WESTERN LA NOSCEA",
            "MER DES NUAGES" => "SEA OF CLOUDS",
            _ => key,
        };
    }

    /// <param name="find">The place of a zone key and its coordinates, null when unknown.</param>
    public static SourceMetadata Locate(SourceMetadata sources, Func<string, double, double, QuestPlace?> find)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(find);
        SetSource Located(SetSource source)
            => Split(source.Label) is { Zone: { } zone } at ? source with { Label = at.Text, Place = find(Key(zone), at.X, at.Y) } : source;
        return new SourceMetadata(sources.Sets.ToDictionary(s => s.Key, s => (IReadOnlyList<SetSource>)[.. s.Value.Select(Located)]));
    }

    private static double Number(Group group) => double.Parse(group.ValueSpan, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"(?<=\S)\s*\(\s*([0-9]{1,2}(?:\.[0-9]+)?)\s*,\s*([0-9]{1,2}(?:\.[0-9]+)?)\s*\)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex Written();

    [GeneratedRegex(@"^(THE |LES |LE |LA |L'|DAS |DER |DIE )", RegexOptions.CultureInvariant)]
    private static partial Regex Article();
}

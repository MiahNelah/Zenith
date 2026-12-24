using System.Globalization;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1191: the spots of one zone.</summary>
public sealed record SpotZone(string Name, uint Map, IReadOnlyList<SpotMark> Spots)
{
    /// <summary>R-1252: every spot, before the closest ones were put together.</summary>
    public IReadOnlyList<SpotMark> All { get; init; } = Spots;
}

/// <summary>Spec F117: where the coffer of a treasure map may be.</summary>
public static class TreasureMaps
{
    /// <summary>R-1190: every spot, by zone, in the order of the game.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(string name, IEnumerable<QuestPlace> spots, Language language)
    {
        ArgumentNullException.ThrowIfNull(spots);
        return
        [
            new QuestInfoRow(name) { IsHeader = true },
            .. spots.Where(s => s.Map != 0).GroupBy(s => s.Map).SelectMany(z => z.Distinct().Select(s => new QuestInfoRow(string.Empty, Coordinates(s, language)) { Place = s }).Prepend(new QuestInfoRow(z.First().Zone?.Trim() ?? string.Empty) { IsHeader = true })),
        ];
    }

    /// <summary>R-1191.</summary>
    public static IReadOnlyList<SpotZone> Zones(IEnumerable<QuestInfoRow> rows) => SpotMap.Zones(rows);

    /// <summary>R-1242: item of the map → the treasure dungeons (ContentFinderCondition) its portal may lead to. Not in the game's files.</summary>
    public static IReadOnlyDictionary<uint, IReadOnlyList<uint>> Portals { get; } = new Dictionary<uint, IReadOnlyList<uint>>
    {
        [12243] = [179], // dragonskin: Aquapolis
        [17836] = [268], // gazelleskin: Lost Canals of Uznair
        [19770] = [276], // thief's map: Hidden Canals of Uznair
        [24794] = [268, 586], // seemingly special: Lost Canals, Shifting Altars
        [26745] = [688], // zonureskin: Dungeons of Lyhe Ghiah
        [33328] = [688, 745], // ostensibly special: Dungeons, Shifting Oubliettes
        [36612] = [819], // kumbhiraskin: Excitatron 6000
        [39591] = [909], // ophiotauroskin: Shifting Gymnasion Agonon
        [39593] = [819],
        [39918] = [909],
        [43557] = [993], // br'aaxskin: Cenote Ja Ja Gural
        [44349] = [993],
        [46185] = [1060], // gargantuaskin: Vault Oneiron
    };

    /// <summary>R-1242: whether a source ("Vieille carte en peau de smilodon/glaucus") names this map: it has a word that no other map has.</summary>
    public static bool Names(string? source, string map, IEnumerable<string> maps)
    {
        ArgumentNullException.ThrowIfNull(maps);
        var others = maps.Where(m => m != map).SelectMany(Words).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var own = Words(map).Where(w => !others.Contains(w)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Words(source ?? string.Empty).Any(own.Contains);
    }

    private static IEnumerable<string> Words(string text)
        => text.Split([' ', '/', '-', '\'', '’', '(', ')', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(w => w.Length > 2);

    public static string Coordinates(QuestPlace spot, Language language)
    {
        ArgumentNullException.ThrowIfNull(spot);
        var (x, y) = spot.Coordinates;
        string Tenth(double value) => value.ToString("0.0", CultureInfo.InvariantCulture) is var text && language is Language.French or Language.German ? text.Replace('.', ',') : text;
        return $"X : {Tenth(x)}   Y : {Tenth(y)}";
    }

    /// <summary>R-1191: where a mark goes on an image of this side, its middle on the spot, never out of the image.</summary>
    public static (float X, float Y) Mark(QuestPlace spot, float side, float mark) => MapView.Whole.Mark(spot, side, mark) ?? default;

    /// <summary>The game's image of a map, null without one. <paramref name="id"/>: Map.Id, "f1f1/00".</summary>
    public static string? Image(string? id)
        => id?.Trim() is { Length: > 0 } map && map.Count(c => c == '/') == 1 && map.All(c => char.IsAsciiLetterOrDigit(c) || c == '/') && map[0] != '/' && map[^1] != '/'
            ? $"ui/map/{map}/{map.Replace("/", string.Empty, StringComparison.Ordinal)}_m.tex"
            : null;
}

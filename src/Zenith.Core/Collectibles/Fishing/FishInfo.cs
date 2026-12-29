using System.Globalization;
using Zenith.Core.Localization;

namespace Zenith.Core.Collectibles;

/// <summary>R-730: a fish of the log in front of the character.</summary>
public sealed record FishFacts(LootItem Fish, FishGuide? Guide)
{
    public RecipeNeed? Book { get; init; }

    /// <summary>R-774: where to catch it.</summary>
    public IReadOnlyList<Origin> Spots { get; init; } = [];
}

/// <summary>R-1211, R-1212: the time, and the weathers of the zones where the fish is.</summary>
public sealed record FishSky(DateTimeOffset Now, double Notice, IReadOnlyList<IReadOnlyList<WeatherChance>> Zones)
{
    /// <summary>R-2131: the weather the game shows, when there is only the zone of the character.</summary>
    public uint? Shown { get; init; }

    public HoursState Hours(FishGuide guide)
    {
        ArgumentNullException.ThrowIfNull(guide);
        return guide.Hours is { } hours ? EorzeaClock.StateAt(EorzeaClock.Minute(Now), hours.From % 1440, hours.To % 1440, Notice) : HoursState.Closed;
    }

    public HoursState Weather(IReadOnlyList<uint> wanted, int earlier = 0)
        => wanted.Count == 0 ? HoursState.Closed : EorzeaWeather.Best(Zones.Select(z => EorzeaWeather.StateAt(z, wanted, Now, Notice, earlier, Shown)));

    /// <summary>Changes when a line has to change its colour.</summary>
    public int Key(FishGuide guide)
    {
        ArgumentNullException.ThrowIfNull(guide);
        return ((((int)Hours(guide) * 3) + (int)Weather(guide.Weather)) * 3) + (int)Weather(guide.WeatherBefore, 1);
    }
}

/// <summary>R-732: the names of the game, in the client's language.</summary>
public sealed record FishNames(Func<uint, LootItem?> Item, Func<uint, bool> InLog, Func<uint, string?> Weather, Func<uint, (string Name, uint Icon)?> Action)
{
    public string? Intuition { get; init; }
}

/// <summary>Spec F71.</summary>
public static class FishInfo
{
    private const uint PowerfulHookset = 4103; // Action
    private const uint PrecisionHookset = 4179;
    private const uint Snagging = 4100;
    private const uint SurfaceSlap = 4595;
    private const int Day = 1440;

    private static readonly Text[] Sizes = [Text.FishSmall, Text.FishAverage, Text.FishLarge];
    private static readonly Text[] Speeds = [Text.FishVerySlow, Text.FishSlow, Text.FishAverage, Text.FishFast, Text.FishVeryFast];

    public static IReadOnlyList<QuestInfoRow> Rows(FishFacts fish, FishNames names, Language language, FishSky? sky = null)
    {
        ArgumentNullException.ThrowIfNull(fish);
        ArgumentNullException.ThrowIfNull(names);
        var guide = fish.Guide ?? new FishGuide();
        var rows = new List<QuestInfoRow>
        {
            new(fish.Fish.Name) { IsHeader = true },
        };
        void Section(string title, IEnumerable<QuestInfoRow> lines)
        {
            var all = lines.ToList();
            if (all.Count > 0)
            {
                rows.Add(new QuestInfoRow(title) { IsHeader = true });
                rows.AddRange(all);
            }
        }

        rows.AddRange(Method(guide, names, language)); // R-833
        Section(Loc.Get(language, Text.InfoConditions), Conditions(fish, guide, names, language, sky));
        Section(
            guide.Intuition > 0 && names.Intuition is { Length: > 0 } intuition ? $"{Loc.Get(language, Text.FishBefore)} ({intuition} {Clock(guide.Intuition)})" : Loc.Get(language, Text.FishBefore),
            QuestInfo.Counted([.. Before(guide, names, language)], language));
        var spots = fish.Spots.Where(s => !string.IsNullOrWhiteSpace(s.Text)).DistinctBy(s => (s.Text, s.Second, s.Third)).ToList();
        if (spots.Count > 0)
        {
            rows.AddRange(Origins.Table(Loc.Get(language, Text.FishSpots), OriginKind.Fishing, [.. spots.Select(s => (s, new QuestInfoRow(string.Empty, s.Text) { Place = s.Place, Scrolls = true, Compact = true }))], language)); // R-774, R-802, R-851
        }

        return rows;
    }

    /// <summary>R-731.</summary>
    private static IEnumerable<QuestInfoRow> Conditions(FishFacts fish, FishGuide guide, FishNames names, Language language, FishSky? sky)
    {
        QuestInfoRow Row(Text label, string value, HoursState? now = null) => new(Loc.Get(language, label), value) { Met = now == HoursState.Open ? true : null, Near = now == HoursState.Soon };
        if (fish.Book is { } book)
        {
            yield return book.On(Row(Text.RecipeBook, book.Name));
        }

        if (guide.Hours is { } hours)
        {
            yield return Row(Text.FishHours, $"{Clock(hours.From % Day)}–{Clock(hours.To % Day)}", sky?.Hours(guide));
        }

        var weather = Weathers(guide.Weather, names);
        var before = Weathers(guide.WeatherBefore, names);
        if (weather.Length > 0)
        {
            yield return Row(Text.FishWeather, weather, sky?.Weather(guide.Weather));
        }

        if (before.Length > 0)
        {
            yield return Row(Text.FishWeatherBefore, before, sky?.Weather(guide.WeatherBefore, 1));
        }

        if (guide.Voyage is not (VoyageTimes.None or VoyageTimes.All))
        {
            yield return Row(
                Text.FishVoyage,
                string.Join(", ", new[] { (VoyageTimes.Day, Text.FishDay), (VoyageTimes.Sunset, Text.FishSunset), (VoyageTimes.Night, Text.FishNight) }.Where(t => guide.Voyage.HasFlag(t.Item1)).Select(t => Loc.Get(language, t.Item2))));
        }
    }

    /// <summary>R-732.</summary>
    private static IEnumerable<QuestInfoRow> Method(FishGuide guide, FishNames names, Language language)
    {
        QuestInfoRow Row(Text label, Text value) => new(Loc.Get(language, label), Loc.Get(language, value));
        QuestInfoRow? Action(Text label, uint id) => names.Action(id) is { } action ? new QuestInfoRow(Loc.Get(language, label), action.Name) { Icon = action.Icon, ActionId = id } : null;
        IEnumerable<QuestInfoRow?> All()
        {
            yield return Fish(guide.Bait, names) is { } bait ? bait with { Label = Loc.Get(language, Text.FishBait) } : null;
            foreach (var mooch in guide.Mooches)
            {
                yield return Fish(mooch, names) is { } step ? step with { Label = Loc.Get(language, Text.FishMooch) } : null;
            }

            yield return guide.Bite switch
            {
                FishBite.Weak => Row(Text.FishBite, Text.FishBiteWeak),
                FishBite.Strong => Row(Text.FishBite, Text.FishBiteStrong),
                FishBite.Legendary => Row(Text.FishBite, Text.FishBiteLegendary),
                _ => null,
            };
            yield return guide.Hook switch
            {
                FishHook.Precise => Action(Text.FishHook, PrecisionHookset),
                FishHook.Powerful => Action(Text.FishHook, PowerfulHookset),
                _ => null,
            };
            yield return guide.Lure == 0 ? null : Action(Text.FishTechnique, guide.Lure);
            yield return guide.Snagging ? Action(Text.FishTechnique, Snagging) : null;
            yield return guide.Slap != 0 && names.Item(guide.Slap) is { } other && Action(Text.FishTechnique, SurfaceSlap) is { } slap ? slap with { Value = $"{slap.Value} ({other.Name})" } : null;
            yield return guide.Size is >= 1 and <= 3 ? Row(Text.FishSize, Sizes[guide.Size - 1]) : null;
            yield return guide.Speed is >= 1 and <= 5 ? Row(Text.FishSpeed, Speeds[guide.Speed - 1]) : null;
        }

        return All().OfType<QuestInfoRow>();
    }

    /// <summary>R-733.</summary>
    private static IEnumerable<(QuestInfoRow Row, int Count)> Before(FishGuide guide, FishNames names, Language language)
    {
        foreach (var before in guide.Before)
        {
            if (Fish(before.Item, names) is { } row)
            {
                yield return (before.SameNode ? row with { Value = $"{row.Value} ({Loc.Get(language, Text.FishSameNode)})" } : row, before.Count);
            }
        }
    }

    /// <summary>A fish of the log leads to its page, anything else to its item.</summary>
    private static QuestInfoRow? Fish(uint item, FishNames names)
        => item != 0 && names.Item(item) is { } found
            ? Loot.Line(found) with { Inside = InfoPages.Of(item, names.InLog) }
            : null;

    private static string Weathers(IEnumerable<uint> weathers, FishNames names)
        => string.Join(", ", weathers.Select(names.Weather).Where(w => !string.IsNullOrWhiteSpace(w)).Distinct(StringComparer.Ordinal));

    /// <summary>Minutes as hours, or seconds as minutes.</summary>
    private static string Clock(int value) => string.Create(CultureInfo.InvariantCulture, $"{value / 60}:{value % 60:00}");
}

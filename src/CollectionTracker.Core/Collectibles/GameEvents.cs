using System.Globalization;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1332: what the game says of a festival, by its quests. <see cref="Icon"/>: its emblem, 0 for none. <see cref="Genre"/>: their title in the journal, null when they have several.</summary>
public sealed record FestivalQuests(string? Genre, uint Icon, IReadOnlyList<NpcQuest> Quests);

/// <summary>R-1332: a run of an event.</summary>
public sealed record EventRow(uint Id, string Name, string Type, uint Icon, EventPeriod Period);

public sealed record EventCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyList<Facet> Facets, IReadOnlyDictionary<uint, EventRow> Details, IReadOnlyDictionary<uint, FestivalQuests> Festivals, EventCalendar Calendar);

/// <summary>Spec F131: every run of every event, the last one first.</summary>
public static class GameEvents
{
    public const string Seasonal = "Seasonal";
    public const string Collaboration = "Collaboration";
    public const string Treasure = "Treasure Trove";
    public const string YearFacet = "event.year";

    private const int FirstVersion = 2013; // before it, only the game's own events

    private static readonly HashSet<string> Seasons = new(StringComparer.OrdinalIgnoreCase)
    {
        "Starlight Celebration", "Heavensturn", "Valentione's Day", "Little Ladies' Day", "Hatching-tide", "The Make It Rain Campaign", "Make It Rain Campaign", "Moonfire Faire", "The Rising", "Rising", "All Saints' Wake",
        "Valentione's and Little Ladies' Day", "Little Ladies' Day & Hatching-tide",
    };

    public static IReadOnlyDictionary<string, Text> Labels { get; } = new Dictionary<string, Text> { [Seasonal] = Text.EventSeasonal, [Collaboration] = Text.EventCollaboration, [Treasure] = Text.EventTreasure };

    private static string TypeOf(EventPeriod run)
        => run.Name.StartsWith(EventCalendar.TreasureTrove, StringComparison.OrdinalIgnoreCase) ? Treasure
            : run.Start.Year < FirstVersion || Seasons.Contains(EventCalendar.NameOnly(run.Name)) ? Seasonal : Collaboration;

    /// <param name="festivals">By row of the game.</param>
    /// <param name="iconOf">For the runs without emblem.</param>
    public static EventCatalog Build(EventCalendar calendar, IReadOnlyDictionary<uint, FestivalQuests> festivals, Func<EventPeriod, uint> iconOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(festivals);
        ArgumentNullException.ThrowIfNull(iconOf);

        // The journal names the events of the seasons, and only tells that the others come from elsewhere.
        var genres = calendar.Periods.Where(p => TypeOf(p) == Seasonal && festivals.GetValueOrDefault(p.Festival)?.Genre is { Length: > 0 })
            .GroupBy(p => EventCalendar.NameOnly(p.Name), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(p => festivals[p.Festival]).GroupBy(f => f.Genre).OrderByDescending(f => f.Count()).First().First(), StringComparer.OrdinalIgnoreCase);

        string NameOf(EventPeriod run)
        {
            var plain = EventCalendar.NameOnly(run.Name);
            var year = run.Name[plain.Length..];
            return language == Language.English ? run.Name
                : genres.TryGetValue(plain, out var season) ? season.Genre + year
                : TypeOf(run) == Treasure ? $"{Loc.Get(language, Text.EventTreasure)}{TitleOf(plain)}{year}"
                : festivals.GetValueOrDefault(run.Festival)?.Quests is [var quest, ..] ? quest.Name + year
                : run.Name;
        }

        static string TitleOf(string plain) => plain.IndexOfAny([':', '-']) is >= 0 and var at ? $" - {plain[(at + 1)..].Trim()}" : string.Empty;

        var all = calendar.Periods.Where(p => calendar.IdOf(p) != 0).DistinctBy(calendar.IdOf)
            .Select(p => new EventRow(calendar.IdOf(p), NameOf(p), TypeOf(p), festivals.GetValueOrDefault(p.Festival)?.Icon is > 0 and var own ? own : genres.GetValueOrDefault(EventCalendar.NameOnly(p.Name))?.Icon is > 0 and var season ? season : iconOf(p), p))
            .OrderByDescending(e => e.Period.Start).ThenBy(e => e.Id).ToList();
        IReadOnlyList<string> Year(EventRow e) => [e.Period.Start.Year.ToString(CultureInfo.InvariantCulture)];
        return new EventCatalog(
            [.. all.Select((e, i) => new RawCollectible(e.Id, e.Name, e.Icon, i + 1))],
            new SourceMetadata(all.ToDictionary(e => e.Id, e => (IReadOnlyList<SetSource>)[new SetSource(e.Type, Dates(e.Period, language)) { Facts = new SourceFacts { Type = Dates(e.Period, language) } }])),
            [
                new Facet(FacetBuilder.TypeFacet, Text.FacetType, [.. Labels.Where(l => all.Exists(e => e.Type == l.Key)).Select(l => new FacetOption(l.Key, Loc.Get(language, l.Value)))], all.ToDictionary(e => e.Id, e => (IReadOnlyList<string>)[e.Type])) { GroupOnly = true },
                new Facet(YearFacet, Text.EventYear, [.. all.SelectMany(Year).Distinct().Select(y => new FacetOption(y, y))], all.ToDictionary(e => e.Id, Year)),
            ],
            all.ToDictionary(e => e.Id),
            festivals,
            calendar);
    }

    /// <summary>R-1332: width over height of an emblem; 1 for any other icon.</summary>
    public static float Shape(uint icon) => icon is > 80100 and < 80200 ? 136f / 168f : 1f;

    public static InfoTarget Page(uint id) => new(InfoKind.Event, id, CollectibleKind.Event);

    public static string Dates(EventPeriod run, Language language)
    {
        ArgumentNullException.ThrowIfNull(run);
        return $"{Day(run.Start, language)} - {(run.End is { } end ? Day(end, language) : "?")}";
    }

    private static string Day(DateOnly day, Language language)
        => day.ToString(language switch { Language.French => "dd/MM/yyyy", Language.German => "dd.MM.yyyy", Language.Japanese => "yyyy/MM/dd", _ => "d MMM yyyy" }, CultureInfo.InvariantCulture);

    /// <summary>R-1333: what stays at the top.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(EventRow run, DateOnly today, Language language)
    {
        ArgumentNullException.ThrowIfNull(run);
        var state = today < run.Period.Start ? Text.EventComing : run.Period.End is not { } end ? (Text?)null : today > end ? Text.EventOver : Text.EventNow;
        return
        [
            new QuestInfoRow(Loc.Get(language, Text.FacetType), Loc.Get(language, Labels[run.Type])),
            new QuestInfoRow(Loc.Get(language, Text.EventDates), Dates(run.Period, language)),
            .. state is { } known ? (QuestInfoRow[])[new QuestInfoRow(Loc.Get(language, Text.EventState), Loc.Get(language, known)) { Met = known == Text.EventNow ? true : null, Near = known == Text.EventComing }] : [],
        ];
    }

    /// <summary>R-1333: its quests, what the collections say of it, then its other runs.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(
        EventRow run, EventCatalog catalog, IReadOnlyList<(string Title, IReadOnlyList<QuestInfoRow> Rows)> rewards, Func<uint, QuestState?> stateOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(rewards);
        ArgumentNullException.ThrowIfNull(stateOf);
        var name = EventCalendar.NameOnly(run.Period.Name);
        return Areas.Sections(
            run.Name,
            [
                (Loc.Get(language, Text.TabQuests), (IReadOnlyList<QuestInfoRow>)[.. (catalog.Festivals.GetValueOrDefault(run.Period.Festival)?.Quests ?? []).Select(q => (Quest: q, State: stateOf(q.Id)))
                    .Select(q => new QuestInfoRow(string.Empty, q.Quest.Name) { Quest = q.Quest.Id, Icon = q.Quest.Icon, Status = q.State?.Status, StatusText = q.State?.Text })]),
                .. rewards,
                (Loc.Get(language, Text.EventOthers), (IReadOnlyList<QuestInfoRow>)[.. catalog.Details.Values
                    .Where(e => e.Id != run.Id && (run.Type == Treasure ? e.Type == Treasure : string.Equals(EventCalendar.NameOnly(e.Period.Name), name, StringComparison.OrdinalIgnoreCase)))
                    .OrderByDescending(e => e.Period.Start).Select(e => new QuestInfoRow(string.Empty, e.Name) { Icon = e.Icon, Inside = Page(e.Id), Tooltip = Dates(e.Period, language) })]),
            ]);
    }
}

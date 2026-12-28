using System.Globalization;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

/// <summary>R-1332: what the game says of a festival, by its quests. <see cref="Icon"/>: its emblem, 0 for none. <see cref="Genre"/>: their title in the journal, null when they have several.</summary>
public sealed record FestivalQuests(string? Genre, uint Icon, IReadOnlyList<NpcQuest> Quests)
{
    /// <summary>R-1820: the pictures of the quests, 0 for none.</summary>
    public IReadOnlyList<uint> Pictures { get; init; } = [];
}

/// <summary>R-1332: a run of an event.</summary>
public sealed record EventRow(uint Id, string Name, string Type, uint Icon, EventPeriod Period);

/// <summary>R-1368: every run of an event, the last one first. <see cref="Id"/>: that of the first one, which another run does not change.</summary>
public sealed record EventLine(uint Id, string Name, string Type, uint Icon, IReadOnlyList<EventRow> Runs);

/// <param name="Lines">By line.</param>
public sealed record EventCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyList<Facet> Facets, IReadOnlyDictionary<uint, EventLine> Lines, IReadOnlyDictionary<uint, FestivalQuests> Festivals, EventCalendar Calendar)
{
    private readonly Dictionary<uint, EventLine> byRun = Lines.Values.SelectMany(l => l.Runs.Select(r => (r.Id, Line: l))).ToDictionary(r => r.Id, r => r.Line);

    /// <summary>R-1370: the page of a run, null when no line has it.</summary>
    public InfoTarget? PageOf(uint run) => byRun.TryGetValue(run, out var line) ? GameEvents.Page(line.Id) with { Part = (int)run } : null;

    /// <summary>R-1370: what a page shows: the run it names, else the last one; null for an unknown event.</summary>
    public (EventLine Line, EventRow Run)? Shown(InfoTarget page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return Lines.TryGetValue(page.Id, out var line) ? (line, line.Runs.FirstOrDefault(r => r.Id == page.Part) ?? line.Runs[0]) : null;
    }
}

/// <summary>Specs F131 and F141: every event with its runs, the last one held first.</summary>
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
            .GroupBy(p => EventCalendar.EventOf(p.Name), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(p => festivals[p.Festival]).GroupBy(f => f.Genre).OrderByDescending(f => f.Count()).First().First(), StringComparer.OrdinalIgnoreCase);

        // R-1368: the name that the game gives to one of its runs is that of all.
        string NameOf(string key, IReadOnlyList<EventPeriod> runs)
            => key == EventCalendar.TreasureTrove ? Loc.Get(language, Text.EventTreasure)
                : language == Language.English ? EventCalendar.NameOnly(runs[0].Name)
                : genres.TryGetValue(key, out var season) ? season.Genre!
                : runs.Select(r => festivals.GetValueOrDefault(r.Festival)?.Quests is [var quest, ..] ? quest.Name : null).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? EventCalendar.NameOnly(runs[0].Name);

        uint IconOf(EventPeriod run)
            => festivals.GetValueOrDefault(run.Festival)?.Icon is > 0 and var own ? own : genres.GetValueOrDefault(EventCalendar.EventOf(run.Name))?.Icon is > 0 and var season ? season : iconOf(run);

        var all = calendar.Periods.Where(p => calendar.IdOf(p) != 0).DistinctBy(calendar.IdOf).OrderByDescending(p => p.Start).ThenByDescending(calendar.IdOf)
            .GroupBy(p => EventCalendar.EventOf(p.Name), StringComparer.OrdinalIgnoreCase).Select(g => (Name: NameOf(g.Key, [.. g]), Runs: g.ToList()))
            .GroupBy(g => g.Name, StringComparer.OrdinalIgnoreCase) // two names of the calendar may be one for the game
            .Select(g => (Name: g.Key, Runs: g.SelectMany(e => e.Runs).OrderByDescending(p => p.Start).ThenByDescending(calendar.IdOf).ToList()))
            .Select(g => new EventLine(calendar.IdOf(g.Runs[^1]), g.Name, TypeOf(g.Runs[0]), IconOf(g.Runs[0]), [.. g.Runs.Select(p => new EventRow(calendar.IdOf(p), g.Name, TypeOf(g.Runs[0]), IconOf(p), p))]))
            .OrderByDescending(e => e.Runs[0].Period.Start).ThenBy(e => e.Id).ToList();
        static IReadOnlyList<string> YearsOf(EventLine e) => [.. e.Runs.Select(r => EventCalendar.YearOf(r.Period)).Distinct().OrderDescending().Select(y => y.ToString(CultureInfo.InvariantCulture))];
        return new EventCatalog(
            [.. all.Select((e, i) => new RawCollectible(e.Id, e.Name, e.Icon, i + 1))],
            new SourceMetadata(all.ToDictionary(e => e.Id, e => (IReadOnlyList<SetSource>)[new SetSource(e.Type, Dates(e.Runs[0].Period, language)) { Facts = FactsOf(e, language) }])),
            [
                new Facet(FacetBuilder.TypeFacet, Text.FacetType, [.. Labels.Where(l => all.Exists(e => e.Type == l.Key)).Select(l => new FacetOption(l.Key, Loc.Get(language, l.Value)))], all.ToDictionary(e => e.Id, e => (IReadOnlyList<string>)[e.Type])) { GroupOnly = true },
                new Facet(YearFacet, Text.EventYear, [.. all.SelectMany(YearsOf).Distinct().OrderDescending().Select(y => new FacetOption(y, y))], all.ToDictionary(e => e.Id, YearsOf)),
            ],
            all.ToDictionary(e => e.Id),
            festivals,
            calendar);
    }

    private static SourceFacts FactsOf(EventLine line, Language language)
    {
        var years = line.Runs.Select(r => EventCalendar.YearOf(r.Period)).ToList();
        return new SourceFacts { Type = Dates(line.Runs[0].Period, language), Years = Years(years), Level = years.Max() };
    }

    /// <summary>R-1332: width over height of an emblem; 1 for any other icon.</summary>
    public static float Shape(uint icon) => icon is > 80100 and < 80200 ? 136f / 168f : 1f;

    /// <summary>R-1369: "2013-2026, 2010", the last ones first.</summary>
    public static string Years(IEnumerable<int> years)
    {
        ArgumentNullException.ThrowIfNull(years);
        var ranges = new List<(int First, int Last)>();
        foreach (var year in years.Distinct().OrderDescending())
        {
            if (ranges.Count > 0 && ranges[^1].First == year + 1)
            {
                ranges[^1] = (year, ranges[^1].Last);
            }
            else
            {
                ranges.Add((year, year));
            }
        }

        return string.Join(", ", ranges.Select(r => r.First == r.Last ? $"{r.First}" : $"{r.First}-{r.Last}"));
    }

    public static InfoTarget Page(uint id) => new(InfoKind.Event, id, CollectibleKind.Event);

    public static string Dates(EventPeriod run, Language language)
    {
        ArgumentNullException.ThrowIfNull(run);
        var first = Day(run.Start, language);
        return run.End is { } end ? $"{first} - {Day(end, language)}" : Loc.Format(language, EventCalendar.Lasts(run) ? Text.EventSince : Text.EventOpen, first); // R-1380
    }

    /// <summary>R-1370, R-1380: null when it is over.</summary>
    public static Text? StateOf(EventPeriod run, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(run);
        return today < run.Start ? Text.EventComing : run.End is { } end ? today <= end ? Text.EventNow : null : EventCalendar.Lasts(run) ? Text.EventLasting : Text.EventNow;
    }

    private static string Day(DateOnly day, Language language)
        => day.ToString(language switch { Language.French => "dd/MM/yyyy", Language.German => "dd.MM.yyyy", Language.Japanese => "yyyy/MM/dd", _ => "d MMM yyyy" }, CultureInfo.InvariantCulture);

    /// <summary>R-1430: green when every known reward of these runs is obtained, yellow when some are; null for nothing obtained or nothing known.</summary>
    public static RowStatus? Obtained(IEnumerable<(int Owned, int Total)?> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        var known = runs.OfType<(int Owned, int Total)>().Where(r => r.Total > 0).ToList();
        return known.Count == 0 || known.TrueForAll(r => r.Owned == 0) ? null : known.TrueForAll(r => r.Owned >= r.Total) ? RowStatus.Owned : RowStatus.Available;
    }

    /// <summary>R-1370: what stays at the top: the type, then every run.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(EventLine line, EventRow chosen, DateOnly today, Language language, Func<EventRow, RowStatus?>? obtained = null)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(chosen);
        QuestInfoRow Of(EventRow run)
        {
            var state = StateOf(run.Period, today);
            return new QuestInfoRow(EventCalendar.YearOf(run.Period).ToString(CultureInfo.InvariantCulture), Dates(run.Period, language) + (line.Type == Treasure ? TitleOf(run.Period) : string.Empty))
            {
                Scrolls = true,
                Compact = true,
                Tint = obtained?.Invoke(run), // R-1431
                Chosen = run.Id == chosen.Id,
                Inside = Page(line.Id) with { Part = (int)run.Id },
                Status = state switch { Text.EventNow or Text.EventLasting => RowStatus.Owned, Text.EventComing => RowStatus.Available, _ => null },
                StatusText = state is { } known ? Loc.Get(language, known) : null,
            };
        }

        return [new QuestInfoRow(Loc.Get(language, Text.FacetType), Loc.Get(language, Labels[line.Type])), .. line.Runs.Select(Of)];
    }

    /// <summary>"Moogle Treasure Trove: The Hunt for Law (2020)" → " · The Hunt for Law".</summary>
    private static string TitleOf(EventPeriod run)
        => EventCalendar.NameOnly(run.Name) is var plain && plain.IndexOfAny([':', '-']) is >= 0 and var at ? $" · {plain[(at + 1)..].Trim()}" : string.Empty;

    /// <summary>R-1370: the quests of a run and what the collections say of it.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(
        EventLine line, EventRow run, EventCatalog catalog, IReadOnlyList<(string Title, IReadOnlyList<QuestInfoRow> Rows)> rewards, Func<uint, QuestState?> stateOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(rewards);
        ArgumentNullException.ThrowIfNull(stateOf);
        IReadOnlyList<QuestInfoRow> quests = [.. (catalog.Festivals.GetValueOrDefault(run.Period.Festival)?.Quests ?? []).Select(q => (Quest: q, State: stateOf(q.Id)))
            .Select(q => new QuestInfoRow(string.Empty, q.Quest.Name) { Quest = q.Quest.Id, Icon = q.Quest.Icon, Status = q.State?.Status, StatusText = q.State?.Text })];
        return quests.Count == 0 && rewards.All(r => r.Rows.Count == 0)
            ? [new QuestInfoRow(line.Name) { IsHeader = true }, new QuestInfoRow(string.Empty, Loc.Get(language, Text.NoDetails))]
            : Areas.Sections(line.Name, [(Loc.Get(language, Text.TabQuests), quests), .. rewards]);
    }
}

using System.Globalization;
using System.Text.RegularExpressions;

namespace CollectionTracker.Core.Sources;

/// <summary>R-1160: once an event was held. <see cref="Festival"/>: its row in the game, 0 for none; <see cref="End"/>: the last day, null when it is not known or when there is none.</summary>
public sealed record EventPeriod(uint Festival, string Name, DateOnly Start, DateOnly? End);

/// <summary>Spec F114: when the events were held, which the game does not tell.</summary>
public sealed partial class EventCalendar
{
    /// <summary>Sources that name what the event was made with, not the event.</summary>
    private static readonly (string Label, string[] Events)[] Collaborations =
    [
        ("Final Fantasy XI Collaboration", ["Maiden's Rhapsody", "Burgeoning Dread", "That Old Black Magic"]),
        ("Final Fantasy XIII Collaboration", ["Lightning Strikes"]),
        ("Final Fantasy XV Collaboration", ["A Nocturne for Heroes"]),
        ("Final Fantasy XVI Collaboration", ["Path Infernal"]),
        ("Dragon Quest X Collaboration", ["Breaking Brick Mountains"]),
        ("Yo-kai Watch Collaboration", ["Yo-kai Watch: Gather One, Gather All!"]),
        ("(Fall Guys Collaboration)", ["Blunderville"]),
        ("Itinerant Moogle", ["Moogle Treasure"]),
        ("Moogle Treasure Trove Event", ["Moogle Treasure"]),
    ];

    /// <summary>R-1332: how the names of its runs start.</summary>
    public const string TreasureTrove = "Moogle Treasure";

    private static readonly HashSet<string> Lasting = new(StringComparer.OrdinalIgnoreCase) { "The Hunt for Rathalos (2018)", "GARO (2022)", "Guardian Arkveld Descends! (2025)" };

    private const uint RunsOfDay = 10;

    private readonly ILookup<uint, EventPeriod> byFestival;
    private readonly Dictionary<EventPeriod, uint> ids = [];
    private readonly Dictionary<uint, EventPeriod> byId = [];

    private EventCalendar(IReadOnlyList<EventPeriod> periods)
    {
        Periods = periods;
        byFestival = periods.Where(p => p.Festival != 0).ToLookup(p => p.Festival);
        foreach (var day in periods.Distinct().GroupBy(p => p.Start))
        {
            foreach (var (rank, run) in day.Take((int)RunsOfDay).Index())
            {
                var id = (uint)((((day.Key.Year * 100) + day.Key.Month) * 100) + day.Key.Day) * RunsOfDay + (uint)rank;
                ids[run] = id;
                byId[id] = run;
            }
        }
    }

    /// <summary>R-1380: whether what it brought is still in the game, without a last day.</summary>
    public static bool Lasts(EventPeriod run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return run.End is null && Lasting.Contains(run.Name);
    }

    public static EventCalendar Empty { get; } = new([]);

    public IReadOnlyList<EventPeriod> Periods { get; }

    /// <summary>FestivalId,Name,Start,End with a header line. Never throws: a line that says nothing is left out.</summary>
    public static EventCalendar Parse(string? csv)
    {
        var periods = new List<EventPeriod>();
        foreach (var line in (csv ?? string.Empty).Split('\n').Skip(1))
        {
            if (Fields(line.TrimEnd('\r')) is [var id, var name, var start, var end]
                && uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var festival) && name.Trim().Length > 0
                && Day(start) is { } first && (end.Length == 0 || Day(end) >= first))
            {
                periods.Add(new EventPeriod(festival, name.Trim(), first, Day(end)));
            }
        }

        return new EventCalendar(periods);
    }

    /// <summary>R-1332: of its first day, so that another line of the file changes no other; 0 for a run of another calendar.</summary>
    public uint IdOf(EventPeriod run) => ids.GetValueOrDefault(run);

    /// <summary>R-1334: the last run of the event an English source names, 0 for none.</summary>
    public uint RunOf(string? label) => Named(label).OrderByDescending(p => p.Start).Select(IdOf).FirstOrDefault();

    /// <summary>R-1334: whether two runs are of an event whose sources do not say which one.</summary>
    public bool SameEvent(uint a, uint b)
        => a != 0 && (a == b || (byId.TryGetValue(a, out var first) && byId.TryGetValue(b, out var other)
            && ((first.Festival != 0 && first.Festival == other.Festival) || (IsTrove(first) && IsTrove(other)) || Collaborations.Any(c => Made(c.Events, first) && Made(c.Events, other)))));

    private static bool IsTrove(EventPeriod run) => run.Name.StartsWith(TreasureTrove, StringComparison.OrdinalIgnoreCase);

    /// <summary>"The Rising (2024)" → "The Rising".</summary>
    public static string NameOnly(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Dated().Match(name) is { Success: true } dated ? dated.Groups[1].Value : name;
    }

    /// <summary>R-1369: the year in its name, else that of its first day.</summary>
    public static int YearOf(EventPeriod run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return Dated().Match(run.Name) is { Success: true } dated && Year().Matches(dated.Groups[2].Value) is [.., var last] ? int.Parse(last.Value, CultureInfo.InvariantCulture) : run.Start.Year;
    }

    /// <summary>R-1368: the same for the names of its runs, which may have an article.</summary>
    public static string EventOf(string name) => Base(NameOnly(name)) is var plain && plain.StartsWith(TreasureTrove, StringComparison.OrdinalIgnoreCase) ? TreasureTrove : plain;

    /// <summary>R-1161: the last day of a festival, all its runs together; null when it may still come or is not known.</summary>
    public DateOnly? LastDay(uint festival) => Last(byFestival[festival]);

    /// <summary>R-1161. <paramref name="label"/>: that of an English source, "The Rising (2024)" or "Yo-kai Watch Collaboration".</summary>
    public DateOnly? LastDay(string? label) => Last(Named(label));

    private IEnumerable<EventPeriod> Named(string? label)
    {
        var text = (label ?? string.Empty).Trim();
        if (Dated().Match(text) is { Success: true } dated)
        {
            var name = Base(dated.Groups[1].Value);
            var when = dated.Groups[2].Value;
            var years = Year().Matches(when).Select(y => y.Value).ToList();
            var month = Array.FindIndex(CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedMonthNames, m => m.Length > 0 && when.StartsWith(m, StringComparison.OrdinalIgnoreCase)) + 1;
            return Periods.Where(p => Dated().Match(p.Name) is { Success: true } known && string.Equals(Base(known.Groups[1].Value), name, StringComparison.OrdinalIgnoreCase)
                && (month > 0 ? p.Start.Month == month && years.Contains(p.Start.Year.ToString(CultureInfo.InvariantCulture)) : years.Contains(known.Groups[2].Value)));
        }

        var made = Collaborations.FirstOrDefault(c => text.Contains(c.Label, StringComparison.OrdinalIgnoreCase)).Events ?? [];
        return Periods.Where(p => Made(made, p));
    }

    private static bool Made(string[] events, EventPeriod run) => events.Any(e => Base(run.Name).StartsWith(e, StringComparison.OrdinalIgnoreCase));

    /// <summary>R-1161: the days of the events, on sources in any language. <paramref name="english"/>: the same sources, in the same order.</summary>
    public SourceMetadata Stamp(SourceMetadata sources, SourceMetadata english)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(english);
        return new SourceMetadata(sources.Sets.ToDictionary(s => s.Key, s =>
        {
            var known = english.For(s.Key);
            return known.Count != s.Value.Count || !s.Value.Any(SourceCategories.IsEvent) ? s.Value
                : (IReadOnlyList<SetSource>)[.. s.Value.Zip(known, (shown, told) => SourceCategories.IsEvent(shown) && SourceCategories.IsEvent(told) ? shown with { LastDay = LastDay(told.Label), Event = RunOf(told.Label) } : shown)];
        }));
    }

    private static DateOnly? Last(IEnumerable<EventPeriod> periods)
    {
        var all = periods.ToList();
        return all.Exists(p => p.End is null) ? null : all.Max(p => p.End);
    }

    private static string Base(string name) => name.Trim() is var text && text.StartsWith("The ", StringComparison.OrdinalIgnoreCase) ? text[4..] : text;

    private static DateOnly? Day(string text) => DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    /// <summary>A field between quotes may have commas.</summary>
    private static List<string> Fields(string line)
    {
        var fields = new List<string> { string.Empty };
        var quoted = false;
        foreach (var c in line)
        {
            if (c == '"')
            {
                quoted = !quoted;
            }
            else if (c == ',' && !quoted)
            {
                fields.Add(string.Empty);
            }
            else
            {
                fields[^1] += c;
            }
        }

        return fields;
    }

    [GeneratedRegex(@"^(.+?)\s*\(([^()]*\d{4})\)$", RegexOptions.CultureInvariant)]
    private static partial Regex Dated();

    [GeneratedRegex(@"\d{4}", RegexOptions.CultureInvariant)]
    private static partial Regex Year();
}

using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

/// <summary>R-1820: an event and the run that matters now. <see cref="State"/>: null when that run is over.</summary>
/// <param name="Progress">What all its runs give, nothing when no reward is known.</param>
/// <param name="Counts">The rewards, those of the run, its quests.</param>
/// <param name="Edition">What the run gives, nothing when no reward is known.</param>
/// <param name="Loot">Those of the run, the missing ones first.</param>
public sealed record EventCard(EventLine Line, EventRow Run, string Title, bool Masked, Text? State, uint Image, (int Owned, int Total) Progress, (int Owned, int Total) Edition, IReadOnlyList<SideCount> Counts, IReadOnlyList<LootItem> Loot)
{
    public bool Known => Progress.Total > 0;

    /// <summary>R-1823: nothing for a run without an end, unless it is to come.</summary>
    public bool Dated => Run.Period.End is not null || State == Text.EventComing;

    /// <summary>Held now, or for good.</summary>
    public bool Ongoing => State is Text.EventNow or Text.EventLasting;

    /// <summary>R-1821: the quests do not count.</summary>
    public bool Done => Known && Progress.Owned >= Progress.Total;

    /// <summary>The rewards without a place, or that are no item.</summary>
    public int More => Masked ? 0 : Math.Max(0, Edition.Total - Math.Min(Loot.Count, EventCards.MostLoot));
}

/// <summary>R-1821: the cards shown.</summary>
public enum EventFilter
{
    All,
    Ongoing,
    ToDo,
    Finished,
}

/// <summary>Spec F192.</summary>
public static class EventCards
{
    public const int MostLoot = 36;

    /// <summary>The measures of a card.</summary>
    public const float Pad = 14f;
    public const float BarsTop = 58f;
    public const float BarStep = 34f;
    public const float Foot = 27f;
    public const float Slot = 37f;
    public const float MoreLine = 24f;
    public const int Columns = 12;

    /// <summary>R-1823: the room for what a card shows, on its left and on its right.</summary>
    public static float HeightOf(int counts, int loot, bool more, float highest)
    {
        var lines = LinesOf(loot);
        var right = lines == 0 && !more ? 0f : (2f * Pad) + (lines * Slot) + (more ? MoreLine : 0f);
        return Math.Min(highest, Math.Max(BarsTop + (counts * BarStep) + Foot, right));
    }

    /// <summary>The lines of icons.</summary>
    public static int LinesOf(int loot) => (Math.Min(loot, MostLoot) + Columns - 1) / Columns;

    /// <summary>R-1872: cards of one height, that of the highest or a little more, so that whole ones fill the room.</summary>
    public static IReadOnlyList<float> Even(IReadOnlyList<float> heights, float room, float gap)
    {
        ArgumentNullException.ThrowIfNull(heights);
        if (heights.Count == 0)
        {
            return heights;
        }

        var highest = heights.Max();
        var shown = Math.Max(1f, MathF.Floor((room + gap) / (highest + gap)));
        var height = Math.Max(highest, MathF.Floor((room + gap) / shown) - gap);
        return [.. heights.Select(_ => height)];
    }

    public static InfoPlan Plan(IReadOnlyList<float> heights, float gap)
    {
        ArgumentNullException.ThrowIfNull(heights);
        var tops = new List<float>();
        var y = 0f;
        foreach (var height in heights)
        {
            tops.Add(y);
            y += height + gap;
        }

        return new InfoPlan(tops, heights, Math.Max(0f, y - gap), [.. heights.Select(_ => false)]);
    }

    /// <summary>R-1820: the run held now, else the next one, else the last one.</summary>
    public static EventRow RunOf(EventLine line, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.Runs.FirstOrDefault(r => GameEvents.StateOf(r.Period, today) is Text.EventNow or Text.EventLasting)
               ?? line.Runs.LastOrDefault(r => GameEvents.StateOf(r.Period, today) == Text.EventComing) // the last one held comes first
               ?? line.Runs[0];
    }

    /// <summary>The picture of the last quest of the run, else of the most recent run that has one.</summary>
    public static uint ImageOf(EventLine line, EventRow run, IReadOnlyDictionary<uint, FestivalQuests> festivals)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(festivals);
        return line.Runs.Prepend(run).Select(r => (festivals.GetValueOrDefault(r.Period.Festival)?.Pictures ?? []).LastOrDefault(p => p != 0)).FirstOrDefault(p => p != 0);
    }

    /// <param name="count">What these runs give, each reward once; null when nothing is known.</param>
    /// <param name="questState">Null for a quest that is not followed.</param>
    /// <param name="loot">What the run of <see cref="RunOf"/> gives.</param>
    public static EventCard Card(
        EventLine line, DateOnly today, bool masked, IReadOnlyDictionary<uint, FestivalQuests> festivals, Func<IReadOnlyList<EventRow>, (int Owned, int Total)?> count, Func<uint, RowStatus?> questState,
        IEnumerable<LootItem> loot, Language language)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(count);
        ArgumentNullException.ThrowIfNull(questState);
        var run = RunOf(line, today);
        var all = count(line.Runs) ?? (0, 0);
        var several = line.Runs.Count > 1;
        (int Owned, int Total) own = several ? count([run]) ?? (0, 0) : all;
        var quests = (festivals.GetValueOrDefault(run.Period.Festival)?.Quests ?? []).Select(q => questState(q.Id)).Where(s => s is not null).ToList();
        SideCount? Bar(string label, int owned, int total) => total == 0 ? null : new SideCount(label, owned, total);
        return new EventCard(
            line,
            run,
            masked ? Spoilers.Mask : line.Name,
            masked,
            GameEvents.StateOf(run.Period, today),
            masked ? 0 : ImageOf(line, run, festivals),
            all,
            own,
            [.. new[]
            {
                Bar(several ? Loc.Format(language, Text.EventEdition, EventCalendar.YearOf(run.Period)) : Loc.Get(language, Text.InfoRewards), own.Owned, own.Total),
                several ? Bar(Loc.Get(language, Text.EventEditions), all.Owned, all.Total) : null,
                Bar(Loc.Get(language, Text.TabQuests), quests.Count(s => s == RowStatus.Owned), quests.Count),
            }.OfType<SideCount>()],
            masked ? [] : [.. loot.DistinctBy(i => i.Id).OrderBy(i => i.State?.Status switch { RowStatus.Missing or RowStatus.Available => i.Missed ? 1 : 0, RowStatus.Owned => 3, _ => 2 })]);
    }

    /// <summary>R-1822: every event that gave it is over; what the online store sells is missed all the same.</summary>
    public static bool Missed(IReadOnlyList<SetSource> sources, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return sources.Any(s => s.LastDay < today) && sources.All(s => s.LastDay < today || SourceCategories.IsPremium(s));
    }

    /// <summary>R-1821: what is to do is in the run; an event with no known reward is neither to do nor finished.</summary>
    public static IReadOnlyList<EventCard> Filter(IReadOnlyList<EventCard> cards, EventFilter filter)
    {
        ArgumentNullException.ThrowIfNull(cards);
        return filter switch
        {
            EventFilter.Ongoing => [.. cards.Where(c => c.Ongoing)],
            EventFilter.ToDo => [.. cards.Where(c => c.Ongoing && c.Edition.Owned < c.Edition.Total)],
            EventFilter.Finished => [.. cards.Where(c => c.Done)],
            _ => cards,
        };
    }
}

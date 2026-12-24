using System.Globalization;
using System.Text.Json;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Overview;

/// <summary>R-945: the main patch of the quests, by ranges.</summary>
public sealed class QuestPatches
{
    private readonly ExpansionRanges ranges; // 45 for 4.5

    private QuestPatches(ExpansionRanges ranges)
    {
        this.ranges = ranges;
    }

    public int Count => ranges.Count;

    public static QuestPatches Parse(string? json) => new(ExpansionRanges.Parse(json));

    /// <summary>The quests of 4.4 and later from the data mining, the others from <paramref name="known"/>.</summary>
    public static QuestPatches FromDatamining(string quests, string patches, QuestPatches known)
    {
        ArgumentNullException.ThrowIfNull(known);
        var kept = known.ranges.All.Where(r => r.Expansion < FirstDated).ToList();
        var dated = Dated(quests, patches).Where(q => !kept.Exists(r => q.Quest >= r.First && q.Quest <= r.Last)).ToList();
        return dated.Count == 0 ? known : new QuestPatches(ExpansionRanges.Join([.. kept, .. dated.Select(q => (q.Quest, q.Quest, q.Patch))]));
    }

    private const int FirstDated = 44; // the data mining began with 4.31

    private static List<(uint Quest, int Patch)> Dated(string quests, string patches)
    {
        var result = new List<(uint Quest, int Patch)>();
        try
        {
            using var list = JsonDocument.Parse(patches);
            using var all = JsonDocument.Parse(quests);
            if (list.RootElement.ValueKind != JsonValueKind.Array || all.RootElement.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            var versions = new Dictionary<int, int>();
            foreach (var patch in list.RootElement.EnumerateArray())
            {
                if (patch.ValueKind == JsonValueKind.Object && patch.TryGetProperty("ID", out var id) && id.TryGetInt32(out var number)
                    && patch.TryGetProperty("Version", out var version) && version.GetString() is { Length: >= 3 } text && text[1] == '.' && char.IsAsciiDigit(text[0]) && char.IsAsciiDigit(text[2]))
                {
                    versions[number] = ((text[0] - '0') * 10) + text[2] - '0'; // 4.56 counts with 4.5
                }
            }

            foreach (var quest in all.RootElement.EnumerateObject())
            {
                if (uint.TryParse(quest.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && quest.Value.ValueKind == JsonValueKind.Number
                    && quest.Value.TryGetInt32(out var number) && versions.TryGetValue(number, out var patch) && patch >= FirstDated)
                {
                    result.Add((id, patch));
                }
            }
        }
        catch (JsonException)
        {
            result.Clear();
        }

        return result;
    }

    public string Serialize() => ranges.Serialize();

    /// <summary>"4.5"; a quest unknown, or of another expansion, belongs to the last patch known of its own.</summary>
    public string Of(uint quest, int expansion)
    {
        bool Own(int patch) => (patch / 10) - 2 == expansion;
        var found = ranges.Of(quest) is { } known && Own(known) ? known : ranges.All.Select(r => r.Expansion).Where(Own).DefaultIfEmpty((expansion + 2) * 10).Max();
        return string.Create(CultureInfo.InvariantCulture, $"{found / 10}.{found % 10}");
    }
}

/// <summary>A quest of the main scenario.</summary>
public sealed record EpicQuest(uint Id, int Expansion, string Patch, int Level = 0);

public enum ChapterState
{
    Done,
    Current,
    Later,
}

/// <summary>R-942: an expansion.</summary>
public sealed record EpicChapter(int Expansion, int Done, int Total, ChapterState State)
{
    public float Ratio => Total == 0 ? 0f : (float)Done / Total;
}

/// <summary>R-946: the story as if the character had just arrived at a patch. <paramref name="quests"/>: all of the story; <paramref name="next"/>: 0 at the end.</summary>
public sealed class StorySimulation(IReadOnlySet<uint> quests, IReadOnlySet<uint> done, uint next, StoryProgress story)
{
    public StoryProgress Story => story;

    public bool Done(uint quest) => done.Contains(quest);

    public bool Available(uint quest) => quest != 0 && quest == next;

    private bool Beyond(int? expansion, int level = 0) => expansion > story.Expansion || level > story.Level;

    /// <summary>R-947. <paramref name="quest"/>: the subject itself, or the quest that opens it; 0 for none.</summary>
    public SpoilerSubject Tell(SpoilerSubject subject, uint quest)
    {
        if (quests.Contains(quest))
        {
            return subject.Kind == CollectibleKind.Quest
                ? subject with { Owned = Done(quest), Locked = !Done(quest) && !Available(quest) }
                : subject with { Owned = subject.Owned && Done(quest), Locked = !Done(quest) };
        }

        return Beyond(subject.Expansion, subject.Level) ? subject with { Owned = false, Locked = true } : subject;
    }

    /// <param name="visited">null for a zone without aetheryte.</param>
    public bool? Visited(int? expansion, bool? visited) => visited is null ? null : visited.Value && !Beyond(expansion);
}

/// <summary>R-940.</summary>
public sealed record EpicStep(int Expansion, string Patch, int Done, int Total)
{
    public float Ratio => Total == 0 ? 0f : (float)Done / Total;
}

/// <summary>R-941. <see cref="Current"/>: the step being done, the number of steps when all are.</summary>
public sealed record EpicView(IReadOnlyList<EpicStep> Steps, int Current)
{
    /// <summary>R-942: one per expansion, in order.</summary>
    public IReadOnlyList<EpicChapter> Chapters { get; } =
    [
        .. Steps.Index().GroupBy(s => s.Item.Expansion).Select(g => new EpicChapter(
            g.Key, g.Sum(s => s.Item.Done), g.Sum(s => s.Item.Total),
            g.Last().Index < Current ? ChapterState.Done : g.First().Index <= Current ? ChapterState.Current : ChapterState.Later)),
    ];

    public int Done => Steps.Sum(s => s.Done);

    public int Total => Steps.Sum(s => s.Total);

    public bool Finished => Steps.Count > 0 && Current == Steps.Count;

    /// <summary>R-943: from 0 to <see cref="Epic.Ranks"/> - 1.</summary>
    public int Rank => Finished ? Epic.Ranks - 1 : Math.Min(Epic.Ranks - 2, Current >= Steps.Count ? 0 : Steps.Select(s => s.Expansion).Distinct().Count(e => e < Steps[Current].Expansion));
}

/// <summary>Spec F93.</summary>
public static class Epic
{
    public const int Ranks = 7;

    private static List<((int Expansion, string Patch) Key, List<EpicQuest> Quests)> Groups(IEnumerable<EpicQuest> quests)
        => [.. quests.GroupBy(q => (q.Expansion, q.Patch)).OrderBy(g => g.Key.Expansion).ThenBy(g => g.Key.Patch, StringComparer.Ordinal).Select(g => (g.Key, g.ToList()))];

    public static EpicView Build(IEnumerable<EpicQuest> quests, Func<uint, bool> done, Func<uint, bool> available)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(done);
        ArgumentNullException.ThrowIfNull(available);
        var groups = Groups(quests);
        var reached = groups.FindLastIndex(g => g.Quests.Exists(q => done(q.Id) || available(q.Id)));
        var steps = groups.Select((g, i) => new EpicStep(g.Key.Expansion, g.Key.Patch, i < reached ? g.Quests.Count : g.Quests.Count(q => done(q.Id)), g.Quests.Count)).ToList();
        var current = Math.Max(0, reached);
        return new EpicView(steps, current < steps.Count && steps[current].Done == steps[current].Total ? current + 1 : current);
    }

    /// <summary>R-946: where a simulation can arrive.</summary>
    public static IReadOnlyList<(int Expansion, string Patch)> Stages(IEnumerable<EpicQuest> quests)
    {
        ArgumentNullException.ThrowIfNull(quests);
        return [.. Groups(quests).Select(g => g.Key)];
    }

    /// <summary>R-946. <paramref name="stage"/>: among <see cref="Stages"/>, after the last one for the end of the story; null for no simulation.</summary>
    public static StorySimulation? Simulate(IEnumerable<EpicQuest> quests, int? stage)
    {
        ArgumentNullException.ThrowIfNull(quests);
        var groups = Groups(quests);
        if (stage is not { } asked || groups.Count == 0)
        {
            return null;
        }

        var at = Math.Clamp(asked, 0, groups.Count);
        var done = groups.Take(at).SelectMany(g => g.Quests).ToList();
        var next = at < groups.Count ? groups[at].Quests.MinBy(q => q.Level) : null;
        return new StorySimulation(
            groups.SelectMany(g => g.Quests).Select(q => q.Id).ToHashSet(), done.Select(q => q.Id).ToHashSet(), next?.Id ?? 0,
            new StoryProgress(groups[Math.Min(at, groups.Count - 1)].Key.Expansion, groups.Take(at + 1).SelectMany(g => g.Quests).Max(q => q.Level))); // the end of the patch
    }

    public static Text RankLabel(int rank) => rank switch
    {
        <= 0 => Text.EpicRank0,
        1 => Text.EpicRank1,
        2 => Text.EpicRank2,
        3 => Text.EpicRank3,
        4 => Text.EpicRank4,
        5 => Text.EpicRank5,
        _ => Text.EpicRank6,
    };

    /// <summary>R-942, R-944: every expansion, then its steps; only itself, unnamed, when hidden.</summary>
    public static IReadOnlyList<ProgressRow> Rows(EpicView view, Func<int, string> expansionName, Func<int, bool> hidden, Language language, IFormatProvider culture)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(expansionName);
        ArgumentNullException.ThrowIfNull(hidden);
        var rows = new List<ProgressRow>();
        foreach (var group in view.Steps.Select((step, index) => (step, index)).GroupBy(s => s.step.Expansion))
        {
            var secret = hidden(group.Key);
            var whole = new Progress(group.Sum(s => s.step.Done), group.Sum(s => s.step.Total));
            rows.Add(DisplayRows.Row(secret ? Spoilers.Mask : expansionName(group.Key), whole, true, null, language, culture));
            if (secret)
            {
                continue;
            }

            foreach (var (step, index) in group)
            {
                var mark = index < view.Current ? "★" : index == view.Current ? "▶" : "☆"; // R-943
                rows.Add(DisplayRows.Row($"    {mark} {Loc.Format(language, Text.EpicPatch, step.Patch)}", new Progress(step.Done, step.Total), true, null, language, culture) with { Step = true });
            }
        }

        return rows;
    }
}

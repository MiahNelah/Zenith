using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

/// <summary>R-1561: what a class or a job does.</summary>
public enum JobRole
{
    Tank,
    Healer,
    Melee,
    Ranged,
    Caster,
    Crafter,
    Gatherer,
}

/// <summary>R-1567. <see cref="Id"/>: the game's action for its tooltip, 0 for none; <see cref="Quest"/>: the one that teaches it, 0 for none.</summary>
public sealed record JobAction(string? Name, uint Icon, int Level, JobActionKind Kind, uint Id = 0, uint Quest = 0);

public enum JobActionKind
{
    Own,
    Role,
    Trait,
}

/// <summary>R-1560: a class, a job, or a craft. <see cref="Base"/>: the class of a job, 0 for none.</summary>
public sealed record JobRow(uint Id, string? Name, uint Icon, JobRole Role, int Cap, uint Base = 0)
{
    /// <summary>What unlocks it; for a class, the first one of its guild.</summary>
    public NpcQuest? Unlock { get; init; }

    /// <summary>The quest makes the job; a class is there from its first level.</summary>
    public bool ByQuest { get; init; }

    public bool Limited { get; init; }

    public (uint Item, string Name, uint Icon)? Crystal { get; init; }

    public IReadOnlyList<NpcQuest> Quests { get; init; } = [];

    /// <summary>R-1830: the picture of each quest, 0 for none.</summary>
    public IReadOnlyList<uint> Pictures { get; init; } = [];

    /// <summary>Who gives these quests.</summary>
    public IReadOnlyList<(uint Id, string Name, QuestPlace? Place)> People { get; init; } = [];

    public IReadOnlyList<uint> Outfits { get; init; } = [];

    public IReadOnlyList<JobAction> Actions { get; init; } = [];
}

/// <summary>R-1562: what the game says of the character. The level is shared by a class and its jobs.</summary>
public sealed record JobLevel(int Level, int Experience, bool QuestDone);

/// <summary><see cref="Experience"/>: a level → what leads to the next one.</summary>
public sealed record JobCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyList<Facet> Facets, IReadOnlyDictionary<uint, JobRow> Details, IReadOnlyDictionary<int, int> Experience)
{
    public IReadOnlyList<JobRow> JobsOf(uint id) => [.. Rows.Select(r => Details[r.Id]).Where(j => j.Base == id && id != 0)];
}

/// <summary>Spec F166.</summary>
public static class Jobs
{
    /// <summary>R-1564 to R-1567: the pages of the sheet.</summary>
    public const int QuestPage = 1;
    public const int OutfitPage = 2;
    public const int ActionPage = 3;

    public static Text Label(JobRole role) => role switch
    {
        JobRole.Tank => Text.JobTank,
        JobRole.Healer => Text.JobHealer,
        JobRole.Melee => Text.JobMelee,
        JobRole.Ranged => Text.JobRanged,
        JobRole.Caster => Text.JobCaster,
        JobRole.Crafter => Text.JobCrafter,
        _ => Text.JobGatherer,
    };

    public static JobCatalog Build(IEnumerable<JobRow> rows, IReadOnlyDictionary<int, int> experience, Language language)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var all = rows.Where(r => r.Id != 0 && r.Cap > 0 && !string.IsNullOrWhiteSpace(r.Name)).DistinctBy(r => r.Id).ToList();
        return new JobCatalog(
            [.. all.Select((r, i) => new RawCollectible(r.Id, r.Name!.Trim(), r.Icon, i + 1))],
            new SourceMetadata(all.ToDictionary(r => r.Id, r => (IReadOnlyList<SetSource>)[new SetSource(Loc.Get(language, Label(r.Role)), string.Empty)])),
            [FacetBuilder.Named(FacetBuilder.TypeFacet, Text.FacetType, all.Select(r => (r.Id, (uint)r.Role + 1, (string?)Loc.Get(language, Label(r.Role)))))],
            all.ToDictionary(r => r.Id),
            experience);
    }

    /// <summary>R-1562.</summary>
    public static bool IsUnlocked(JobRow row, JobLevel? at)
    {
        ArgumentNullException.ThrowIfNull(row);
        return at is { Level: > 0 } && (!row.ByQuest || at.QuestDone);
    }

    /// <summary>R-1563: a class whose job is unlocked no longer counts.</summary>
    public static bool Counts(JobCatalog catalog, uint id, IReadOnlyDictionary<uint, JobLevel> read)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(read);
        return !catalog.JobsOf(id).Any(j => IsUnlocked(j, read.GetValueOrDefault(j.Id)));
    }

    /// <summary>R-1562: those at their last level, and those begun.</summary>
    public static (IReadOnlySet<uint> Done, IReadOnlySet<uint> Begun) States(JobCatalog catalog, IReadOnlyDictionary<uint, JobLevel> read)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(read);
        var open = catalog.Details.Values.Where(r => IsUnlocked(r, read.GetValueOrDefault(r.Id))).ToLookup(r => read[r.Id].Level >= r.Cap, r => r.Id);
        return (open[true].ToHashSet(), open[false].ToHashSet());
    }

    /// <summary>R-1562: only zeros is what the game has before it knows.</summary>
    public static bool IsRead(IReadOnlyDictionary<uint, JobLevel> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        return read.Values.Any(l => l.Level > 0);
    }

    internal static int LevelOf(JobRow row, JobLevel? at) => IsUnlocked(row, at) ? Math.Min(at!.Level, row.Cap) : 0;

    /// <summary>R-1561: null at the last level, while locked, and when nothing is known.</summary>
    public static (int Points, int Required)? Next(JobRow row, JobLevel? at, IReadOnlyDictionary<int, int> experience)
    {
        ArgumentNullException.ThrowIfNull(experience);
        return LevelOf(row, at) is var level && level > 0 && level < row.Cap && experience.GetValueOrDefault(level) is > 0 and var required ? (Math.Clamp(at!.Experience, 0, required), required) : null;
    }

    /// <summary>R-1561: "87 / 100 · 120 / 780", null when nothing is known.</summary>
    public static string? Note(JobRow row, JobLevel? at, IReadOnlyDictionary<int, int> experience)
    {
        ArgumentNullException.ThrowIfNull(row);
        return at is null ? null : Next(row, at, experience) is { } next ? $"{LevelOf(row, at)} / {row.Cap}{Standings.Joint}{next.Points} / {next.Required}" : $"{LevelOf(row, at)} / {row.Cap}";
    }

    /// <summary>R-1564: what stays at the top.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(JobRow row, JobLevel? at, IReadOnlyDictionary<int, int> experience, Func<uint, QuestState?> questState, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(questState);
        string T(Text text) => Loc.Get(language, text);
        var lines = new List<QuestInfoRow> { new(T(Text.FacetType), row.Limited ? $"{T(Label(row.Role))} ({T(Text.JobLimited)})" : T(Label(row.Role))) };
        if (at is not null)
        {
            lines.Add(new QuestInfoRow(T(Text.InfoLevel), $"{LevelOf(row, at)} / {row.Cap}") { Met = LevelOf(row, at) >= row.Cap ? true : null });
        }

        if (Next(row, at, experience) is { } next)
        {
            lines.Add(new QuestInfoRow(T(Text.ColumnExperience), $"{QuestInfo.Number(next.Points, language)} / {QuestInfo.Number(next.Required, language)}"));
        }

        if (row.Unlock is { } quest)
        {
            lines.Add(new QuestInfoRow(T(Text.AreaUnlock), quest.Name) { Quest = quest.Id, Icon = quest.Icon, State = questState(quest.Id) });
        }

        if (row.Crystal is { Item: not 0 } crystal)
        {
            lines.Add(new QuestInfoRow(T(Text.JobCrystal), crystal.Name) { Icon = crystal.Icon, ItemId = crystal.Item, Inside = new InfoTarget(InfoKind.Item, crystal.Item) });
        }

        return lines;
    }

    /// <summary>R-1564: the class of a job, the jobs of a class, then the people.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(JobRow row, JobCatalog catalog, Func<uint, JobLevel?> levelOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(levelOf);
        IReadOnlyList<QuestInfoRow> Links(IEnumerable<JobRow> jobs)
            => [.. jobs.Select(j => new QuestInfoRow(string.Empty, j.Name!.Trim()) { Icon = j.Icon, Inside = new InfoTarget(InfoKind.Job, j.Id, CollectibleKind.Job), Tint = IsUnlocked(j, levelOf(j.Id)) ? RowStatus.Owned : null })];
        IReadOnlyList<(QuestInfoRow, IReadOnlyList<InfoCell>)> people =
            [.. row.People.Select(p => (new QuestInfoRow(string.Empty, p.Name) { Inside = new InfoTarget(InfoKind.Merchant, p.Id), Place = p.Place }, (IReadOnlyList<InfoCell>)[new InfoCell(p.Name), new InfoCell(p.Place?.Zone ?? string.Empty)]))];
        return Areas.Sections(Title(row),
        [
            (Loc.Get(language, Text.JobBase), Links(catalog.Details.GetValueOrDefault(row.Base) is { } own ? [own] : [])),
            (Loc.Get(language, Text.JobJobs), Links(catalog.JobsOf(row.Id))),
            (string.Empty, people.Count == 0 ? [] : InfoTable.Section(Loc.Get(language, Text.TabNpcs), [new(Text.ColumnName, 0f, true), new(Text.InfoPlace, 0.5f)], people, language)),
        ]);
    }

    /// <summary>R-1565.</summary>
    public static IReadOnlyList<QuestInfoRow> Quests(JobRow row, Func<uint, QuestState?> questState, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(questState);
        return row.Quests.Count == 0 ? [Header(row)] :
        [
            Header(row),
            .. InfoTable.Section(Loc.Get(language, Text.TabQuests), [new(Text.OriginQuest, 0f, true), new(Text.InfoLevel, 0.8f)],
                [.. row.Quests.DistinctBy(q => q.Id).OrderBy(q => q.Level).Select(q => (new QuestInfoRow(string.Empty, q.Name) { Quest = q.Id, Icon = q.Icon, State = questState(q.Id) }, // stable
                    (IReadOnlyList<InfoCell>)[new InfoCell(q.Name, q.Icon), new InfoCell(Level(q.Level))]))],
                language),
        ];
    }

    /// <summary>R-1566.</summary>
    /// <param name="outfit">Null for one that is not shown.</param>
    public static IReadOnlyList<QuestInfoRow> OutfitRows(JobRow row, Func<uint, QuestInfoRow?> outfit)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(outfit);
        return [Header(row), .. row.Outfits.Distinct().Select(outfit).OfType<QuestInfoRow>()];
    }

    /// <summary>R-1567: its own, those of its role, then the traits, by level; coloured once the character has them.</summary>
    public static IReadOnlyList<QuestInfoRow> Actions(JobRow row, JobLevel? at, Func<uint, bool> questDone, Language language)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(questDone);
        var level = LevelOf(row, at);
        IReadOnlyList<QuestInfoRow> Part(Text title, JobActionKind kind)
        {
            var some = row.Actions.Where(a => a.Kind == kind && !string.IsNullOrWhiteSpace(a.Name)).OrderBy(a => a.Level).ToList(); // stable
            return some.Count == 0 ? [] : InfoTable.Section(Loc.Get(language, title), [new(Text.ColumnName, 0f, true), new(Text.InfoLevel, 0.8f)],
                [.. some.Select(a => (
                    new QuestInfoRow(string.Empty, a.Name!.Trim()) { Icon = a.Icon, ActionId = a.Id, Tint = level > 0 && level >= a.Level && (a.Quest == 0 || questDone(a.Quest)) ? RowStatus.Owned : null },
                    (IReadOnlyList<InfoCell>)[new InfoCell(a.Name.Trim(), a.Icon), new InfoCell(Level(a.Level))]))],
                language);
        }

        return [Header(row), .. Part(Text.JobActions, JobActionKind.Own), .. Part(Text.JobRoleActions, JobActionKind.Role), .. Part(Text.JobTraits, JobActionKind.Trait)];
    }

    /// <summary>R-1583: the job of a soul crystal, none for another item.</summary>
    public static IReadOnlyList<QuestInfoRow> OfCrystal(JobCatalog catalog, uint item, Language language)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return item == 0 ? [] : [.. catalog.Rows.Select(r => catalog.Details[r.Id]).Where(j => j.Crystal?.Item == item)
            .Select(j => new QuestInfoRow(Loc.Get(language, Text.JobOfCrystal), Title(j)) { Icon = j.Icon, Inside = new InfoTarget(InfoKind.Job, j.Id, CollectibleKind.Job) })];
    }

    private static string Title(JobRow row) => row.Name?.Trim() ?? string.Empty;

    private static QuestInfoRow Header(JobRow row) => new(Title(row)) { IsHeader = true };

    private static string Level(int level) => level > 0 ? level.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
}

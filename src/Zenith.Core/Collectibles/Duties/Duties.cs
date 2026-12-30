using System.Globalization;
using System.Text.RegularExpressions;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;

namespace Zenith.Core.Collectibles;

/// <summary>R-480: a ContentFinderCondition row; <see cref="UiCategory"/> is the English ContentUICategory name.</summary>
public sealed record DutyRow(uint Id, uint Instance, string? Name, uint Icon, int Level, uint ContentType, string? UiCategory, int SortKey, int? Expansion, string? EnglishName = null)
{
    /// <summary>R-570: <see cref="Instance"/> is a PublicContent row.</summary>
    public bool Public { get; init; }

    /// <summary>R-570: its other versions (InstanceContent rows).</summary>
    public IReadOnlyList<DutyRoute> Versions { get; init; } = [];

    public IReadOnlyList<DutyRoute> Routes { get; init; } = [];

    /// <summary>R-574: the achievements that prove a floor, deep dungeons only.</summary>
    public IReadOnlyList<DutyFloor> Floors { get; init; } = [];

    /// <summary>R-1720: its picture, 0 for none.</summary>
    public uint Image { get; init; }

    /// <summary>R-571: the quest that asks to complete it, 0 when the game gives its state.</summary>
    public uint ProofQuest { get; init; }

    /// <summary>R-572: the quest that opens it, 0 when the game gives its state.</summary>
    public uint Quest { get; init; }

    /// <summary>R-683: the ContentFinderCondition rows it gathers, empty when only its own.</summary>
    public IReadOnlyList<uint> Contents { get; init; } = [];

    /// <summary>R-611: the quest to do to open it, 0 when unknown. Only shown.</summary>
    public uint UnlockedBy { get; init; }

    /// <summary>R-613: <see cref="UnlockedBy"/> is only the last quest needed before.</summary>
    public bool Prior { get; init; }

    /// <summary>R-1400: the game's own companions can come.</summary>
    public bool Support { get; init; }

    /// <summary>Where it takes place, when it is not a duty of its own.</summary>
    public string? Place { get; init; }
}

/// <summary>R-611: a quest whose script names a duty; <see cref="Announces"/>: it shows "new content".</summary>
public sealed record DutyHint(uint Quest, int Level, bool Announces);

/// <summary>R-573: a VVDNotebookContents row, or another version of the duty.</summary>
public sealed record DutyRoute(uint Id, string Name)
{
    /// <summary>R-1900: that of the notebook, 0 for a version.</summary>
    public uint Icon { get; init; }
}

/// <summary>R-574.</summary>
public sealed record DutyFloor(int Floor, uint Achievement);

/// <summary>R-573, R-574: what a line adds to its sources and tooltip.</summary>
public sealed record RowExtra(string Detail, string? Tooltip = null);

/// <summary>R-480: a duty tab; <see cref="Instances"/>: InstanceContent row of each duty.</summary>
public sealed record DutyCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyDictionary<uint, uint> Instances)
{
    /// <summary>R-531: by level.</summary>
    public IReadOnlyList<Facet> Facets { get; init; } = [];

    /// <summary>F53: every duty of the tab.</summary>
    public IReadOnlyDictionary<uint, DutyRow> Details { get; init; } = new Dictionary<uint, DutyRow>();
}

/// <summary>Spec F45.</summary>
public static partial class Duties
{
    public const string Dungeon = "Dungeon";
    public const string VariantDungeon = "Variant Dungeon";
    public const string DeepDungeon = "Deep Dungeon";
    public const string TreasureDungeon = "Treasure Dungeon";
    public const string Novice = "Hall of the Novice";
    public const string BozjaRaid = "Bozja Raid";
    public const string SupportFacet = "support";
    public const string NormalRaid = "Normal Raid";
    public const string AllianceRaid = "Alliance Raid";
    public const string SavageRaid = "Savage Raid";
    public const string UltimateRaid = "Ultimate Raid";
    public const string ChaoticRaid = "Chaotic Raid";
    public const string NormalTrial = "Normal Trial";
    public const string ExtremeTrial = "Extreme Trial";
    public const string UnrealTrial = "Unreal Trial";

    /// <summary>R-541: unlocked, then done.</summary>
    public static bool IsDuty(CollectibleKind kind) => kind is CollectibleKind.Instance or CollectibleKind.Dungeon or CollectibleKind.Trial or CollectibleKind.Raid or CollectibleKind.AllianceRaid or CollectibleKind.VariantDungeon or CollectibleKind.DeepDungeon or CollectibleKind.TreasureDungeon;

    /// <summary>R-1571: the tab that shows again the lines of others; what gathers the lines of all tabs leaves it out.</summary>
    public static bool Repeats(CollectibleKind kind) => kind == CollectibleKind.Instance;

    private const uint TreasureType = 9;
    private const uint NoviceType = 20;
    private const uint DeepType = 21;
    private const uint FieldType = 29;
    private const uint VariantType = 30;

    /// <summary>R-480: null for the other content types.</summary>
    public static CollectibleKind? KindOf(uint contentType, string? uiCategory = null) => contentType switch
    {
        2 or NoviceType => CollectibleKind.Dungeon,
        TreasureType => CollectibleKind.TreasureDungeon, // R-2210
        VariantType => CollectibleKind.VariantDungeon, // R-1780
        DeepType => CollectibleKind.DeepDungeon,
        4 or 28 => CollectibleKind.Trial, // R-540
        5 or 37 when Category(contentType, uiCategory) is AllianceRaid or ChaoticRaid => CollectibleKind.AllianceRaid, // R-1740
        5 or FieldType => CollectibleKind.Raid,
        _ => null,
    };

    public static CollectibleKind? KindOf(DutyRow duty)
    {
        ArgumentNullException.ThrowIfNull(duty);
        return KindOf(duty.ContentType, duty.UiCategory);
    }

    /// <summary>R-481.</summary>
    public static string Category(uint contentType, string? uiCategory, string? englishName = null) => contentType switch
    {
        2 => Dungeon,
        TreasureType => TreasureDungeon,
        NoviceType => Novice,
        DeepType => DeepDungeon,
        VariantType => VariantDungeon,
        FieldType => BozjaRaid,
        28 => UltimateRaid,
        37 => ChaoticRaid,
        4 when IsUnreal(englishName) => UnrealTrial,
        4 when uiCategory?.StartsWith("High-end", StringComparison.OrdinalIgnoreCase) == true => ExtremeTrial,
        4 => NormalTrial,
        _ when uiCategory?.StartsWith("Savage", StringComparison.OrdinalIgnoreCase) == true => SavageRaid,
        _ when uiCategory?.StartsWith("Alliance", StringComparison.OrdinalIgnoreCase) == true => AllianceRaid,
        _ => NormalRaid,
    };

    /// <summary>R-571. The three readings: completed InstanceContent, completed PublicContent, completed quests.</summary>
    public static bool IsDone(DutyRow duty, Func<uint, bool> instance, Func<uint, bool> publicContent, Func<uint, bool> quest)
    {
        ArgumentNullException.ThrowIfNull(duty);
        return Counted(duty) && (duty.ProofQuest != 0 ? quest(duty.ProofQuest)
            : duty.Public ? publicContent(duty.Instance)
            : instance(duty.Instance));
    }

    /// <summary>R-574: the floor an achievement's English description asks to clear, null for the others (solo, scores…).</summary>
    public static (int Floor, string Dungeon)? FloorOf(string? description)
        => FloorPattern().Match(description ?? string.Empty) is { Success: true } match
           && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var floor)
            ? (floor, match.Groups[2].Value)
            : null;

    [GeneratedRegex(@"^Clear the (?:area marked by stone )?(\d+)(?:(?:st|nd|rd|th) floor)? of (?:the )?(.+)\.$", RegexOptions.CultureInvariant)]
    private static partial Regex FloorPattern();

    private static string? Marked(IReadOnlyList<DutyRoute> parts, Func<uint, bool>? done)
        => done is null || parts.Count == 0 ? null : string.Join("\n", parts.Select(p => $"{(done(p.Id) ? '●' : '○')} {p.Name}"));

    /// <summary>R-571: a deep dungeon has no end.</summary>
    public static bool Counted(DutyRow duty)
    {
        ArgumentNullException.ThrowIfNull(duty);
        return duty.ContentType is not (DeepType or TreasureType); // R-1061
    }

    /// <summary>R-570: "Name - Type (difficulty)" without the type.</summary>
    public static string PlainName(string name) => TypeInName().Replace(name, string.Empty);

    [GeneratedRegex(@"(?<=\S) - [^()]*?(?= \(|$)", RegexOptions.CultureInvariant)]
    private static partial Regex TypeInName();

    /// <summary>R-611. <paramref name="known"/>: what the game says outright, best first, 0 for nothing.</summary>
    public static uint UnlockQuest(IEnumerable<uint> known, IEnumerable<DutyHint> hints)
        => known.FirstOrDefault(q => q != 0) is var outright && outright != 0
            ? outright
            : hints.OrderByDescending(h => h.Announces).ThenBy(h => h.Level).ThenBy(h => h.Quest).FirstOrDefault()?.Quest ?? 0;

    /// <summary>R-613.</summary>
    public static IReadOnlyList<DutyRow> WithPriorQuests(IReadOnlyList<DutyRow> duties)
    {
        ArgumentNullException.ThrowIfNull(duties);
        var byId = duties.DistinctBy(d => d.Id).ToDictionary(d => d.Id);
        var named = duties.Where(d => d.UnlockedBy != 0 && !string.IsNullOrEmpty(d.EnglishName))
            .GroupBy(d => d.EnglishName!, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().UnlockedBy, StringComparer.OrdinalIgnoreCase);
        var raids = duties.Where(d => d.ContentType == 5).OrderBy(d => d.SortKey).ThenBy(d => d.Id).ToLookup(d => (CategoryOf(d), d.Expansion));

        uint Find(DutyRow duty)
        {
            if (duty.UnlockedBy != 0)
            {
                return duty.UnlockedBy;
            }

            if (OpenedAfterQuest.TryGetValue(duty.Id, out var quest))
            {
                return quest;
            }

            if (OpenedAfterDuty.TryGetValue(duty.Id, out var before))
            {
                return byId.TryGetValue(before, out var previous) ? Find(previous) : 0; // the table has no cycle
            }

            var name = duty.EnglishName ?? string.Empty;
            switch (CategoryOf(duty))
            {
                case SavageRaid:
                    var tier = raids[(SavageRaid, duty.Expansion)].Where(d => TierOf(d.EnglishName) == TierOf(name)).ToList();
                    return tier.Select(d => d.UnlockedBy).FirstOrDefault(q => q != 0) is var own && own != 0
                        ? own
                        : tier.AsEnumerable().Reverse().Select(d => named.GetValueOrDefault(Without(d.EnglishName, "(Savage)"))).FirstOrDefault(q => q != 0);
                case NormalRaid:
                    return raids[(NormalRaid, duty.Expansion)].LastOrDefault(d => d.SortKey < duty.SortKey && d.UnlockedBy != 0)?.UnlockedBy ?? 0;
                default:
                    return named.GetValueOrDefault(Without(name, "(Extreme)"));
            }
        }

        return [.. duties.Select(d => d.UnlockedBy == 0 && Find(d) is var found and not 0 ? d with { UnlockedBy = found, Prior = true } : d)];
    }

    private static string CategoryOf(DutyRow duty) => Category(duty.ContentType, duty.UiCategory, duty.EnglishName);

    private static string Without(string? name, string suffix) => (name ?? string.Empty).Replace(suffix, string.Empty, StringComparison.OrdinalIgnoreCase).Trim();

    /// <summary>"Eden's Gate: Descent (Savage)", "Deltascape V2.0 (Savage)", "AAC Heavyweight M1 (Savage)", "… Coil of Bahamut - Turn 1 (Savage)", "Alexander - The Fist of the Son (Savage)".</summary>
    public static string TierOf(string? name) => TierPattern().Match(name ?? string.Empty) is { Success: true } match ? match.Groups[1].Value + match.Groups[2].Value : name ?? string.Empty;

    [GeneratedRegex(@"of the (Father|Son|Creator)\b|^(.+?)(?:: | - Turn \d| [VM]\d)", RegexOptions.CultureInvariant)]
    private static partial Regex TierPattern();

    /// <summary>R-613: Memoria Misera after the Bozja Incident, Delubrum Reginae (Savage) after the normal version's quest.</summary>
    private static readonly Dictionary<uint, uint> OpenedAfterQuest = new() { [725] = 69372, [761] = 69562 };

    /// <summary>R-613: ContentFinderCondition rows: what the names do not tell.</summary>
    private static readonly Dictionary<uint, uint> OpenedAfterDuty = new()
    {
        [244] = 239, [264] = 239, [278] = 239, [538] = 537, // Stormblood
        [658] = 687, [667] = 687, [693] = 687, // Shadowbringers
        [803] = 796, [791] = 796, [846] = 796, // Endwalker
        [833] = 984, [996] = 984, [1017] = 984, [1062] = 1061, [1010] = 984, // Dawntrail
        [280] = 259, [539] = 295, [694] = 690, [788] = 801, [908] = 884, [1006] = 992, [1094] = 1075, // ultimates: a savage raid
    };

    /// <summary>R-1061, R-1401: only a treasure map leads there, or a person of the starting cities; nothing opens it for good.</summary>
    public static bool AlwaysOpen(DutyRow duty)
    {
        ArgumentNullException.ThrowIfNull(duty);
        return duty.ContentType is TreasureType or NoviceType;
    }

    /// <summary>R-1062: the zones of the first ones are not in the expansion of their maps, their level is.</summary>
    public static int? TreasureExpansion(int level) => level is >= 60 and < 200 ? (level / 10) - 5 : null;

    /// <summary>R-1400: what stays above the loot.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(DutyRow duty, Language language)
    {
        ArgumentNullException.ThrowIfNull(duty);
        return duty.Support ? [new QuestInfoRow(Loc.Get(language, Text.DutySupport), Loc.Get(language, Text.AnswerYes)) { Compact = true }] : [];
    }

    /// <summary>R-1900: the part of the sheet that has the routes, after those of the loot.</summary>
    public const int RoutePage = 2000;

    /// <summary>R-1900: the routes then the versions of a variant dungeon, each with its state; a route that is found leads to its story.</summary>
    /// <param name="route">Whether a route is found, null when unknown; the same for <paramref name="version"/>.</param>
    /// <param name="done">Its usual version, null when unknown.</param>
    public static IReadOnlyList<QuestInfoRow> RouteRows(DutyRow duty, Func<uint, bool>? route, Func<uint, bool>? version, bool? done, Language language)
    {
        ArgumentNullException.ThrowIfNull(duty);
        QuestInfoRow Line(string name, bool? got, Text yes, Text no) => new(string.Empty, name)
        {
            Status = got is { } known ? known ? RowStatus.Owned : RowStatus.Missing : null,
            StatusText = got is { } told ? Loc.Get(language, told ? yes : no) : null,
        };
        string Heading(Text title, int? got, int total) => got is { } count ? $"{Loc.Get(language, title)} : {count} / {total}" : Loc.Get(language, title);
        var usual = Names.Capitalize(duty.Name) ?? string.Empty;
        return Areas.Sections(usual,
        [
            (Heading(Text.StepRoutes, route is null ? null : duty.Routes.Count(r => route(r.Id)), duty.Routes.Count),
                [.. duty.Routes.Select(r => Line(r.Name, route?.Invoke(r.Id), Text.RouteFound, Text.RouteLeft) with { Icon = r.Icon, Inside = route?.Invoke(r.Id) == true ? new InfoTarget(InfoKind.Route, r.Id) : null })]),
            (Heading(Text.StepVersions, version is null || done is null ? null : duty.Versions.Count(v => version(v.Id)) + (done == true ? 1 : 0), duty.Versions.Count + 1),
                duty.Versions.Count == 0 ? [] : [Line(usual, done, Text.CompletionComplete, Text.DutyLeft), .. duty.Versions.Select(v => Line(Names.Capitalize(v.Name) ?? string.Empty, version?.Invoke(v.Id), Text.CompletionComplete, Text.DutyLeft))]),
        ]);
    }

    /// <summary>R-1901: the story of a route; only its name while it is not known to be found.</summary>
    public static IReadOnlyList<QuestInfoRow> StoryRows(string name, string? story, bool found, Language language)
        => found && !string.IsNullOrWhiteSpace(story)
            ? [new QuestInfoRow(name) { IsHeader = true }, new QuestInfoRow(Loc.Get(language, Text.RouteStory), story.Trim()) { Wraps = true }]
            : [new QuestInfoRow(name) { IsHeader = true }];

    /// <summary>R-575.</summary>
    public static bool InDutyFinder(DutyRow duty)
    {
        ArgumentNullException.ThrowIfNull(duty);
        return duty.ContentType is not (TreasureType or NoviceType or DeepType or FieldType or VariantType);
    }

    /// <summary>R-1781: the steps of a dungeon that has a card of its own: its routes and its other versions, or its floors. Null for a reading that is not possible.</summary>
    public static IReadOnlyList<SideCount> Steps(DutyRow duty, bool done, Func<uint, bool>? route, Func<uint, bool>? achievement, Func<uint, bool>? version, Language language)
    {
        ArgumentNullException.ThrowIfNull(duty);
        var steps = new List<SideCount>();
        if (duty.Routes.Count > 0 && route is not null)
        {
            steps.Add(new SideCount(Loc.Get(language, Text.StepRoutes), duty.Routes.Count(r => route(r.Id)), duty.Routes.Count));
        }

        if (duty.Versions.Count > 0 && version is not null)
        {
            steps.Add(new SideCount(Loc.Get(language, Text.StepVersions), duty.Versions.Count(v => version(v.Id)) + (done ? 1 : 0), duty.Versions.Count + 1));
        }

        if (duty.Floors.Count > 0 && achievement is not null)
        {
            steps.Add(new SideCount(Loc.Get(language, Text.StepFloors), duty.Floors.Where(f => achievement(f.Achievement)).Select(f => f.Floor).DefaultIfEmpty(0).Max(), duty.Floors.Max(f => f.Floor)));
        }

        return steps;
    }

    /// <summary>R-573, R-574. <paramref name="route"/>, <paramref name="achievement"/>: null when not readable.</summary>
    public static RowExtra? Extra(DutyRow duty, Func<uint, bool>? route, Func<uint, bool>? achievement, Language language, Func<uint, bool>? version = null)
    {
        ArgumentNullException.ThrowIfNull(duty);
        if (duty.Routes.Count > 0)
        {
            return new RowExtra(
                Loc.Format(language, Text.DutyRoutes, route is null ? "?" : duty.Routes.Count(r => route(r.Id)), duty.Routes.Count),
                string.Join("\n\n", new[] { Marked(duty.Routes, route), Marked(duty.Versions, version) }.OfType<string>()) is { Length: > 0 } text ? text : null);
        }

        var source = Loc.Get(language, Text.DutyFromAchievements);
        if (duty.Floors.Count > 0)
        {
            object reached = achievement is null ? "?" : duty.Floors.Where(f => achievement(f.Achievement)).Select(f => f.Floor).DefaultIfEmpty(0).Max();
            return new RowExtra(Loc.Format(language, Text.DutyFloors, reached, duty.Floors.Max(f => f.Floor)), source);
        }

        return string.IsNullOrEmpty(duty.Place) ? null : new RowExtra(duty.Place);
    }

    private static readonly (string Category, Text Label)[] Types =
    [
        (Dungeon, Text.TabDungeons), (VariantDungeon, Text.DutyVariant), (DeepDungeon, Text.DutyDeep), (TreasureDungeon, Text.DutyTreasure), (Novice, Text.DutyNovice),
        (NormalTrial, Text.TrialNormal), (ExtremeTrial, Text.TrialExtreme), (UnrealTrial, Text.TrialUnreal),
        (NormalRaid, Text.RaidNormal), (SavageRaid, Text.RaidSavage), (AllianceRaid, Text.RaidAlliance), (ChaoticRaid, Text.RaidChaotic), (BozjaRaid, Text.RaidBozja),
        (UltimateRaid, Text.RaidUltimate),
    ];

    /// <summary>R-1750: the types in the order of the filter, with their name.</summary>
    public static IReadOnlyList<(string Category, Text Label)> TypeLabels => Types;

    /// <summary>R-577: the filter by type is the one by source.</summary>
    private static Facet TypeFacet(List<DutyRow> duties, Language language)
    {
        var typeOf = duties.ToDictionary(d => d.Id, d => (IReadOnlyList<string>)[Category(d.ContentType, d.UiCategory, d.EnglishName)]);
        var used = typeOf.Values.SelectMany(t => t).ToHashSet(StringComparer.Ordinal);
        return new Facet(FacetBuilder.TypeFacet, Text.FacetType, [.. Types.Where(t => used.Contains(t.Category)).Select(t => new FacetOption(t.Category, Loc.Get(language, t.Label)))], typeOf) { GroupOnly = true };
    }

    /// <summary>R-1400: none where nobody comes.</summary>
    private static IEnumerable<Facet> SupportOf(List<DutyRow> duties, Language language) => !duties.Exists(d => d.Support) ? [] :
    [
        new Facet(SupportFacet, Text.DutySupport, [new FacetOption(ItemFilters.Yes, Loc.Get(language, Text.AnswerYes)), new FacetOption(ItemFilters.No, Loc.Get(language, Text.AnswerNo))],
            duties.ToDictionary(d => d.Id, d => (IReadOnlyList<string>)[d.Support ? ItemFilters.Yes : ItemFilters.No])) { YesNo = true },
    ];

    private static bool IsUnreal(string? englishName) => englishName?.Contains("(Unreal)", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>R-540: the game's special events have no category.</summary>
    private static bool IsSpecialEvent(DutyRow row) => row.ContentType == 4 && string.IsNullOrWhiteSpace(row.UiCategory) && !IsUnreal(row.EnglishName);

    public static DutyCatalog Build(CollectibleKind kind, IEnumerable<DutyRow> rows, Language language)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var duties = rows
            .Where(r => r.Id != 0 && r.Instance != 0 && !string.IsNullOrWhiteSpace(r.Name) && KindOf(r) is { } own && (own == kind || Repeats(kind)) /* R-1570 */ && !IsSpecialEvent(r) && r.Public == (r.ContentType == FieldType))
            .DistinctBy(r => r.Id)
            .OrderBy(r => r.Expansion ?? int.MaxValue).ThenBy(r => r.ContentType).ThenBy(r => r.SortKey).ThenBy(r => r.Id)
            .ToList();
        return new DutyCatalog(
            [.. duties.Select((d, i) => new RawCollectible(d.Id, d.Name, d.Icon, i + 1))],
            new SourceMetadata(duties.ToDictionary(d => d.Id, d => (IReadOnlyList<SetSource>)
                [new SetSource(Category(d.ContentType, d.UiCategory, d.EnglishName), d.Level > 0 ? Loc.Format(language, Text.FishLevel, d.Level) : string.Empty) { Facts = new SourceFacts { Level = d.Level } }])),
            duties.Where(d => d.Expansion is >= 0).ToDictionary(d => d.Id, d => Expansions.Patch(d.Expansion!.Value)),
            duties.Where(d => !d.Public && d.Floors.Count == 0).ToDictionary(d => d.Id, d => d.Instance)) { Details = duties.ToDictionary(d => d.Id), Facets = [TypeFacet(duties, language), Weapons.LevelFacetOf([.. duties.Select(d => (d.Id, d.Level))]), .. SupportOf(duties, language)] };
    }
}

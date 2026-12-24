using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-762: <see cref="Place"/>: null when only the zone is known.</summary>
public sealed record MonsterZone(string Name, string? Region = null, int? Expansion = null, QuestPlace? Place = null)
{
    /// <summary>R-1232: every known spot, <see cref="Place"/> among them.</summary>
    public IReadOnlyList<QuestPlace> Places { get => field ?? (Place is null ? [] : [Place]); init; }
}

public sealed record MonsterDuty(string Name, uint Icon, InfoTarget? Inside, int? Expansion = null);

/// <summary>R-760: what the files say of a BNpcName row. <see cref="Rank"/>: 1 B, 2 A, 3 S, 0 none.</summary>
public sealed record MonsterRow(uint Id, string? Name)
{
    public uint Icon { get; init; }

    public int Rank { get; init; }

    public bool Contract { get; init; }

    public bool Log { get; init; }

    public IReadOnlyList<MonsterZone> Zones { get; init; } = [];

    public IReadOnlyList<MonsterDuty> Duties { get; init; } = [];

    /// <summary>R-855: the pages of the hunting log that ask for it, and how many.</summary>
    public IReadOnlyList<(string Page, int Count)> Hunts { get; init; } = [];

    /// <summary>What it drops.</summary>
    public IReadOnlyList<uint> Items { get; init; } = [];
}

/// <summary><see cref="Lines"/>: a BNpcName row → the line of its name.</summary>
public sealed record MonsterCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets,
    IReadOnlyDictionary<uint, MonsterRow> Details, IReadOnlyDictionary<uint, uint> Lines);

/// <summary>Spec F74.</summary>
public static class Monsters
{
    public const string HuntS = "Monster Hunt S";
    public const string HuntA = "Monster Hunt A";
    public const string HuntB = "Monster Hunt B";
    public const string Contract = "Monster Contract";
    public const string Log = "Monster Log";
    public const string Boss = "Monster Boss";
    public const string Known = "Monster Known";
    public const string NameOnly = "Monster Name Only";

    /// <summary>R-761: the sources, in their order.</summary>
    public static IReadOnlyDictionary<string, Text> Labels { get; } = new Dictionary<string, Text>
    {
        [HuntS] = Text.MonsterHuntS,
        [HuntA] = Text.MonsterHuntA,
        [HuntB] = Text.MonsterHuntB,
        [Contract] = Text.MonsterContract,
        [Log] = Text.MonsterLog,
        [Boss] = Text.MonsterBoss,
        [Known] = Text.MonsterKnown,
        [NameOnly] = Text.MonsterNameOnly,
    };

    private static MonsterZone Merged(IEnumerable<MonsterZone> same)
    {
        var all = same.ToList();
        var zone = all.Find(z => z.Place is not null) ?? all[0];
        return all.SelectMany(z => z.Places).Distinct().ToList() is { Count: > 1 } places ? zone with { Places = places } : zone;
    }

    public static MonsterCatalog Build(IEnumerable<MonsterRow> monsters)
    {
        ArgumentNullException.ThrowIfNull(monsters);
        var lines = new List<MonsterRow>();
        var lineOf = new Dictionary<uint, uint>();
        foreach (var same in monsters.Where(m => m.Id != 0 && !string.IsNullOrWhiteSpace(m.Name)).DistinctBy(m => m.Id).OrderBy(m => m.Id).GroupBy(m => m.Name!.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var all = same.ToList();
            foreach (var one in all)
            {
                lineOf[one.Id] = all[0].Id;
            }

            lines.Add(all.Count == 1 && all[0].Zones.Count < 2 ? all[0] : all[0] with
            {
                Icon = all.Select(m => m.Icon).FirstOrDefault(i => i != 0),
                Rank = all.Max(m => m.Rank),
                Contract = all.Exists(m => m.Contract),
                Log = all.Exists(m => m.Log),
                Zones = [.. all.SelectMany(m => m.Zones).GroupBy(z => z.Name, StringComparer.Ordinal).Select(Merged)], // R-762
                Duties = [.. all.SelectMany(m => m.Duties).DistinctBy(d => (d.Name, d.Inside))],
                Hunts = [.. all.SelectMany(m => m.Hunts).Distinct()],
                Items = [.. all.SelectMany(m => m.Items).Distinct()],
            });
        }

        var ordered = lines.OrderBy(m => m.Name!.Trim(), StringComparer.CurrentCultureIgnoreCase).ThenBy(m => m.Id).ToList();
        int? ExpansionOf(MonsterRow m) => m.Zones.Select(z => z.Expansion).FirstOrDefault(e => e is >= 0) ?? m.Duties.Select(d => d.Expansion).FirstOrDefault(e => e is >= 0);
        return new MonsterCatalog(
            [.. ordered.Select((m, i) => new RawCollectible(m.Id, m.Name, m.Icon, i + 1))],
            new SourceMetadata(ordered.ToDictionary(m => m.Id, SourcesOf)),
            ordered.Where(m => ExpansionOf(m) is not null).ToDictionary(m => m.Id, m => Expansions.Patch(ExpansionOf(m)!.Value)),
            [FacetBuilder.Region([.. ordered.Select(m => (m.Id, m.Zones.Select(z => z.Region).FirstOrDefault(r => !string.IsNullOrWhiteSpace(r)), ExpansionOf(m)))])],
            ordered.ToDictionary(m => m.Id),
            lineOf);
    }

    private static IEnumerable<string> KindsOf(MonsterRow m)
    {
        var known = false;
        foreach (var (kind, itIs) in new[] { (HuntS, m.Rank == 3), (HuntA, m.Rank == 2), (HuntB, m.Rank == 1), (Contract, m.Contract), (Log, m.Log), (Boss, m.Duties.Count > 0) })
        {
            if (itIs)
            {
                known = true;
                yield return kind;
            }
        }

        if (!known)
        {
            yield return m.Zones.Count + m.Items.Count > 0 ? Known : NameOnly;
        }
    }

    /// <summary>R-761, R-762: the places are said once.</summary>
    private static IReadOnlyList<SetSource> SourcesOf(MonsterRow m)
    {
        const int MaxNames = 3;
        var names = (m.Zones.Count > 0 ? m.Zones.Select(z => z.Name) : m.Duties.Select(d => d.Name)).Distinct(StringComparer.Ordinal).ToList();
        var where = string.Join(", ", names.Take(MaxNames)) + (names.Count > MaxNames ? "…" : string.Empty);
        var place = m.Zones.Select(z => z.Place).FirstOrDefault(p => p is not null);
        return [.. KindsOf(m).Select((k, i) => new SetSource(k, i == 0 ? where : string.Empty) { Place = place })];
    }

    /// <summary>R-775: what stays above.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(MonsterRow monster, Language language)
    {
        ArgumentNullException.ThrowIfNull(monster);
        var kinds = KindsOf(monster).ToList();
        return kinds[0] is NameOnly or Known ? [] : [new QuestInfoRow(Loc.Get(language, Text.FacetType), string.Join(", ", kinds.Select(k => Loc.Get(language, Labels[k]))))];
    }

    /// <summary>R-763, R-855: all that is known, on one page.</summary>
    /// <param name="stateOf">The state of a duty.</param>
    public static IReadOnlyList<QuestInfoRow> Rows(MonsterRow monster, Func<uint, LootItem?> itemOf, Func<InfoTarget, QuestState?> stateOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(monster);
        ArgumentNullException.ThrowIfNull(itemOf);
        ArgumentNullException.ThrowIfNull(stateOf);
        var rows = new List<QuestInfoRow> { new(Names.Capitalize(monster.Name?.Trim()) ?? string.Empty) { IsHeader = true } };
        void Section(Text title, IEnumerable<QuestInfoRow> lines)
        {
            var all = lines.ToList();
            if (all.Count > 0)
            {
                rows.Add(new QuestInfoRow(Loc.Get(language, title)) { IsHeader = true });
                rows.AddRange(all);
            }
        }

        if (monster.Zones.Count > 0)
        {
            rows.AddRange(InfoTable.Section(
                Loc.Get(language, Text.MonsterPlaces),
                [new(Text.ColumnZone, 0f, true), new(Text.FacetRegion, 0.5f)],
                [.. monster.Zones.Select(z => (new QuestInfoRow(string.Empty, z.Name) { Place = z.Place }, (IReadOnlyList<InfoCell>)[new InfoCell(z.Name), new InfoCell(z.Region ?? string.Empty)]))],
                language));
        }

        Section(Text.MonsterDuties, monster.Duties.Select(d => new QuestInfoRow(string.Empty, d.Name)
        {
            Icon = d.Icon,
            Inside = d.Inside,
            Status = d.Inside is { } at ? stateOf(at)?.Status : null,
            StatusText = d.Inside is { } of ? stateOf(of)?.Text : null,
        }));
        Section(Text.LootTitle, monster.Items.Select(itemOf).OfType<LootItem>().Select(i => Loot.Line(i) with { Inside = new InfoTarget(InfoKind.Item, i.Id) }));
        Section(Text.MonsterLog, monster.Hunts.Select(h => new QuestInfoRow(string.Empty, h.Page) { Quantity = $"{QuestInfo.Number(h.Count, language)}x" }));
        return rows;
    }
}

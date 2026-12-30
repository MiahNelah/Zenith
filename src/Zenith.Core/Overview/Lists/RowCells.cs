using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Sources;

namespace Zenith.Core.Overview;

/// <summary>What the cells of a line are made from. <see cref="Extra"/>: F53.</summary>
public sealed record RowFacts(IReadOnlyList<SetSource> Sources, string? Extra, Func<string, string> Category, Func<SetSource, string> Label)
{
    public uint Id { get; init; }

    /// <summary>R-951: for the sort only.</summary>
    public RowStatus Status { get; init; } = RowStatus.Unknown;

    public int Points { get; init; }

    public RestorationState Restoration { get; init; }
}

/// <summary>A column and what a line writes in it.</summary>
public sealed record ListCell(ListColumn Column, Func<RowFacts, string> Value)
{
    /// <summary>R-951: what sorts it, null for nothing; without it the text does.</summary>
    public Func<RowFacts, double?>? Order { get; init; }
}

/// <summary>Spec R-900, R-901: the columns of each tab after the common ones.</summary>
public static class RowCells
{
    /// <summary>Where it comes from, then how.</summary>
    public static IReadOnlyList<ListCell> Generic { get; } = Numbered(Text(Localization.Text.ColumnSource, 90f, 1f, Categories), Text(Localization.Text.ColumnDetail, 150f, 9f, Labels));

    /// <summary>R-1355: the same, hidden at first: the tab has more telling columns.</summary>
    private static readonly IReadOnlyList<ListCell> Aside = [.. Generic.Select(Hidden)];

    private static readonly ListCell Level = Number(Localization.Text.InfoLevel, 50f, f => f.Level);

    private static readonly IReadOnlyList<ListCell> Gear = Numbered(
        Text(Localization.Text.ColumnCategory, 90f, 1f, Categories, FacetBuilder.TypeFacet), Level, Number(Localization.Text.ColumnItemLevel, 72f, f => f.ItemLevel));

    private static readonly IReadOnlyList<ListCell> Items = Numbered(Text(Localization.Text.ColumnObtained, 150f, 6f, Ways, Origins.OriginFacet));

    private static readonly IReadOnlyList<ListCell> Trials = Numbered(DutyType(), Level);

    private static readonly IReadOnlyList<ListCell> Dungeons = Numbered(DutyType(), Text(Localization.Text.ColumnProgress, 110f, 1f, f => f.Extra ?? string.Empty), Level);

    private static readonly IReadOnlyList<ListCell> Alone = Numbered(Text(Localization.Text.ColumnProgress, 110f, 1f, f => f.Extra ?? string.Empty), Level);

    private static readonly IReadOnlyList<ListCell> Raids = Numbered(DutyType(), Text(Localization.Text.InfoPlace, 110f, 2f, f => f.Extra ?? string.Empty), Level);

    private static readonly IReadOnlyList<ListCell> Zones = Numbered( // R-1181
        Fact(Localization.Text.AreaUnlock, 170f, 2f, f => f.Type), Level,
        Text(Localization.Text.InfoRewards, 90f, 0f, f => f.Extra ?? string.Empty) with { Order = f => Share(f.Extra) }); // R-1367

    private static readonly IReadOnlyList<ListCell> Ranks = Numbered( // R-1540
        Text(Localization.Text.ColumnRegion, 120f, 2f, Categories, FacetBuilder.RegionFacet), Fact(Localization.Text.NativeExpansion, 110f, 1f, f => f.Expansion, Groupings.Expansion),
        Text(Localization.Text.VoyageRank, 60f, 0f, f => NotePart(f.Extra, 0)) with { Order = f => Rank(f.Extra) },
        Text(Localization.Text.ColumnProgress, 100f, 0f, f => NotePart(f.Extra, 1)) with { Order = f => Share(NotePart(f.Extra, 1)) });

    private static readonly Dictionary<CollectibleKind, IReadOnlyList<ListCell>> Tabs = new()
    {
        [CollectibleKind.Weapon] = Gear,
        [CollectibleKind.Tool] = Gear,
        [CollectibleKind.Armour] = Numbered(Text(Localization.Text.ColumnCategory, 90f, 1f, Categories), Level, Number(Localization.Text.ColumnItemLevel, 72f, f => f.ItemLevel)),
        [CollectibleKind.Trial] = Trials,
        [CollectibleKind.Instance] = Numbered(DutyType(), Text(Localization.Text.ColumnDetail, 110f, 2f, f => f.Extra ?? string.Empty), Level), // R-1570
        [CollectibleKind.Dungeon] = Dungeons,
        [CollectibleKind.VariantDungeon] = Alone, // R-1780
        [CollectibleKind.DeepDungeon] = Alone,
        [CollectibleKind.TreasureDungeon] = Numbered(Level), // R-2210
        [CollectibleKind.Raid] = Raids,
        [CollectibleKind.AllianceRaid] = Trials, // R-1740
        [CollectibleKind.Quest] = Numbered(
            Fact(Localization.Text.FacetType, 120f, 2f, f => f.Type, FacetBuilder.TypeFacet),
            Fact(Localization.Text.NativeExpansion, 100f, 1f, f => f.Expansion, Groupings.Expansion),
            Fact(Localization.Text.ColumnJournal, 130f, 2f, f => f.Place),
            Level),
        [CollectibleKind.Leve] = Numbered(Text(Localization.Text.ColumnClass, 100f, 1f, Categories, FacetBuilder.JobFacet), Fact(Localization.Text.InfoPlace, 130f, 2f, f => f.Place), Level),
        [CollectibleKind.Fish] = Numbered(Text(Localization.Text.ColumnMethod, 90f, 1f, Categories), Text(Localization.Text.ColumnOrigin, 160f, 3f, PlaceOrLabel), Level),
        [CollectibleKind.Vista] = Numbered(
            Text(Localization.Text.ColumnRegion, 90f, 1f, Categories, FacetBuilder.RegionFacet),
            Fact(Localization.Text.InfoPlace, 130f, 2f, f => f.Place),
            Fact(Localization.Text.ColumnEmote, 70f, 1f, f => f.Emote),
            Fact(Localization.Text.ColumnHours, 80f, 0f, f => f.Hours)),
        [CollectibleKind.Craft] = Numbered(
            Text(Localization.Text.ColumnCategory, 90f, 1f, Categories),
            Fact(Localization.Text.ColumnBook, 100f, 1f, f => f.Book),
            Fact(Localization.Text.InfoLevel, 84f, 0f, LevelAndStars) with { Order = Lowest(f => f.Level <= 0 ? null : f.Level + (Math.Min(f.Stars, 9) / 10d)) }),
        [CollectibleKind.HuntingLog] = Numbered(Text(Localization.Text.ColumnClass, 130f, 1f, Categories, FacetBuilder.JobFacet), Text(Localization.Text.InfoPlace, 170f, 3f, Labels)), // R-1415
        [CollectibleKind.Delivery] = Ranks,
        [CollectibleKind.Tribe] = Ranks,
        [CollectibleKind.Job] = Numbered( // R-1561
            Text(Localization.Text.FacetType, 150f, 2f, Categories, FacetBuilder.TypeFacet),
            Text(Localization.Text.InfoLevel, 80f, 0f, f => NotePart(f.Extra, 0)) with { Order = f => Rank(f.Extra) },
            Text(Localization.Text.ColumnExperience, 160f, 0f, f => NotePart(f.Extra, 1)) with { Order = f => Share(NotePart(f.Extra, 1)) }),
        [CollectibleKind.AetherCurrent] = Numbered(Text(Localization.Text.ColumnRegion, 130f, 2f, Categories, FacetBuilder.RegionFacet), Fact(Localization.Text.NativeExpansion, 120f, 1f, f => f.Expansion, Groupings.Expansion),
            Text(Localization.Text.CurrentsUnlocked, 90f, 0f, f => f.Extra ?? string.Empty) with { Order = f => Share(f.Extra) }), // R-1405
        [CollectibleKind.Voyage] = Numbered(Text(Localization.Text.FacetType, 100f, 1f, Categories, FacetBuilder.TypeFacet), Fact(Localization.Text.VoyageSea, 150f, 2f, f => f.Place, Voyages.SeaFacet), Number(Localization.Text.VoyageRank, 50f, f => f.Level)), // R-1330
        [CollectibleKind.Event] = Numbered(
            Text(Localization.Text.FacetType, 120f, 1f, Categories, FacetBuilder.TypeFacet),
            Fact(Localization.Text.EventYear, 120f, 1f, f => f.Years, GameEvents.YearFacet) with { Order = Lowest(f => RowSorts.Positive(f.Level)) },
            Fact(Localization.Text.EventDates, 170f, 1f, f => f.Type)), // R-1332, R-1369
        [CollectibleKind.Fate] = Numbered(Fact(Localization.Text.InfoPlace, 150f, 2f, f => f.Place), Level),
        [CollectibleKind.Monster] = Numbered(Text(Localization.Text.ColumnCategory, 120f, 1f, Categories), Text(Localization.Text.InfoPlace, 150f, 2f, Labels)),
        [CollectibleKind.Npc] = Numbered(
            Hidden(Text(Localization.Text.ColumnCategory, 120f, 1f, Categories, FacetBuilder.TypeFacet)), // R-1136: the four columns say it
            Fact(Localization.Text.NpcTitle, 120f, 1f, f => f.Type),
            Fact(Localization.Text.InfoPlace, 150f, 2f, f => f.Place)),
        [CollectibleKind.Memento] = Aside, // R-1411: nothing to say of them
        [CollectibleKind.Gardening] = [.. Items.Select(Hidden)], // R-1379
        [CollectibleKind.Beast] = Aside,
        [CollectibleKind.TripleTriadCard] = Aside,
        [CollectibleKind.Achievement] = Numbered(Hidden(Text(Localization.Text.ColumnCategory, 110f, 1f, Categories)), Hidden(Text(Localization.Text.ColumnDetail, 130f, 1f, Labels)), Fact(Localization.Text.ColumnCondition, 200f, 5f, f => f.Condition)), // R-1213
        [CollectibleKind.Title] = Numbered(Text(Localization.Text.ColumnCategory, 110f, 1f, Categories), Text(Localization.Text.ColumnAchievement, 170f, 3f, Labels)),
        [CollectibleKind.PortraitFrame] = Numbered(Text(Localization.Text.ColumnCategory, 110f, 1f, Categories), Text(Localization.Text.ColumnCondition, 170f, 3f, Labels)),
    };

    public static IReadOnlyList<ListCell> Of(CollectibleKind kind) => Tabs.GetValueOrDefault(kind) ?? (Areas.Kinds.Contains(kind) ? Zones : MiscItems.Kinds.Contains(kind) ? Items : Generic);

    public static IReadOnlyList<ListColumn> Columns(IReadOnlyList<ListCell> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        return [.. cells.Select(c => c.Column)];
    }

    public static IReadOnlyList<string> Values(IReadOnlyList<ListCell> cells, RowFacts facts)
    {
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(facts);
        return [.. cells.Select(c => c.Value(facts))];
    }

    /// <summary>R-505, R-536: the stages of a relic, then the job unless the lines are pieces of armour.</summary>
    public static IReadOnlyList<ListColumn> Relics(IReadOnlyList<RelicLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        const float Dot = 15f;
        var stages = new ListColumn(ListColumnKind.Steps, Localization.Text.ColumnStages, Math.Max(60f, lines.Select(l => l.Stages.Count).DefaultIfEmpty().Max() * Dot));
        return lines.All(l => l.Name is not null) ? [stages] : [stages, new ListColumn(ListColumnKind.Cell, Localization.Text.ColumnClass, 110f, 1f) { Cell = 0, Group = FacetBuilder.JobFacet }];
    }

    /// <summary>R-670: the rank of a stage.</summary>
    public static IReadOnlyList<ListColumn> Stage { get; } = [new ListColumn(ListColumnKind.Cell, Localization.Text.ColumnStage, 60f) { Cell = 0 }];

    /// <summary>R-405: where the item is, what it is for, which one.</summary>
    public static IReadOnlyList<ListColumn> Advice { get; } =
    [
        new ListColumn(ListColumnKind.Cell, Localization.Text.ColumnWhere, 140f, 1f) { Cell = 0 },
        new ListColumn(ListColumnKind.Cell, Localization.Text.ColumnCollection, 110f, 1f) { Cell = 1 },
        new ListColumn(ListColumnKind.Cell, Localization.Text.ColumnDetail, 170f, 2f) { Cell = 2 },
    ];

    private static ListCell[] Numbered(params ListCell[] cells) => [.. cells.Select((c, i) => c with { Column = c.Column with { Cell = i } })];

    private static ListCell Hidden(ListCell cell) => cell with { Column = cell.Column with { Optional = true } };

    private static ListCell Text(Text heading, float width, float share, Func<RowFacts, string> value, string? group = null)
        => new(new ListColumn(ListColumnKind.Cell, heading, width, share) { Group = group }, value);

    private static ListCell Fact(Text heading, float width, float share, Func<SourceFacts, string?> value, string? group = null)
        => Text(heading, width, share, f => Joined(", ", f.Sources.Select(s => s.Facts is { } facts ? value(facts) : null)), group);

    private static ListCell Number(Text heading, float width, Func<SourceFacts, int> value)
    {
        var cell = Fact(heading, width, 0f, f => value(f) > 0 ? value(f).ToString(CultureInfo.InvariantCulture) : null);
        return cell with { Column = cell.Column with { Right = true }, Order = Lowest(f => RowSorts.Positive(value(f))) };
    }

    /// <summary>R-951: of several sources, the lowest value.</summary>
    private static Func<RowFacts, double?> Lowest(Func<SourceFacts, double?> value) => f => f.Sources.Min(s => s.Facts is { } facts ? value(facts) : null);

    /// <summary>R-1367: "3 / 12" as a share, null when it says nothing.</summary>
    private static double? Share(string? count)
        => (count ?? string.Empty).Split('/') is [var owned, var total] && int.TryParse(owned, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var some)
            && int.TryParse(total, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var all) && all > 0 ? (double)some / all : null;

    /// <summary>R-1540: the rank, then the points.</summary>
    private static string NotePart(string? note, int part) => (note ?? string.Empty).Split(Standings.Joint).ElementAtOrDefault(part) ?? string.Empty;

    /// <summary>R-1540: the ranks, then what is earned of the next one.</summary>
    private static double? Rank(string? note)
        => int.TryParse(NotePart(note, 0).Split('/')[0], NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var rank) ? rank + (0.99 * Math.Min(1d, Share(NotePart(note, 1)) ?? 0d)) : null;

    /// <summary>R-577: the source of a duty is its type.</summary>
    private static ListCell DutyType() => Text(Localization.Text.FacetType, 110f, 1f, Categories, FacetBuilder.TypeFacet);

    private static string Joined(string separator, IEnumerable<string?> texts)
        => string.Join(separator, texts.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.Ordinal));

    private static string Categories(RowFacts facts) => Joined(", ", facts.Sources.Where(s => s.Category != MiscItems.Item).Select(s => facts.Category(s.Category)));

    private static string Labels(RowFacts facts) => Joined("; ", facts.Sources.Select(facts.Label).Append(facts.Extra));

    private static string Ways(RowFacts facts) => Joined(", ", [Categories(facts), .. facts.Sources.Select(facts.Label), facts.Extra]);

    private static string PlaceOrLabel(RowFacts facts) => Joined(", ", facts.Sources.Select(s => s.Facts is { } known ? known.Place : facts.Label(s)));

    private static string? LevelAndStars(SourceFacts facts)
        => facts.Level <= 0 ? null : facts.Level.ToString(CultureInfo.InvariantCulture) + (facts.Stars > 0 ? $" {new string('★', Math.Min(facts.Stars, 9))}" : string.Empty);
}

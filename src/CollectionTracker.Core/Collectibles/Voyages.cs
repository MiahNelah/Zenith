using System.Globalization;
using System.Text.RegularExpressions;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1330: an item a sector may give. <see cref="Tier"/>: 0 when not known; <see cref="Max"/>: 0 for a quantity that is not known.</summary>
public sealed record VoyageDrop(uint Item, int Tier, int Min, int Max);

/// <summary>R-1330: what the files of LuminaSupplemental say, by line of the tab.</summary>
/// <param name="From">The sector whose exploration opens each one.</param>
public sealed record VoyageData(IReadOnlyDictionary<uint, IReadOnlyList<VoyageDrop>> Drops, IReadOnlyDictionary<uint, uint> From)
{
    public static VoyageData Empty { get; } = new(new Dictionary<uint, IReadOnlyList<VoyageDrop>>(), new Dictionary<uint, uint>());
}

/// <summary>R-1330: a sector of the voyages. <see cref="Id"/>: see <see cref="Voyages.AirshipLine"/>.</summary>
public sealed record SectorRow(uint Id, bool Airship, string? Name, string? Sea, int Rank, int Minutes, uint Icon);

public sealed record VoyageCatalog(IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyList<Facet> Facets, IReadOnlyDictionary<uint, SectorRow> Details, VoyageData Data);

/// <summary>Spec F130: the voyages of the free companies' airships and submersibles.</summary>
public static partial class Voyages
{
    public const string Submersible = "Submersible";
    public const string Airship = "Airship";
    public const string SeaFacet = "voyage.sea";

    /// <summary>The first sector of the airships has the number 0, which is no line.</summary>
    private const uint FirstAirship = 1000;

    public static IReadOnlyDictionary<string, Text> Labels { get; } = new Dictionary<string, Text> { [Submersible] = Text.VoyageSubmersible, [Airship] = Text.VoyageAirship };

    public static uint AirshipLine(uint point) => FirstAirship + point;

    /// <summary>The files as they are; a missing one says nothing.</summary>
    public static VoyageData Parse(string? submersibleDrops, string? airshipDrops, string? submersibleUnlocks, string? airshipUnlocks)
    {
        static List<uint[]> Read(string? csv, params string[] columns) => string.IsNullOrWhiteSpace(csv) ? [] : SupplementalCsv.Read(csv, columns);
        var drops = Read(submersibleDrops, "SubmarineExplorationId", "ItemId", "LootTier", "PoorMin", "NormalMin", "NormalMax", "OptimalMax")
            .Where(r => r[0] is not 0 and < FirstAirship)
            .Select(r => (Line: r[0], Drop: new VoyageDrop(r[1], (int)r[2], (int)(r[3] == 0 ? r[4] : Math.Min(r[3], r[4])), (int)Math.Max(r[5], r[6]))))
            .Concat(Read(airshipDrops, "AirshipExplorationPointId", "ItemId").Select(r => (Line: AirshipLine(r[0]), Drop: new VoyageDrop(r[1], 0, 0, 0))));
        var from = Read(submersibleUnlocks, "SubmarineExplorationId", "SubmarineExplorationUnlockId").Where(r => r[1] != 0).Select(r => (Line: r[0], By: r[1]))
            .Concat(Read(airshipUnlocks, "AirshipExplorationPointId", "AirshipExplorationPointUnlockId").Where(r => r[1] != 0).Select(r => (Line: AirshipLine(r[0]), By: AirshipLine(r[1]))))
            .Where(r => r.Line != r.By);
        return new VoyageData(
            drops.Where(d => d.Drop.Item != 0).GroupBy(d => d.Line).ToDictionary(g => g.Key, g => (IReadOnlyList<VoyageDrop>)[.. g.Select(d => d.Drop).DistinctBy(d => d.Item).OrderBy(d => d.Tier)]),
            from.GroupBy(f => f.Line).ToDictionary(g => g.Key, g => g.First().By));
    }

    /// <summary>The name of an airship's sector without its number: "Sea of Clouds 1", "Mer de nuages - secteur 1".</summary>
    public static string SeaOf(string sector)
    {
        ArgumentNullException.ThrowIfNull(sector);
        return Numbered().Replace(sector, string.Empty).Trim() is { Length: > 0 } sea ? sea : sector.Trim();
    }

    public static VoyageCatalog Build(IEnumerable<SectorRow> sectors, VoyageData data, Language language)
    {
        ArgumentNullException.ThrowIfNull(sectors);
        ArgumentNullException.ThrowIfNull(data);
        var all = sectors.Where(s => s.Id != 0 && !string.IsNullOrWhiteSpace(s.Name)).DistinctBy(s => s.Id).OrderBy(s => s.Airship).ThenBy(s => s.Id).ToList();
        var seas = all.Select(s => s.Sea?.Trim()).Where(s => !string.IsNullOrEmpty(s)).Distinct(StringComparer.Ordinal).ToList();
        string[] types = [.. new[] { Submersible, Airship }.Where(t => all.Exists(s => TypeOf(s) == t))];
        return new VoyageCatalog(
            [.. all.Select((s, i) => new RawCollectible(s.Id, s.Name!.Trim(), s.Icon, i + 1))],
            new SourceMetadata(all.ToDictionary(s => s.Id, s => (IReadOnlyList<SetSource>)[new SetSource(TypeOf(s), s.Sea?.Trim() ?? string.Empty) { Facts = new SourceFacts { Level = s.Rank, Place = s.Sea?.Trim() } }])),
            [
                new Facet(FacetBuilder.TypeFacet, Text.FacetType, [.. types.Select(t => new FacetOption(t, Loc.Get(language, Labels[t])))], all.ToDictionary(s => s.Id, s => (IReadOnlyList<string>)[TypeOf(s)])) { GroupOnly = true },
                new Facet(SeaFacet, Text.VoyageSea, [.. seas.Select(s => new FacetOption(s!, s!))], all.ToDictionary(s => s.Id, s => (IReadOnlyList<string>)(string.IsNullOrWhiteSpace(s.Sea) ? [] : [s.Sea.Trim()]))),
            ],
            all.ToDictionary(s => s.Id),
            data);
    }

    private static string TypeOf(SectorRow sector) => sector.Airship ? Airship : Submersible;

    /// <summary>R-1331: what stays at the top.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(SectorRow sector, VoyageCatalog catalog, Language language)
    {
        ArgumentNullException.ThrowIfNull(sector);
        ArgumentNullException.ThrowIfNull(catalog);
        var rows = new List<QuestInfoRow> { new(Loc.Get(language, Text.FacetType), Loc.Get(language, Labels[TypeOf(sector)])) };
        if (!string.IsNullOrWhiteSpace(sector.Sea))
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.VoyageSea), sector.Sea.Trim()));
        }

        if (sector.Rank > 0)
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.VoyageRank), sector.Rank.ToString(CultureInfo.InvariantCulture)));
        }

        if (sector.Minutes > 0)
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.VoyageDuration), Duration(sector.Minutes)));
        }

        if (catalog.Data.From.TryGetValue(sector.Id, out var from) && catalog.Details.TryGetValue(from, out var before))
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.VoyageAfter), before.Name!.Trim()) { Inside = Page(from) });
        }

        return rows;
    }

    /// <param name="priceOf">What a merchant gives for one, 0 when he takes none.</param>
    /// <summary>R-1331: the loot by tier, then the sectors it opens.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(SectorRow sector, VoyageCatalog catalog, Func<uint, LootItem?> itemOf, Func<uint, uint> priceOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(sector);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(itemOf);
        ArgumentNullException.ThrowIfNull(priceOf);
        var drops = catalog.Data.Drops.GetValueOrDefault(sector.Id, []);
        InfoCell Price(uint item) => priceOf(item) is > 0 and var price ? new InfoCell(string.Empty) { Tags = [new PriceTag(0, string.Empty, QuestInfo.GilIcon, QuestInfo.Number(price, language))] } : new InfoCell(string.Empty);
        IReadOnlyList<QuestInfoRow> Table(IEnumerable<VoyageDrop> tier) => [.. InfoTable.Section(
            string.Empty,
            [new(Text.InfoItem, 0f, true), new(Text.ColumnQuantity, 0.62f), new(Text.ColumnSellPrice, 0.84f) { End = true }],
            [.. tier.Select(d => (Drop: d, Item: itemOf(d.Item))).Where(d => d.Item is not null)
                .Select(d => (Merchants.Line(d.Item!), (IReadOnlyList<InfoCell>)[new InfoCell(d.Item!.Name, d.Item.Icon), new InfoCell(Quantity(d.Drop) ?? string.Empty), Price(d.Drop.Item)]))],
            language)];
        return
        [
            new QuestInfoRow(sector.Name?.Trim() ?? string.Empty) { IsHeader = true },
            .. drops.GroupBy(d => d.Tier).Select(g => (Title: g.Key == 0 ? Loc.Get(language, Text.LootTitle) : Loc.Format(language, Text.VoyageTier, g.Key), Rows: Table(g))).Where(t => t.Rows.Count > 1)
                .SelectMany(t => t.Rows.Skip(1).Prepend(t.Rows[0] with { Label = t.Title })),
            .. Areas.Sections(string.Empty, [
                (Loc.Get(language, Text.VoyageOpens), (IReadOnlyList<QuestInfoRow>)[.. catalog.Data.From.Where(f => f.Value == sector.Id).Select(f => catalog.Details.GetValueOrDefault(f.Key)).OfType<SectorRow>().OrderBy(s => s.Id)
                    .Select(s => new QuestInfoRow(string.Empty, s.Name!.Trim()) { Icon = s.Icon, Inside = Page(s.Id) })]),
            ]).Skip(1),
        ];
    }

    public static InfoTarget Page(uint line) => new(InfoKind.Voyage, line, CollectibleKind.Voyage);

    private static string? Quantity(VoyageDrop drop) => drop.Max <= 1 ? null : drop.Min >= drop.Max ? $"x{drop.Max}" : $"x{Math.Max(1, drop.Min)}-{drop.Max}";

    private static string Duration(int minutes) => minutes % 60 == 0 ? $"{minutes / 60} h" : minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00}";

    [GeneratedRegex(@"\s*(?:[-–] .*)?[0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex Numbered();
}

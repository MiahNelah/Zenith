using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;
using Zenith.Core.Search;
using Zenith.Game;
using Zenith.Services;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Ui;

/// <summary>Spec R-693: the pages of the details window.</summary>
internal sealed class DetailCards(IDataManager data, GameDataCatalog catalog, QuestCards states, CraftState character, DetailCards? client = null)
{
    private readonly Task<UseReader> uses = client is null ? Task.Run(() => new UseReader(data, catalog.Origins, EmbeddedSources.LoadFishing()) { Company = () => character.Company }) : InAsync(client.uses, u => u.In(data, catalog.Origins)); // ready before the first page, without holding the game

    /// <summary>R-1483: what does not depend on the language is made once.</summary>
    private static async Task<T> InAsync<T>(Task<T> own, Func<T, T> told) => told(await own.ConfigureAwait(false));

    /// <summary>R-1472: what the first pages would wait for; only the game's data, never what the character has.</summary>
    public void Prepare()
    {
        Task.WaitAll(uses, links);
        _ = (spots.Value, projects.Value, outfitsOf.Value, mapLevels.Value);
        states.Prepare();
    }

    /// <summary>Not <see cref="GameDataCatalog.ItemTabs"/>: a fish that unlocks a minion is there under the minion.</summary>
    private readonly Dictionary<uint, uint> fishLines = client?.fishLines ?? catalog.Fish.Items.Where(f => Fishing.IsLogged(f.Key)).GroupBy(f => f.Value, f => f.Key).ToDictionary(f => f.Key, f => f.First());

    private readonly Lazy<IReadOnlyDictionary<uint, IReadOnlyList<QuestPlace>>> spots = client?.spots ?? new(() => AreaReader.TreasureSpots(data)); // F117; R-1483: only numbers and places

    private AreaCards areas => field ??= new AreaCards(catalog, states) { Single = Single, HidesQuest = HidesQuest, Outfits = Outfits, QuestStateOf = QuestStateOf, Known = KnownLines };

    /// <summary>R-1449: null in the client's language.</summary>
    public Func<uint, AreaLines?>? KnownLines { get; init; }

    public AreaLines? AreaLinesOf(uint zone) => areas.LinesOf(zone);

    public OutfitView? Outfits { get; init; }

    private AreaRow? AreaOf(InfoTarget target) => catalog.Areas.GetValueOrDefault(target.Tab)?.Details.GetValueOrDefault(target.Id);

    /// <summary>The first line is the title.</summary>
    public IReadOnlyList<QuestInfoRow> For(InfoTarget target) => target.Kind switch
    {
        InfoKind.Duty when target.Part == Duties.RoutePage => DutyOf(target) is { } variant
            ? Duties.RouteRows(variant, Followed(t => t.RouteTest), Followed(t => t.VersionTest), Followed(t => t.UnlockTest(CollectibleKind.VariantDungeon))?.Invoke(variant.Id), L.Language) : [], // R-1900
        InfoKind.Duty => LootOf(target),
        InfoKind.Route => RouteOf(target.Id) is { } route ? Duties.StoryRows(route.Name.ExtractText(), Say(route.Description), Followed(t => t.RouteTest)?.Invoke(target.Id) == true, L.Language) : [], // R-1901
        InfoKind.Fate => catalog.Fates.Details.TryGetValue(target.Id, out var fate) ? FateOf(fate) : [],
        InfoKind.Voyage => catalog.Voyages.Details.TryGetValue(target.Id, out var sector) ? Voyages.Rows(sector, catalog.Voyages, Single, i => data.GetExcelSheet<Item>().GetRowOrDefault(i)?.PriceLow ?? 0, L.Language) : [], // R-1331
        InfoKind.Event => catalog.Events.Shown(target) is { } shown ? GameEvents.Rows(shown.Line, shown.Run, catalog.Events, Given(shown.Run), QuestStateOf, L.Language) : [], // R-1370
        InfoKind.AetherCurrent => ZoneOf(target.Id) is { } zone ? AetherCurrents.Rows(zone, QuestStateOf, L.Language) : [], // R-1406
        InfoKind.HuntingLog => PageOf(target.Id) is { } log ? HuntingLogs.Rows(log, LogOf(log), LogDone(log), L.Language) : [], // R-1417
        InfoKind.Standing when target.Part == Standings.QuestPage => RankedOf(target) is { } ranked ? Standings.Quests(ranked, QuestStateOf, L.Language) : [], // R-1552
        InfoKind.Standing when target.Part == Standings.GoodsPage => RankedOf(target) is { } ranked ? GoodsOf(ranked) : [], // R-1580, R-1582
        InfoKind.Standing => RankedOf(target) is { } ranked ? Standings.Rows(ranked, StandingOf(target.Tab, ranked), i => Single(i) is { } gift ? (gift.Name, gift.Icon) : null, L.Language) : [], // R-1543
        InfoKind.Job => JobOf(target.Id) is { } job ? JobPage(job, target.Part ?? 0) : [], // F166
        InfoKind.Container => ItemOf(target.Id) is { } coffer ? Loot.Contents(coffer, L.Language) : [],
        InfoKind.Item when ProjectOf(target.Id) is { } project => WorkshopOf(project), // R-1295
        InfoKind.Item => ItemOf(target.Id) is { } item ? WithTold(item, OriginsOf(target.Id), sheets.LineOf(target.Id)) : [], // R-1322
        InfoKind.Use => UsePage(target.Id), // R-727
        InfoKind.Leve => LeveOf(target.Id) is { } leve ? LeveInfo.Rows(leve, (LevePage)(target.Part ?? 0), L.Language) : [], // R-790
        InfoKind.Fish => FishOf(target.Id), // R-730
        InfoKind.Desynthesis or InfoKind.Reduction => SalvageOf(target.Id, target.Kind == InfoKind.Desynthesis), // R-740
        InfoKind.Monster => MonsterOf(target), // R-763
        InfoKind.Workshop => WorkshopOf(target.Id), // R-780
        InfoKind.Node => NodeOf(target.Id), // R-2454
        InfoKind.Sources => SheetOf(target), // R-706, R-1324
        InfoKind.Merchant => MerchantOf(target), // R-1030
        InfoKind.Area => AreaOf(target) is { } area ? areas.Rows(area, (AreaPage)(target.Part ?? 0)) : [], // R-1183
        InfoKind.Hunt => HuntOf(target.Id), // R-1242
        InfoKind.Spots => SpotsOf(target), // R-1190, R-1230
        InfoKind.Outfit => EntryOf(target.Id) is { } entry ? OutfitOf(entry, (OutfitPart)(target.Part ?? 0)) : [], // F156
        InfoKind.Prizes => GameOf(target.Id) is { } game ? Prizes.Rows(catalog.Origins.NameOf(game), game, target.Part, Won, L.Language) : [], // R-1151
        _ => RecipeOf(target.Id),
    };

    /// <summary>R-1334: what the sources give to an event.</summary>
    private IReadOnlyList<(string Title, IReadOnlyList<QuestInfoRow> Rows)> Given(EventRow run) => areas.ObtainedFrom(s => s.Event != 0 && catalog.Events.Calendar.SameEvent(s.Event, run.Id));

    private CollectionSheets sheets => field ??= new CollectionSheets(data, catalog) { Single = Single, RecipeFor = RecipeFor, HoursOf = VistaHours, WeatherOf = VistaWeather, GateOf = VistaGate };

    private readonly Task<SourceLinks> links = client is null ? Task.Run(() => new SourceLinks(data, catalog)) : InAsync(client.links, l => l.In(data, catalog)); // ready before the first page

    /// <summary>R-2490: what opens a vista, null for one that waits for no other.</summary>
    public Func<uint, VistaGate?> VistaGate { get; init; } = _ => null;

    private HoursState VistaHours(uint vista) => Vistas.StateOf(catalog.Vistas.Sources.For(vista), EorzeaClock.Minute(DateTimeOffset.UtcNow), Notice());

    /// <summary>R-2131.</summary>
    public Func<SeenWeather?> Seen { get; init; } = () => null;

    /// <summary>R-2490: what a vista of a closed part waits for, null for any other.</summary>
    public string? VistaLock(uint vista) => VistaGate(vista) is { Locked: true } gate ? gate.Told(sheets.VistaPerson, L.Language) : null;

    /// <summary>R-2132.</summary>
    public string? VistaAwaits(uint vista) => Vistas.Awaited(catalog.Vistas.Sources.For(vista), DateTimeOffset.UtcNow, Seen());

    private HoursState VistaWeather(uint vista) => Vistas.WeatherOf(catalog.Vistas.Sources.For(vista), DateTimeOffset.UtcNow, Notice(), Seen()); // R-2130

    /// <summary>R-1324, R-1325: a line of a collection; what an item gives is told by the page of this item.</summary>
    private IReadOnlyList<QuestInfoRow> SheetOf(InfoTarget line)
    {
        var rows = sheets.Rows(line, states.Told(line.Tab, line.Id)?.Name);
        return [.. rows, .. HasTold(line) ? WithTold(new LootItem(0, string.Empty, 0, false, null), [], line).Skip(1) : [], .. sheets.Besides(line)];
    }

    /// <summary>What it says is not on the page of an item.</summary>
    private bool HasTold(InfoTarget line) => EmbeddedSources.Written.Contains(line.Tab) && sheets.ItemOf(line) == 0;

    /// <summary>R-1346: the quests that give a line stay at the top of its page, as an item does.</summary>
    private IEnumerable<QuestInfoRow> QuestsOf(InfoTarget line)
    {
        var sources = HasTold(line) ? states.Told(line.Tab, line.Id)?.Sources ?? [] : [];
        return sources.Count == 0 ? [] : links.GetAwaiter().GetResult().Of(line.Tab, line.Id, sources, []).Ways.Where(IsQuest).DistinctBy(w => w.Quest)
            .Select(w => new QuestInfoRow(L.T(Text.ColumnObtained), w.Text) { Quest = w.Quest, Icon = w.Icon });
    }

    /// <summary>R-1375: the only source of a line without item, null when it has a section.</summary>
    private QuestInfoRow? Obtained(IReadOnlyList<ToldSource> told)
        => told is [var only] ? ToldRows.Obtained((only.Source.Category, Labels.Category(only.Source.Category)), LineOf(only), L.Language) : null;

    private IEnumerable<QuestInfoRow> ObtainedOf(InfoTarget line)
        => HasTold(line) && states.Told(line.Tab, line.Id)?.Sources is { Count: > 0 } sources && Obtained(links.GetAwaiter().GetResult().Of(line.Tab, line.Id, sources, []).Told) is { } row ? [row] : [];

    private Core.Outfits.SetEntry? EntryOf(uint outfit) => Outfits is { } all ? OutfitRows.Selected(all.View, outfit) : null;

    /// <summary>R-934: the ways to get an item, without what is hidden.</summary>
    public Func<IReadOnlyList<Origin>, IReadOnlyList<Origin>> Shown { get; init; } = ways => ways;

    /// <summary>R-303: whether a piece is wished, null without wishlist.</summary>
    public Func<Func<uint, bool>?> Wished { get; init; } = () => null;

    /// <summary>F156.</summary>
    private IReadOnlyList<QuestInfoRow> OutfitOf(Core.Outfits.SetEntry entry, OutfitPart part)
        => part == OutfitPart.Sources ? [new QuestInfoRow(entry.Set.Name) { IsHeader = true }, .. SourcesOf(entry.Set, entry.Sources)]
            : OutfitSheet.Pieces(entry.Set.Name, OutfitRows.Pieces(entry, Outfits!.IconOf, Wished(), Outfits!.PropertiesOf), Outfits is { Known: true, Follows: true }, L.Language);

    /// <summary>R-1382: where an outfit comes from.</summary>
    private IReadOnlyList<QuestInfoRow> SourcesOf(Core.Outfits.OutfitSet set, IReadOnlyList<Core.Sources.SetSource> sources)
    {
        IReadOnlyList<SourcedPiece> pieces = [.. set.Pieces.Select(p => new SourcedPiece(p.Name, p.ItemId, Outfits?.IconOf(p.ItemId) ?? 0, Shown(OriginsOf(p.ItemId))))];
        var (found, told) = links.GetAwaiter().GetResult().OfOutfit(set.SetId, sources, [.. pieces.SelectMany(p => p.Origins)]);
        return OutfitSources.Rows(pieces, found, [.. told.Select(t => new KnownSource(t.Source.Category, Labels.Category(t.Source.Category), Labels.OfSource(t.Source)) { Line = LineOf(t) })], L.Language);
    }

    private QuestInfoRow LineOf(ToldSource source)
        => new(string.Empty, source.Source.Label.Trim()) { Name = source.Source.Label.Trim() is { Length: > 0 } told ? told : null /* R-1424 */, Place = source.Source.Place, ItemId = source.Item, Icon = source.Item == 0 ? 0 : Single(source.Item)?.Icon ?? 0, Quest = source.Quest, Inside = source.Quest == 0 ? source.Inside : null };

    private static bool IsQuest(Origin way) => way.Kind == OriginKind.Quest && way.Quest != 0;

    /// <summary>R-1322: every way to get something, then what its collection says besides.</summary>
    private IReadOnlyList<QuestInfoRow> WithTold(LootItem item, IReadOnlyList<Origin> ways, InfoTarget? line)
    {
        var sources = line is null ? [] : states.Told(line.Tab, line.Id)?.Sources ?? [];
        if (sources.Count == 0)
        {
            return Origins.Rows(item, ways, DutyState, L.Language);
        }

        var (found, told) = links.GetAwaiter().GetResult().Of(line!.Tab, line.Id, sources, ways);
        told = item.Id == 0 && Obtained(told) is not null ? [] : told; // R-1375
        var rows = new List<QuestInfoRow>(Origins.Rows(item, [.. ways, .. found.Where(f => !ways.Any(w => SheetSources.Same(f, w)) && !(item.Id == 0 && IsQuest(f)))], DutyState, L.Language));
        foreach (var group in told.GroupBy(t => t.Source.Category, Core.Sources.SourceCategories.Comparer))
        {
            var title = Core.Sources.SourceCategories.Comparer.Equals(group.Key, "Other") ? L.T(Text.ColumnObtained) : Labels.Category(group.Key); // "Other" says nothing
            var lines = group.Where(t => !string.IsNullOrWhiteSpace(t.Source.Label)).ToList();
            rows.AddRange(ToldRows.Of(title, group.Key, [.. lines.Select(LineOf)], L.Language));
            if (lines.Count == 0)
            {
                rows[^1] = new QuestInfoRow(string.Empty, rows[^1].Label);
            }
        }

        return rows;
    }

    /// <summary>R-1622.</summary>
    public IReadOnlyList<uint> LayersOf(InfoTarget page)
        => page.Kind != InfoKind.Route ? sheets.LayersOf(page) : Followed(t => t.RouteTest)?.Invoke(page.Id) == true && RouteOf(page.Id)?.Image is > 0 and var image ? [(uint)image] : []; // R-1901

    /// <summary>R-1435.</summary>
    public uint RollOf(InfoTarget page)
        => (page.Kind switch { InfoKind.Sources => page, InfoKind.Item => sheets.LineOf(page.Id), _ => null }) is { Tab: CollectibleKind.Orchestrion } roll ? roll.Id : 0;

    /// <summary>R-1339: the texts of the game, with the name and the gender of the character.</summary>
    public Func<Lumina.Text.ReadOnly.ReadOnlySeString, string> Say { get; init; } = text => text.ExtractText();

    /// <summary>R-1339: what the game says of a page, under what stays at its top; null for the pages that have it with their lines, and for the others.</summary>
    public QuestInfoRow? TextOf(InfoTarget page)
    {
        const uint FirstHappening = 2_000_000; // a raid of Bozja that is not of the duty finder
        var text = page.Kind switch
        {
            InfoKind.Item or InfoKind.Fish => data.GetExcelSheet<Item>().GetRowOrDefault(page.Id)?.Description, // R-1670
            InfoKind.Recipe => data.GetExcelSheet<Recipe>().GetRowOrDefault(page.Id)?.ItemResult.ValueNullable?.Description,
            InfoKind.Workshop => data.GetExcelSheet<CompanyCraftSequence>().GetRowOrDefault(page.Id)?.ResultItem.ValueNullable?.Description,
            InfoKind.Fate => data.GetExcelSheet<Fate>().GetRowOrDefault(page.Id)?.Description,
            InfoKind.Leve => data.GetExcelSheet<Leve>().GetRowOrDefault(page.Id)?.Description,
            InfoKind.Duty when page.Id > FirstHappening => data.GetExcelSheet<DynamicEvent>().GetRowOrDefault(page.Id - FirstHappening)?.Description,
            InfoKind.Duty => data.GetExcelSheet<ContentFinderConditionTransient>().GetRowOrDefault(page.Id)?.Description,
            _ => null,
        };
        return text is { } known && SheetSources.Worded(Say(known)) is { Length: > 0 } told ? new QuestInfoRow(L.T(Text.SheetDescription), told.Trim()) { Wraps = true } : null;
    }

    private uint TypeOf(uint item) => data.GetExcelSheet<Item>().GetRowOrDefault(item)?.ItemUICategory.RowId ?? 0;

    private bool IsCoffer(uint item) => catalog.Misc.GetValueOrDefault(CollectibleKind.Coffer)?.Types.ContainsKey(item) == true;

    private readonly Lazy<IReadOnlyDictionary<uint, uint>> projects = client?.projects ?? new(() => data.GetExcelSheet<CompanyCraftSequence>().Where(p => p.ResultItem.RowId != 0).GroupBy(p => p.ResultItem.RowId).ToDictionary(g => g.Key, g => g.First().RowId));

    /// <summary>R-1295: how a part of an airship or of a submersible is made, null for anything else.</summary>
    private uint? ProjectOf(uint item) => MiscItems.KindOf(TypeOf(item)) == CollectibleKind.Vessel && projects.Value.TryGetValue(item, out var project) ? project : null;

    /// <summary>R-1297.</summary>
    public bool OmitsHidden(InfoTarget page) => page.Kind == InfoKind.Item && IsHunt(page.Id);

    /// <summary>R-727; R-1291: for a seed, only what it gives; R-1294: a coffer needs no title for its contents.</summary>
    private IReadOnlyList<QuestInfoRow> UsePage(uint id)
    {
        if (ItemOf(id) is not { } item)
        {
            return [];
        }

        var all = UsesOf(id);
        var rows = ItemUses.Rows(item, MiscItems.KindOf(TypeOf(id)) == CollectibleKind.Gardening ? [.. all.Where(u => u.Kind == UseKind.Garden)] : all, IsCoffer(id) ? Won : Single, L.Language);
        return !IsCoffer(id) ? rows : [.. rows.Where((r, i) => i == 0 || !r.IsHeader || r.Label != L.T(Text.UseContents))];
    }

    private IReadOnlyList<ItemUse> UsesOf(uint item) => [.. Unlocks(item), .. uses.GetAwaiter().GetResult().Of(item)];

    /// <summary>R-770: the icon and the name at the top of the page.</summary>
    public InfoTitle? Title(InfoTarget target)
    {
        uint IconOf(CollectibleKind kind) => catalog.Collectibles[kind].FirstOrDefault(c => c.Id == target.Id || c.Variants.Contains(target.Id))?.Icon ?? (kind == CollectibleKind.PortraitFrame ? sheets.PortraitImage(target.Id) : 0);
        var item = target.Kind switch
        {
            InfoKind.Node or InfoKind.Duty or InfoKind.Fate or InfoKind.Leve or InfoKind.Monster or InfoKind.Sources or InfoKind.Merchant or InfoKind.Prizes or InfoKind.Area or InfoKind.Voyage or InfoKind.Event or InfoKind.AetherCurrent or InfoKind.HuntingLog or InfoKind.Standing or InfoKind.Job or InfoKind.Route => 0u,
            InfoKind.Recipe => data.GetExcelSheet<Recipe>().GetRowOrDefault(target.Id)?.ItemResult.RowId ?? 0,
            InfoKind.Workshop => data.GetExcelSheet<CompanyCraftSequence>().GetRowOrDefault(target.Id)?.ResultItem.RowId ?? 0,
            _ => target.Id,
        };
        var icon = target.Kind switch
        {
            InfoKind.Duty => DutyOf(target)?.Icon ?? 0,
            InfoKind.Fate => catalog.Fates.Details.GetValueOrDefault(target.Id)?.Icon ?? 0,
            InfoKind.Leve => IconOf(CollectibleKind.Leve),
            InfoKind.Node => (uint)Math.Max(0, data.GetExcelSheet<GatheringPoint>().GetRowOrDefault(target.Id)?.GatheringPointBase.ValueNullable?.GatheringType.ValueNullable?.IconMain ?? 0),
            InfoKind.Route => (uint)Math.Max(0, RouteOf(target.Id)?.Icon ?? 0),
            InfoKind.Sources or InfoKind.Area or InfoKind.Voyage or InfoKind.Event or InfoKind.AetherCurrent or InfoKind.HuntingLog or InfoKind.Standing or InfoKind.Job => IconOf(target.Tab),
            _ => 0u,
        };
        var shown = item == 0 ? null : Single(item);
        var title = InfoTitle.Of(shown, shown is null ? For(target) : [], icon);
        return target.Kind switch
        {
            InfoKind.Recipe => title?.Making(data.GetExcelSheet<Recipe>().GetRowOrDefault(target.Id)?.AmountResult ?? 1, L.Language),
            InfoKind.Workshop => title?.Making(1, L.Language),
            _ => title,
        };
    }

    /// <summary>R-774, R-775, R-781: what stays above the category buttons.</summary>
    public IReadOnlyList<QuestInfoRow> Fixed(InfoTarget target) => CompactHeads() ? [.. FixedOf(target).Select(r => r.IsHeader ? r : r with { Compact = true })] : FixedOf(target); // R-1329

    private IReadOnlyList<QuestInfoRow> FixedOf(InfoTarget target) => target.Kind switch
    {
        InfoKind.Fish => [.. FishOf(target.Id).Skip(1)],
        _ when InfoPages.Leads(target.Kind) => InfoPages.Lead([.. For(target).Skip(1)]).Lead, // R-1672
        InfoKind.Outfit => EntryOf(target.Id) is { } outfit ? OutfitSheet.Fixed(outfit, Outfits is { Known: true, Follows: true }, Labels.Of, L.Language) : [], // R-1461
        InfoKind.Monster => catalog.Monsters.Lines.TryGetValue(target.Id, out var line) ? [.. Monsters.Fixed(catalog.Monsters.Details[line], L.Language), .. BeastsOf(line)] : [],
        InfoKind.Item => [.. Jobs.OfCrystal(catalog.Jobs, target.Id, L.Language), .. sheets.PortraitOf(target.Id), .. OutfitsOf(target.Id), .. GearOf(target.Id), .. VesselOf(target.Id), .. PackOf(target.Id)],
        InfoKind.Leve => LeveOf(target.Id) is { } leve ? LeveInfo.Fixed(leve, L.Language) : [], // R-790
        InfoKind.Duty => DutyOf(target) is { } duty ? Duties.Fixed(duty, L.Language) : [], // R-1400
        InfoKind.Merchant => PersonOf(target.Id) is { } person ? [.. Npcs.Fixed(person, L.Language)] : [], // R-1030, R-1102
        InfoKind.Area => AreaOf(target) is { } area ? areas.Fixed(area) : [], // R-1182
        InfoKind.Prizes => GameOf(target.Id) is { } game ? KeeperOf(game) : [], // R-1151
        InfoKind.HuntingLog => PageOf(target.Id) is { } log ? HuntingLogs.Fixed(log, L.Language) : [],
        InfoKind.Standing => RankedOf(target) is { } ranked ? Standings.Fixed(ranked, StandingOf(target.Tab, ranked), QuestStateOf, L.Language, ranked.Currency is { Item: not 0 } money ? character.Held(money.Item) : null) : [], // R-1543, R-1600
        InfoKind.Job => JobOf(target.Id) is { } job ? Jobs.Fixed(job, LevelOf(job.Id), catalog.Jobs.Experience, QuestStateOf, L.Language) : [], // R-1564
        InfoKind.AetherCurrent => ZoneOf(target.Id) is { } zone ? AetherCurrents.Fixed(zone, OwnedCurrents(), L.Language) : [],
        InfoKind.Voyage => catalog.Voyages.Details.TryGetValue(target.Id, out var sector) ? Voyages.Fixed(sector, catalog.Voyages, L.Language) : [],
        InfoKind.Event => catalog.Events.Shown(target) is { } shown ? GameEvents.Fixed(shown.Line, shown.Run, DateOnly.FromDateTime(DateTime.UtcNow), L.Language, r => GameEvents.Obtained([RunCount(r)])) : [],
        InfoKind.Sources => [.. sheets.Facts(target), .. QuestsOf(target), .. ObtainedOf(target)], // R-1300, R-1346, R-1375
        _ => [],
    };

    /// <summary>R-826: the cards of the packs, and those obtained (null without character).</summary>
    public IReadOnlyDictionary<uint, IReadOnlyList<uint>> Packs { get; init; } = new Dictionary<uint, IReadOnlyList<uint>>();

    public Func<Func<uint, bool>?> OwnedCards { get; init; } = () => null;

    /// <summary>R-1407: by AetherCurrent row, null without character.</summary>
    public Func<Func<uint, bool>?> OwnedCurrents { get; init; } = () => null;

    /// <summary>R-1417: the pages done, null without character; and where each log is.</summary>
    public Func<Func<uint, bool>?> DoneLogs { get; init; } = () => null;

    public Func<IReadOnlyDictionary<int, LogProgress>> LogProgress { get; init; } = () => new Dictionary<int, LogProgress>();

    /// <summary>R-1540: null when nothing is known, or followed.</summary>
    public Func<CollectibleKind, StandingRow, Standing?> StandingOf { get; init; } = (_, _) => null;

    private IReadOnlyList<QuestInfoRow> GoodsOf(StandingRow row)
        => row.Requests.Count > 0 ? Standings.Requests(row, Single, L.Language)
            : Standings.Goods(row, s => catalog.Origins.ShelfOf(s) is var shelf ? new Shelf(shelf.Shop, [.. shelf.Goods.Select(g => (Item: Single(g.Item), g.Price)).Where(g => g.Item is not null).Select(g => new Good(g.Item!, g.Price))]) : new Shelf(string.Empty, []), HidesQuest, L.Language);

    private StandingRow? RankedOf(InfoTarget target) => catalog.Standings.GetValueOrDefault(target.Tab)?.Details.GetValueOrDefault(target.Id);

    public string? StandingNote(CollectibleKind kind, uint id) => RankedOf(new InfoTarget(InfoKind.Standing, id, kind)) is { } row ? Standings.Note(row, StandingOf(kind, row)) : null;

    /// <summary>R-1562: null when nothing is known, or followed.</summary>
    public Func<IReadOnlyDictionary<uint, JobLevel>?> JobLevels { get; init; } = () => null;

    private JobRow? JobOf(uint id) => catalog.Jobs.Details.GetValueOrDefault(id);

    private JobLevel? LevelOf(uint job) => JobLevels()?.GetValueOrDefault(job);

    public string? JobNote(uint id) => JobOf(id) is { } job ? Jobs.Note(job, LevelOf(id), catalog.Jobs.Experience) : null;

    private IReadOnlyList<QuestInfoRow> JobPage(JobRow job, int page) => page switch
    {
        Jobs.QuestPage => Jobs.Quests(job, QuestStateOf, L.Language),
        Jobs.OutfitPage => Jobs.OutfitRows(job, id => Outfits is { } outfits && EntryOf(id) is { } entry
            ? new QuestInfoRow(string.Empty, entry.Set.Name) { Icon = outfits.IconOf(id), ItemId = id, State = AreaCards.OutfitState(outfits, id) } : null),
        Jobs.ActionPage => Jobs.Actions(job, LevelOf(job.Id), q => QuestStateOf(q)?.Status == RowStatus.Owned, L.Language),
        _ => Jobs.Rows(job, catalog.Jobs, LevelOf, L.Language),
    };

    private LogPage? PageOf(uint id) => catalog.HuntingLogs.Details.GetValueOrDefault(id);

    public LogProgress? LogOf(LogPage page) => LogProgress().GetValueOrDefault(page.Log);

    public bool? LogDone(LogPage page) => DoneLogs()?.Invoke(page.Id);

    private CurrentZone? ZoneOf(uint id) => catalog.Currents.Details.GetValueOrDefault(id);

    /// <summary>R-1405.</summary>
    public (int Owned, int Total)? CurrentCount(uint id) => AetherCurrents.Count(ZoneOf(id), OwnedCurrents());

    /// <summary>Changes with what is obtained and what is followed.</summary>
    public Func<int> StateVersion { get; init; } = () => 0;

    private readonly Dictionary<(CollectibleKind Tab, uint Id), (int Owned, int Total)?> counts = []; // asked for each line of a list
    private int countsVersion;

    private (int Owned, int Total)? Counted((CollectibleKind Tab, uint Id) line, Func<(int Owned, int Total)?> count)
    {
        if (StateVersion() is var version && version != countsVersion)
        {
            counts.Clear();
            countsVersion = version;
        }

        return counts.TryGetValue(line, out var known) ? known : counts[line] = count();
    }

    /// <summary>R-1430: what each run gives; the sources never change.</summary>
    private readonly Lazy<IReadOnlyDictionary<uint, IReadOnlyList<(uint Outfit, (CollectibleKind Kind, uint Id) Line, uint Item)>>> eventRewards = new(() =>
    {
        List<(uint Event, (uint Outfit, (CollectibleKind Kind, uint Id) Line, uint Item) Reward)> all =
        [
            .. states.FromEvents().Select(r => (r.Event, (0u, r.Line, r.Item))),
            .. (states.Outfits?.View.Entries ?? []).SelectMany(e => e.Sources.Where(s => s.Event != 0).Select(s => (s.Event, (e.Set.SetId, default((CollectibleKind, uint)), e.Set.SetId)))),
        ];
        return catalog.Events.Lines.Values.SelectMany(l => l.Runs).ToDictionary(r => r.Id, r => (IReadOnlyList<(uint, (CollectibleKind, uint), uint)>)[.. all.Where(a => catalog.Events.Calendar.SameEvent(a.Event, r.Id)).Select(a => a.Reward).Distinct()]);
    });

    /// <summary>R-1792: what every run of an event gives, an outfit by its pieces.</summary>
    public IEnumerable<uint> ItemsOfEvent(uint id)
        => catalog.Events.Lines.TryGetValue(id, out var line) ? ItemsOfRuns(line.Runs) : [];

    /// <summary>R-1820: the same for some of its runs.</summary>
    public IEnumerable<uint> ItemsOfRuns(IEnumerable<EventRow> runs)
        => runs.SelectMany(r => eventRewards.Value.GetValueOrDefault(r.Id, []))
            .SelectMany(r => r.Outfit != 0 ? EntryOf(r.Outfit)?.Set.Pieces.Select(p => p.ItemId) ?? [] : [r.Item]);

    /// <summary>R-1820: how much of what these runs give is obtained, each reward once.</summary>
    public (int Owned, int Total)? RewardCount(IReadOnlyList<EventRow> runs)
        => CraftRecipes.Opened(GivenBy(runs).Select(r => r.Outfit != 0 ? AreaCards.OutfitState(states.Outfits!, r.Outfit) : states.State(r.Line)));

    /// <summary>R-1830: these outfits with their states, without what the settings leave out.</summary>
    public IReadOnlyList<LootItem> OutfitsWorn(IEnumerable<uint> sets)
        => [.. sets.Where(s => !states.LeavesOut(s) && EntryOf(s) is { Excluded: false }).Select(s => Single(s) is { } item ? item with { Kind = InfoKind.Outfit, State = AreaCards.OutfitState(states.Outfits!, s) } : null).OfType<LootItem>()];

    /// <summary>R-1820: those that are items; an outfit is one.</summary>
    public IReadOnlyList<LootItem> RewardsOf(IReadOnlyList<EventRow> runs, DateOnly today)
    {
        LootItem? Of((uint Outfit, (CollectibleKind Kind, uint Id) Line, uint Item) reward)
        {
            var state = reward.Outfit != 0 ? AreaCards.OutfitState(states.Outfits!, reward.Outfit) : states.State(reward.Line);
            return Single(reward.Item) is { } item
                ? item with { Kind = reward.Outfit != 0 ? InfoKind.Outfit : InfoKind.Item, State = state, Missed = state?.Status == RowStatus.Missing && EventCards.Missed(reward.Outfit != 0 ? EntryOf(reward.Outfit)?.Sources ?? [] : eventSources.Value.GetValueOrDefault(reward.Line) ?? [], today) }
                : null;
        }

        return [.. GivenBy(runs).Select(Of).OfType<LootItem>()];
    }

    private readonly Lazy<IReadOnlyDictionary<(CollectibleKind, uint), IReadOnlyList<SetSource>>> eventSources = new(states.SourcesOfEvents); // as eventRewards

    private IEnumerable<(uint Outfit, (CollectibleKind Kind, uint Id) Line, uint Item)> GivenBy(IReadOnlyList<EventRow> runs)
        => runs.SelectMany(r => eventRewards.Value.GetValueOrDefault(r.Id, [])).Distinct().Where(r => !states.LeavesOut(r.Item));

    private (int Owned, int Total)? RunCount(EventRow run)
        => Counted((CollectibleKind.Event, run.Id), () => CraftRecipes.Opened(eventRewards.Value.GetValueOrDefault(run.Id, []).Where(r => !states.LeavesOut(r.Item))
            .Select(r => r.Outfit != 0 ? AreaCards.OutfitState(states.Outfits!, r.Outfit) : states.State(r.Line))));

    /// <summary>R-1430.</summary>
    public RowStatus? EventState(uint id) => catalog.Events.Lines.TryGetValue(id, out var line) ? GameEvents.Obtained(line.Runs.Select(RunCount)) : null;

    /// <summary>R-1364: how much of the rewards of a treasure map is obtained, null when nothing is followed.</summary>
    public (int Owned, int Total)? HuntCount(uint map)
        => Counted((CollectibleKind.TreasureMap, map), () => CraftRecipes.Opened(HuntOf(map).Where(r => !r.IsHeader).Select(r => r.State)));

    /// <summary>R-1367.</summary>
    public (int Owned, int Total)? AreaCount(CollectibleKind tab, uint id)
        => Counted((tab, id), () => AreaOf(new InfoTarget(InfoKind.Area, id, tab)) is { } area ? areas.Count(area) : null);

    /// <summary>R-1641: the rewards of a whole content.</summary>
    public (int Owned, int Total)? SideCount(SideContent content, IReadOnlyList<AreaRow> zones)
        => Counted((CollectibleKind.SideContent, uint.MaxValue - (uint)content), () => areas.Count(zones)); // no zone has these numbers

    /// <summary>R-1951.</summary>
    public (IReadOnlyList<LootItem> Collected, IReadOnlyList<LootPart> Parts) FieldLoot(AreaRow area, Func<WishLink, bool> hides) => (areas.Collected(area, hides), areas.Parts(area));

    /// <summary>The cards of a pack, null for any other item or when the cards are not followed.</summary>
    public (int Owned, int Total)? PackCount(uint id) => Cards.Count(Packs.GetValueOrDefault(id), OwnedCards());

    /// <summary>R-2151: whether cards of a pack are missing, even when they are not followed; null for what is not a pack.</summary>
    public bool? PackMisses(uint id) => Cards.Count(Packs.GetValueOrDefault(id), states.Unlocks(CollectibleKind.TripleTriadCard)) is { } cards ? cards.Owned < cards.Total : null;

    public bool IsEquipment(uint item) => data.GetExcelSheet<Item>().GetRowOrDefault(item) is { EquipSlotCategory.RowId: not 0 };

    /// <summary>R-2151.</summary>
    public QuestState? Passive(uint item) => states.Passive(item);

    /// <summary>R-1201, R-1364.</summary>
    private (int Owned, int Total)? OpenedCount(uint id) => IsHunt(id) ? HuntCount(id) : states.OpenedOf(id);

    /// <summary>R-2070: how much of what an item holds is obtained, null for what is not a container or holds nothing that is followed.</summary>
    public (int Owned, int Total)? HeldCount(uint id) => PackCount(id) ?? OpenedCount(id);

    private IReadOnlyList<QuestInfoRow> PackOf(uint id)
        => PackCount(id) is { } count
            ? [QuestInfo.Held(L.T(Text.PackCards), count.Owned, count.Total)]
            : OpenedCount(id) is { } opened
                ? [QuestInfo.Held(L.T(Text.ContentsObtained), opened.Owned, opened.Total)]
                : [];

    private readonly Lazy<ILookup<uint, Core.Outfits.OutfitSet>> outfitsOf = client?.outfitsOf ?? new(() => catalog.Sets.SelectMany(s => s.Pieces.Select(p => (p.ItemId, Set: s))).Distinct().ToLookup(p => p.ItemId, p => p.Set));

    /// <summary>R-1214: the outfits a piece belongs to.</summary>
    private IReadOnlyList<QuestInfoRow> OutfitsOf(uint item)
        => [.. outfitsOf.Value[item].Where(s => Outfits is { } all && all.View.Entries.Any(e => e.Set.SetId == s.SetId)).Select((s, i) => new QuestInfoRow(i == 0 ? L.T(Text.ColumnOutfit) : " ", s.Name)
        {
            Compact = true,
            State = AreaCards.OutfitState(Outfits!, s.SetId),
        })];

    private PrizeGame? GameOf(uint id) => catalog.Origins.Games.GetValueOrDefault(id);

    /// <summary>R-1151: who keeps the game, and where.</summary>
    private IReadOnlyList<QuestInfoRow> KeeperOf(PrizeGame game)
        => catalog.Origins.Merchant(game.Npc) is { } npc
            ? [new QuestInfoRow(L.T(Text.InfoGiver), npc.Name) { Inside = new InfoTarget(InfoKind.Merchant, game.Npc) }, .. Merchants.Fixed(npc.Zone, npc.Place, L.Language)]
            : [];

    /// <summary>R-1153: the games this person keeps, named after their zone when there are several.</summary>
    private List<(PrizeGame Game, string Label)> GamesOf(NpcRow person)
    {
        var games = catalog.Origins.Games.Values.Where(g => person.Ids.Contains(g.Npc)).OrderBy(g => g.Id).ToList();
        return [.. games.Select(g => (g, games.Count > 1 && catalog.Origins.Merchant(g.Npc)?.Zone is { Length: > 0 } zone ? zone : catalog.Origins.NameOf(g)))];
    }

    /// <summary>R-1137: what the page says of the hours, to show it again when that changes.</summary>
    public int HoursOf(InfoTarget page)
        => page is { Kind: InfoKind.Merchant, Part: (int)MerchantPage.Cards } && PersonOf(page.Id) is { } person
            ? person.Matches.Aggregate(0, (all, m) => (all * 3) + (int)m.At(EorzeaClock.Minute(DateTimeOffset.UtcNow), Notice()))
            : page is { Kind: InfoKind.Sources, Tab: CollectibleKind.Vista } ? ((int)VistaHours(page.Id) * 3) + (int)VistaWeather(page.Id) // R-1326, R-2130
            : page.Kind == InfoKind.Fish && uses.GetAwaiter().GetResult().Guides.GetValueOrDefault(page.Id) is { } guide ? SkyOf(page.Id).Key(guide) // R-1212
            : 0;

    /// <summary>R-1211: in minutes on Earth.</summary>
    public Func<double> Notice { get; init; } = () => CardMatch.Notice;

    private (uint Fish, IReadOnlyList<IReadOnlyList<WeatherChance>> Zones)? sky; // asked at every update

    /// <summary>R-1212: the weathers of the zones of a fish.</summary>
    private FishSky SkyOf(uint fish)
    {
        if (sky?.Fish != fish)
        {
            sky = (fish, [.. OriginsOf(fish).Where(o => o.Kind == OriginKind.Fishing && o.Place is not null).Select(o => o.Place!.Territory).Distinct().Select(t => WeatherReader.Of(data, t)).Where(z => z.Count > 0)]);
        }

        return new FishSky(DateTimeOffset.UtcNow, Notice(), sky!.Value.Zones);
    }

    /// <summary>R-2092: null for a vista that has no hours.</summary>
    public HoursState? VistaNow(uint vista) => catalog.Vistas.Sources.For(vista).Any(s => s.Facts?.Open is not null) ? Vistas.StateOf(catalog.Vistas.Sources.For(vista), DateTimeOffset.UtcNow, Notice(), Seen()) : null; // R-2130

    private readonly Dictionary<uint, IReadOnlyList<WeatherChance>> weathers = [];

    /// <summary>Whether <see cref="FishNow"/> answers without a wait.</summary>
    public bool KnowsFish => uses.IsCompletedSuccessfully;

    /// <summary>R-2092: the time and the weathers of this zone; null for a fish that is always there, or of which nothing is known.</summary>
    public HoursState? FishNow(uint item, uint zone)
    {
        if (uses.GetAwaiter().GetResult().Guides.GetValueOrDefault(item) is not { } guide)
        {
            return null;
        }

        if (!weathers.TryGetValue(zone, out var chances))
        {
            weathers[zone] = chances = WeatherReader.Of(data, zone);
        }

        var here = new FishSky(DateTimeOffset.UtcNow, Notice(), chances.Count > 0 ? [chances] : []) { Shown = Seen()?.In(zone, DateTimeOffset.UtcNow) };
        return LogbookInfo.Every(guide.Hours is null ? null : here.Hours(guide), guide.Weather.Count == 0 ? null : here.Weather(guide.Weather), guide.WeatherBefore.Count == 0 ? null : here.Weather(guide.WeatherBefore, 1));
    }

    /// <summary>R-1133: a quest of the game in the tab, null when the quests are not followed.</summary>
    public QuestState? QuestStateOf(uint quest) => catalog.Quests.LineOf(quest) is { } line && states.State((CollectibleKind.Quest, line.Id)) is { Status: not RowStatus.Unknown } state ? state : null;

    private (uint Npc, Language Language, IReadOnlyList<(string Shop, IReadOnlyList<(uint Item, Origin Price)> Goods)> Shelves)? lastMerchant; // asked several times for each page

    /// <summary>R-1173.</summary>
    public Func<uint, bool> HidesQuest { get; init; } = _ => false;

    /// <summary>R-934: the lines without what is hidden.</summary>
    public Func<IReadOnlyList<QuestInfoRow>, IReadOnlyList<QuestInfoRow>> Told { get; init; } = rows => rows;

    public Func<int> HiddenVersion { get; init; } = () => 0;

    /// <summary>R-1329.</summary>
    public Func<bool> CompactHeads { get; init; } = () => true;

    /// <summary>R-1100: his line, for any of his numbers.</summary>
    private NpcRow? PersonOf(uint id) => catalog.Npcs.Lines.TryGetValue(id, out var line) ? catalog.Npcs.Details[line] : null;

    /// <summary>R-1030, R-1102.</summary>
    private IReadOnlyList<QuestInfoRow> MerchantOf(InfoTarget target)
    {
        if (PersonOf(target.Id) is not { Name: { } name } whole)
        {
            return [];
        }

        var person = Npcs.Without(whole, HidesQuest); // R-1173
        var page = (MerchantPage)(target.Part ?? 0);
        if (page is MerchantPage.Quests or MerchantPage.Cards)
        {
            return page == MerchantPage.Quests ? Npcs.Quests(name, person, L.Language, QuestStateOf) : Npcs.Cards(name, person, Single, L.Language, QuestStateOf, EorzeaClock.Minute(DateTimeOffset.UtcNow), Notice());
        }

        if (page == MerchantPage.Prizes)
        {
            return Prizes.Kept(name, GamesOf(person), Won, L.Language); // R-1153
        }

        if (lastMerchant is not { } last || last.Npc != person.Id || last.Language != L.Language)
        {
            lastMerchant = last = (person.Id, L.Language, [.. person.Ids.SelectMany(catalog.Origins.SoldBy)]);
        }

        return Merchants.Rows(
            name,
            [.. last.Shelves.Select(s => new Shelf(s.Shop, [.. s.Goods.Select(g => (Item: Single(g.Item), g.Price)).Where(g => g.Item is not null).Select(g => new Good(g.Item!, g.Price))]))],
            L.Language);
    }

    /// <summary>R-854.</summary>
    private IReadOnlyList<QuestInfoRow> GearOf(uint id)
    {
        const uint PhysicalDamage = 12; // BaseParam
        const uint MagicDamage = 13;
        const uint Delay = 14;
        const uint BlockStrength = 17;
        const uint BlockRate = 18;
        const uint Defense = 21;
        const uint MagicDefense = 24;
        if (data.GetExcelSheet<Item>().GetRowOrDefault(id) is not { EquipSlotCategory.RowId: not 0 } item)
        {
            return [];
        }

        var better = new Dictionary<uint, int>(); // what high quality adds; for other gear these are bonuses of a set
        for (var i = 0; item.CanBeHq && i < item.BaseParamSpecial.Count; i++)
        {
            better[item.BaseParamSpecial[i].RowId] = item.BaseParamValueSpecial[i];
        }

        string? Name(uint param) => data.GetExcelSheet<BaseParam>().GetRowOrDefault(param)?.Name.ExtractText();
        GearFigure Figure(uint param, int value) => new(Name(param), value, better.GetValueOrDefault(param)) { Main = param is PhysicalDamage or MagicDamage };
        var figures = new List<GearFigure>
        {
            Figure(PhysicalDamage, item.DamagePhys),
            Figure(MagicDamage, item.DamageMag),
            Figure(BlockStrength, item.Block),
            Figure(BlockRate, item.BlockRate),
            Figure(Defense, item.DefensePhys),
            Figure(MagicDefense, item.DefenseMag),
        };
        for (var i = 0; i < item.BaseParam.Count; i++)
        {
            if (item.BaseParam[i].RowId != 0)
            {
                figures.Add(Figure(item.BaseParam[i].RowId, item.BaseParamValue[i]));
            }
        }

        return GearInfo.Rows(new GearFacts(item.LevelEquip, (int)item.LevelItem.RowId, figures) { DelayName = Name(Delay), Delay = item.Delayms, Slots = item.MateriaSlotCount, Storage = catalog.Properties.TryGetValue(id, out var known) ? (known.Traits.HasFlag(ItemTraits.Armoire), known.Traits.HasFlag(ItemTraits.Glamour)) : null }, L.Language); // R-1051
    }

    /// <summary>R-781.</summary>
    private IReadOnlyList<QuestInfoRow> VesselOf(uint id)
    {
        const uint Rank = 6604; // Addon
        const uint FirstFigure = 6568;
        const uint Capacity = 6573;
        if (data.GetExcelSheet<Item>().GetRowOrDefault(id) is not { } item || MiscItems.KindOf(item.ItemUICategory.RowId) != CollectibleKind.Vessel)
        {
            return [];
        }

        string Name(uint row) => data.GetExcelSheet<Addon>().GetRowOrDefault(row)?.Text.ExtractText() ?? string.Empty;
        IReadOnlyList<QuestInfoRow> Rows(int rank, int capacity, int repair, params int[] figures)
            => WorkshopInfo.Rows(new VesselPart(Name(Rank), rank, [.. figures.Select((f, i) => (Name(FirstFigure + (uint)i), f))], Name(Capacity), capacity, repair), L.Language);
        var part = item.AdditionalData.RowId;
        return item.ItemUICategory.RowId < 100 // airships, then submersibles
            ? data.GetExcelSheet<AirshipExplorationPart>().GetRowOrDefault(part) is { Rank: > 0 } a ? Rows(a.Rank, a.Components, a.RepairMaterials, a.Surveillance, a.Retrieval, a.Speed, a.Range, a.Favor) : []
            : data.GetExcelSheet<SubmarinePart>().GetRowOrDefault(part) is { Rank: > 0 } s ? Rows(s.Rank, s.Components, s.RepairMaterials, s.Surveillance, s.Retrieval, s.Speed, s.Range, s.Favor) : [];
    }

    /// <summary>R-780.</summary>
    private IReadOnlyList<QuestInfoRow> WorkshopOf(uint id)
    {
        if (data.GetExcelSheet<CompanyCraftSequence>().GetRowOrDefault(id) is not { } project || Single(project.ResultItem.RowId) is not { } result)
        {
            return [];
        }

        var supplies = data.GetExcelSheet<CompanyCraftSupplyItem>();
        List<(LootItem Item, int Count)> Phase(CompanyCraftProcess step)
        {
            var parts = new List<(LootItem Item, int Count)>();
            for (var i = 0; i < step.SupplyItem.Count; i++)
            {
                if (step.SupplyItem[i].RowId != 0 && supplies.GetRowOrDefault(step.SupplyItem[i].RowId) is { } supply && Single(supply.Item.RowId) is { } item)
                {
                    parts.Add((item, step.SetQuantity[i] * step.SetsRequired[i]));
                }
            }

            return parts;
        }

        var plan = project.CompanyCraftDraft.RowId == 0 ? null : project.CompanyCraftDraft.ValueNullable;
        var asked = new List<(LootItem Item, int Count)>();
        for (var i = 0; i < (plan?.RequiredItem.Count ?? 0); i++)
        {
            if (plan!.Value.RequiredItem[i].RowId != 0 && Single(plan.Value.RequiredItem[i].RowId) is { } item)
            {
                asked.Add((item, plan.Value.RequiredItemCount[i]));
            }
        }

        return WorkshopInfo.Rows(
            new WorkshopFacts(result.Name)
            {
                Plan = plan?.Name.ExtractText(),
                PlanParts = asked,
                Phases =
                [
                    .. project.CompanyCraftPart.Where(p => p.RowId != 0).Select(p => p.ValueNullable).OfType<CompanyCraftPart>()
                        .SelectMany(p => p.CompanyCraftProcess.Where(s => s.RowId != 0).Select(s => s.ValueNullable).OfType<CompanyCraftProcess>()).Select(Phase),
                ],
            },
            L.Language);
    }

    /// <summary>R-763: the page of a name.</summary>
    /// <summary>R-2452: the beasts of the beastmaster that this monster is, each leading to its sheet.</summary>
    private IEnumerable<QuestInfoRow> BeastsOf(uint monster)
        => links.GetAwaiter().GetResult().BeastsOf(monster).Select(b => catalog.Collectibles[CollectibleKind.Beast].FirstOrDefault(c => c.Id == b)).OfType<Collectible>().Select((beast, i) =>
            new QuestInfoRow(i == 0 ? L.T(Text.TabBeasts) : " ", beast.Name) { Icon = beast.Icon, State = states.State((CollectibleKind.Beast, beast.Id)), Inside = new InfoTarget(InfoKind.Sources, beast.Id, CollectibleKind.Beast) });

    /// <summary>R-2461: the sheet of the beast that this monster is, of one not obtained first; null for none.</summary>
    public InfoTarget? BeastPage(uint monster)
        => catalog.Monsters.Lines.TryGetValue(monster, out var line) ? BeastsOf(line).OrderBy(b => b.State?.Status == RowStatus.Owned).FirstOrDefault()?.Inside : null;

    /// <summary>R-2454: its kind, its level, its place, then all it may give.</summary>
    private IReadOnlyList<QuestInfoRow> NodeOf(uint id)
    {
        if (data.GetExcelSheet<GatheringPoint>().GetRowOrDefault(id) is not { } point || point.GatheringPointBase.ValueNullable is not { } content || content.GatheringType.ValueNullable?.Name.ExtractText() is not { Length: > 0 } kind)
        {
            return [];
        }

        var (picked, speared) = (data.GetExcelSheet<GatheringItem>(), data.GetExcelSheet<SpearfishingItem>());
        var items = content.Item.Select(s => s.RowId).Where(s => s != 0).Select(s => picked.GetRowOrDefault(s)?.Item.RowId ?? speared.GetRowOrDefault(s)?.Item.RowId ?? 0).Where(i => i != 0).Distinct().Select(Single).OfType<LootItem>().ToList();
        if (items.Count == 0)
        {
            return [];
        }

        var place = string.Join(", ", new[] { point.PlaceName.ValueNullable?.Name.ExtractText(), point.TerritoryType.ValueNullable?.PlaceName.ValueNullable?.Name.ExtractText() }.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct());
        return
        [
            new QuestInfoRow(Names.Capitalize(kind)!) { IsHeader = true },
            new QuestInfoRow(L.T(Text.InfoLevel), content.GatheringLevel.ToString(CultureInfo.InvariantCulture)),
            .. place.Length == 0 ? Array.Empty<QuestInfoRow>() : [new QuestInfoRow(L.T(Text.InfoPlace), place)],
            new QuestInfoRow(L.T(Text.InfoItems)) { IsHeader = true },
            .. items.Select(Loot.Line),
        ];
    }

    private IReadOnlyList<QuestInfoRow> MonsterOf(InfoTarget target)
        => catalog.Monsters.Lines.TryGetValue(target.Id, out var line) ? Monsters.Rows(catalog.Monsters.Details[line], Given, duty => states.State((duty.Tab, duty.Id)), L.Language) : [];

    private readonly Lazy<ILookup<uint, (CollectibleKind Kind, uint Id)>> unlockedBy = new(() => catalog.UnlockItems.ToLookup(u => u.Value, u => u.Key));

    /// <summary>R-727: the lines of the collections that the item unlocks; a weapon or a fish is its own line.</summary>
    private IEnumerable<ItemUse> Unlocks(uint item)
    {
        foreach (var (kind, line) in unlockedBy.Value[item].Select(u => (u.Kind, Line: catalog.Collectibles[u.Kind].FirstOrDefault(c => c.Id == u.Id || c.Variants.Contains(u.Id)))).Where(u => u.Line is not null).DistinctBy(u => (u.Kind, u.Line!.Id)))
        {
            yield return new ItemUse(UseKind.Unlock, 0, line!.Name) { Second = Labels.Of(kind), Icon = line.Icon, Inside = new InfoTarget(InfoKind.Sources, line.Id, kind) }; // R-1761
        }
    }

    /// <summary>R-1900: what the character has done in the variant dungeons, null when they are not followed.</summary>
    public Func<Func<CollectibleTracker, Func<uint, bool>?>, Func<uint, bool>?> Followed { get; init; } = _ => null;

    private VVDNotebookContents? RouteOf(uint id) => data.GetExcelSheet<VVDNotebookContents>().GetRowOrDefault(id);

    /// <summary>R-680: the loot of a duty, a line of its tab.</summary>
    private IReadOnlyList<QuestInfoRow> LootOf(InfoTarget target)
    {
        if (DutyOf(target) is not { } duty)
        {
            return [];
        }

        return Loot.Rows(
            Names.Capitalize(duty.Name) ?? string.Empty,
            catalog.LootOf(duty),
            BossName,
            Given,
            L.Language,
            target.Part,
            Loot.GivenAtTheEnd(duty));
    }

    public string? BossName(uint id)
        => data.GetExcelSheet<BNpcName>().GetRowOrDefault(id)?.Singular.ExtractText().Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal); // German endings

    private DutyRow? DutyOf(InfoTarget target)
        => catalog.AllDuties.Details.GetValueOrDefault(target.Id);

    /// <summary>R-697.</summary>
    private IReadOnlyList<QuestInfoRow> FateOf(FateRow fate)
        => Fates.Rows(fate, [.. fate.Items.Select(i => Given(i.Id)).OfType<LootItem>()], L.Language);

    /// <summary>R-700.</summary>
    private LeveFacts? LeveOf(uint id)
    {
        if (data.GetExcelSheet<Leve>().GetRowOrDefault(id) is not { } leve)
        {
            return null;
        }

        var wanted = new List<LeveItem>();
        if (leve.DataId.TryGetValue<CraftLeve>(out var craft))
        {
            for (var i = 0; i < craft.Item.Count; i++)
            {
                if (craft.Item[i].RowId != 0 && ItemOf(craft.Item[i].RowId) is { } item)
                {
                    wanted.Add(new LeveItem(item, craft.ItemCount[i]));
                }
            }
        }

        var lots = new List<LeveLot>();
        if (leve.LeveRewardItem.ValueNullable is { } table)
        {
            for (var i = 0; i < table.LeveRewardItemGroup.Count; i++)
            {
                if (table.LeveRewardItemGroup[i].RowId == 0 || table.LeveRewardItemGroup[i].ValueNullable is not { } group)
                {
                    continue;
                }

                var items = new List<LeveItem>();
                for (var j = 0; j < group.Item.Count; j++)
                {
                    if (group.Item[j].RowId != 0 && Given(group.Item[j].RowId) is { } item)
                    {
                        items.Add(new LeveItem(item, group.Count[j], group.IsHQ[j]));
                    }
                }

                lots.Add(new LeveLot(table.ProbabilityPercent[i], items));
            }
        }

        var level = leve.LevelLevemete.ValueNullable;
        var giver = level is { } at ? data.GetExcelSheet<ENpcResident>().GetRowOrDefault(at.Object.RowId)?.Singular.ExtractText().Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal) : null; // German endings
        return new LeveFacts(leve.Name.ExtractText(), leve.ClassJobLevel, leve.LeveAssignmentType.ValueNullable?.Name.ExtractText())
        {
            Giver = MapPlaces.AtLevel(level) is { } place ? place with { Giver = giver } : null,
            Start = leve.LevelStart.RowId == 0 ? null : MapPlaces.AtLevel(leve.LevelStart.ValueNullable),
            Experience = leve.ExpReward,
            Gil = leve.GilReward,
            Wanted = wanted,
            Lots = lots,
        };
    }

    private readonly Dictionary<uint, InfoTarget?> recipes = []; // asked for each line shown

    /// <summary>R-792: the first recipe of an item, null for none.</summary>
    public InfoTarget? RecipeFor(uint item)
    {
        if (item == 0)
        {
            return null;
        }

        if (!recipes.TryGetValue(item, out var recipe))
        {
            recipes[item] = recipe = OriginsOf(item).FirstOrDefault(o => o.Inside?.Kind == InfoKind.Recipe)?.Inside;
        }

        return recipe;
    }

    /// <summary>R-736: a fish of the log has its own page.</summary>
    public InfoTarget PageOf(InfoTarget target) => target.Kind is InfoKind.Item or InfoKind.Fish ? InfoPages.Of(target.Id, i => LineOf(i) != 0) : target;

    private (InfoTarget Target, int Hidden, IReadOnlyList<InfoButton> All)? lastButtons; // asked twice for each page

    /// <summary>R-740, R-751, R-773: the category buttons of a page.</summary>
    public IReadOnlyList<InfoButton> ButtonsOf(InfoTarget target)
    {
        if (lastButtons is not { } last || last.Target != target || last.Hidden != HiddenVersion())
        {
            lastButtons = last = (target, HiddenVersion(), MakeButtons(target));
        }

        return last.All;
    }

    private IReadOnlyList<InfoButton> MakeButtons(InfoTarget target)
    {
        InfoButton Button(int key, string label, InfoTarget shown, bool? enabled = null, string? tooltip = null) => new(key, label, shown, tooltip, enabled ?? (shown.Kind == InfoKind.Spots ? SpotMap.Zones(Told(For(shown))).Count > 0 : InfoPages.Useful(For(shown))));
        switch (target.Kind)
        {
            case InfoKind.Duty:
                if (DutyOf(target) is not { } duty)
                {
                    return [];
                }

                var end = Loot.GivenAtTheEnd(duty); // R-1140
                var parts = Loot.Parts(catalog.LootOf(duty), Won);
                InfoButton[] loot = [.. Loot.Slots(parts).Select(p => Button(p, Loot.PartLabel(p, duty, L.Language), target with { Part = p }, parts.Contains(p), p switch
                {
                    Loot.Coffers => L.T(Text.LootCoffers),
                    Loot.Bought => L.T(Text.LootBought),
                    Loot.Elsewhere when !Loot.HasOwnRewards(duty) => L.T(end ? Text.LootCompletion : Text.LootOther),
                    _ => null,
                }))];
                return duty.Routes.Count == 0 ? loot
                    : [.. loot.Length > 0 ? loot : [Button(0, L.T(Text.InfoRewards), target)], Button(Duties.RoutePage, L.T(Text.StepRoutes), target with { Part = Duties.RoutePage })]; // R-1900
            case InfoKind.Outfit:
                return EntryOf(target.Id) is null ? [] : [Button((int)OutfitPart.Pieces, L.T(Text.PagePieces), target with { Part = (int)OutfitPart.Pieces }), Button((int)OutfitPart.Sources, L.T(Text.PageSources), target with { Part = (int)OutfitPart.Sources })]; // R-1462
            case InfoKind.Prizes:
                return [.. (GameOf(target.Id)?.Tiers ?? []).Select(t => Button(t.Rank, Prizes.RankLabel(t.Rank, L.Language), target with { Part = t.Rank }))]; // R-1151
            case InfoKind.Leve:
                return [.. Enum.GetValues<LevePage>().Select(p => Button((int)p, L.T(p == LevePage.Delivery ? Text.LeveDelivery : Text.InfoRewards), target with { Part = (int)p }))]; // R-790
            case InfoKind.Area:
                return [.. (AreaOf(target) is { } place ? areas.PagesOf(place) : []).Select(p => Button((int)p, L.T(Areas.LabelOf(p, AreaOf(target)?.Group)), p == AreaPage.Spots ? SpotsFrom(target) : target with { Part = (int)p }, p == AreaPage.Goods && AreaOf(target) is { } area ? areas.Sells(area) : null))]; // R-1183, R-1200
            case InfoKind.Monster or InfoKind.AetherCurrent or InfoKind.HuntingLog:
                return InfoPages.Useful(For(SpotsFrom(target))) ? [Button(0, L.T(Text.PageDetails), target), Button(1, L.T(Text.PageSpots), SpotsFrom(target))] : []; // R-1230
            case InfoKind.Standing:
                return [Button(0, L.T(Text.PageDetails), target with { Part = 0 }), .. RankedOf(target) is { Quests.Count: > 0 } ? [Button(Standings.QuestPage, L.T(Text.TabQuests), target with { Part = Standings.QuestPage })] : Array.Empty<InfoButton>(),
                    Button(Standings.GoodsPage, L.T(Text.PageGoods), target with { Part = Standings.GoodsPage }) with { Searched = true }, Button(2, L.T(Text.PageSpots), SpotsFrom(target))]; // R-1543, R-1552
            case InfoKind.Job: // R-1564 to R-1567
                return [.. new[] { (0, Text.PageDetails), (Jobs.QuestPage, Text.TabQuests), (Jobs.OutfitPage, Text.TabOutfits), (Jobs.ActionPage, Text.JobActions) }.Select(p => Button(p.Item1, L.T(p.Item2), target with { Part = p.Item1 }))];
            case InfoKind.Merchant:
                return [.. Enum.GetValues<MerchantPage>().Select(p => Button((int)p, L.T(p switch { MerchantPage.Goods => Text.PageGoods, MerchantPage.Quests => Text.TabQuests, MerchantPage.Prizes => Text.PagePrizes, MerchantPage.Spots => Text.PageSpots, _ => Text.TabCards }), p == MerchantPage.Spots ? SpotsFrom(target) : target with { Part = (int)p }))]; // R-1030
            case InfoKind.Item or InfoKind.Fish:
                var type = TypeOf(target.Id);
                var coffer = IsCoffer(target.Id);
                var grows = MiscItems.KindOf(type) == CollectibleKind.Gardening && InfoPages.Useful(UsePage(target.Id)); // R-1291
                return
                [
                    .. InfoPages.Of(target.Kind, type, InfoPages.Useful(SpotsOf(target)), IsHunt(target.Id), coffer, grows, data.GetExcelSheet<Item>().GetRowOrDefault(target.Id)?.EquipSlotCategory.RowId is > 0, sheets.IsPortraitKit(target.Id))
                        .Select(p => Button((int)p, coffer && p == InfoPage.Uses ? L.T(Text.PageContents) : PageLabel(p), InfoPages.Shown(target, p)) with
                        {
                            Searched = p == InfoPage.Rewards || (p == InfoPage.Uses && (coffer || MiscItems.KindOf(type) == CollectibleKind.Currency)), // R-1294
                        }),
                ];
            default:
                return [];
        }
    }

    /// <summary>The map of a page that is not an item's: its kind is kept apart.</summary>
    private static InfoTarget SpotsFrom(InfoTarget target) => target with { Kind = InfoKind.Spots, Part = (int)target.Kind };

    /// <summary>R-1190, R-1230.</summary>
    private IReadOnlyList<QuestInfoRow> SpotsOf(InfoTarget target)
    {
        switch ((InfoKind?)target.Part)
        {
            case InfoKind.Monster:
                return catalog.Monsters.Lines.TryGetValue(target.Id, out var line)
                    ? SpotMap.Rows(string.Empty, catalog.Monsters.Details[line].Zones.SelectMany(z => z.Places).Select(p => new MapSpot(p, string.Empty, SpotMap.Monster)), L.Language)
                    : [];
            case InfoKind.Merchant:
                return PersonOf(target.Id) is { } person ? SpotMap.Rows(string.Empty, person.Places.Select(p => new MapSpot(p.Place, string.Empty, AreaCards.IconOf(person))), L.Language) : [];
            case InfoKind.HuntingLog:
                return PageOf(target.Id) is { } log
                    ? HuntingLogs.Spots(log, LogOf(log), LogDone(log), m => catalog.Monsters.Lines.TryGetValue(m, out var hunted) ? catalog.Monsters.Details[hunted].Zones : [], L.Language)
                    : [];
            case InfoKind.Standing:
                return RankedOf(target) is { } ranked ? Standings.Spots(ranked, L.Language) : [];
            case InfoKind.AetherCurrent:
                return ZoneOf(target.Id) is { } currents ? AetherCurrents.Spots(currents, OwnedCurrents(), L.Language) : [];
            case InfoKind.Area:
                return AreaOf(target) is { } area ? areas.Rows(area, AreaPage.Spots) : [];
            default:
                return spots.Value.TryGetValue(target.Id, out var coffers)
                    ? TreasureMaps.Rows(string.Empty, coffers, L.Language)
                    : SpotMap.Rows(string.Empty, OriginsOf(target.Id).SelectMany(SpotsOf), L.Language);
        }
    }

    /// <summary>R-1230: where to go for one way to get an item.</summary>
    private IEnumerable<MapSpot> SpotsOf(Origin way)
    {
        MapSpot At(QuestPlace? place, string? name, uint icon) => new(place, name ?? string.Empty, icon) { Inside = way.Seller ?? way.Inside, Quest = way.Quest };
        string Told(params string?[] parts) => string.Join(" - ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
        return way.Kind switch
        {
            OriginKind.Monster when way.Place is { } at && way.Inside is { } page && catalog.Monsters.Lines.TryGetValue(page.Id, out var line)
                => catalog.Monsters.Details[line].Zones.SelectMany(z => z.Places).Where(p => p.Map == at.Map).DefaultIfEmpty(at).Select(p => At(p, way.Text, SpotMap.Monster)),
            OriginKind.Fate => [At(way.Inside is { } fate ? catalog.Fates.Details.GetValueOrDefault(fate.Id)?.Place : null, way.Text, SpotMap.Fate)],
            OriginKind.Gathering => [At(way.Place, Told(way.Second ?? way.Text, way.Third), way.Icon == 0 ? SpotMap.Spot : way.Icon)],
            OriginKind.Fishing => [At(way.Place, Told(way.Second ?? way.Text, way.Third), SpotMap.Fishing)],
            OriginKind.Quest => [At(way.Place, way.Text, SpotMap.Quest)],
            OriginKind.Shop or OriginKind.Exchange or OriginKind.Company => [At(way.Place, way.Second, SpotMap.Merchant)],
            _ => [At(way.Place, way.Text, SpotMap.Spot)],
        };
    }

    private readonly Lazy<IReadOnlyDictionary<uint, int>> mapLevels = client?.mapLevels ?? new(() => data.GetExcelSheet<GatheringItem>().Where(g => g.Item.RowId != 0 && g.GatheringItemLevel.RowId != 0)
        .GroupBy(g => g.Item.RowId).ToDictionary(g => g.Key, g => (int)(g.First().GatheringItemLevel.ValueNullable?.GatheringItemLevel ?? 0)));

    /// <summary>R-1241: a treasure map is at every gathering point of its level, which no sheet lists.</summary>
    private IEnumerable<Origin> HuntSource(uint item)
        => spots.Value.ContainsKey(item) && mapLevels.Value.GetValueOrDefault(item) is > 0 and var level
            ? [new Origin(OriginKind.Gathering, L.T(Text.HuntNodes)) { Third = level.ToString(System.Globalization.CultureInfo.InvariantCulture) }]
            : [];

    /// <summary>R-1270: a treasure map, even one whose spots are not known.</summary>
    private bool IsHunt(uint item)
    {
        const uint TreasureMaps = 18; // FilterGroup
        return spots.Value.ContainsKey(item) || data.GetExcelSheet<Item>().GetRowOrDefault(item)?.FilterGroup == TreasureMaps;
    }

    /// <summary>R-1242: the dungeons of the portal, then the lines of the collections that name this map.</summary>
    private IReadOnlyList<QuestInfoRow> HuntOf(uint item)
    {
        const string Category = "Treasure Hunt"; // of the sources
        const uint TreasureType = 9; // ContentType
        if (Single(item) is not { } map || !IsHunt(item))
        {
            return [];
        }

        IReadOnlyList<string> maps = [.. spots.Value.Keys.Append(item).Distinct().Select(Single).OfType<LootItem>().Select(m => m.Name)];
        var portals = TreasureMaps.Portals.GetValueOrDefault(item, []).Select(d => Duties.KindOf(TreasureType) is { } kind ? new InfoTarget(InfoKind.Duty, d, kind) : null).OfType<InfoTarget>()
            .Select(t => (Target: t, Duty: DutyOf(t))).Where(d => d.Duty is not null)
            .Select(d => new QuestInfoRow(string.Empty, Names.Capitalize(d.Duty!.Name) ?? string.Empty) { Icon = d.Duty.Icon, Inside = d.Target }).ToList();
        IReadOnlyList<QuestInfoRow> coffer = [.. ItemUses.Rows(map, UsesOf(item), Won, L.Language).Skip(1)
            .Select(r => r.IsHeader && r.Label == L.T(Text.UseContents) ? r with { Label = L.T(Text.LootTitle) } : r)]; // R-1270
        var held = coffer.Select(r => r.ItemId).Where(i => i != 0).ToHashSet();
        var named = states.ObtainedFrom((_, e) => e.Sources.Any(s => s.Category == Category && TreasureMaps.Names(s.Label, map.Name, maps)))
            .Select(t => (t.Title, (IReadOnlyList<QuestInfoRow>)[.. t.Rows.Where(r => !held.Contains(r.ItemId))])); // not twice
        return Areas.Sections(map.Name, named.Prepend((string.Empty, coffer)).Prepend((L.T(Text.HuntPortal), portals)));
    }

    private static string PageLabel(InfoPage page) => L.T(page switch
    {
        InfoPage.Sources => Text.PageSources,
        InfoPage.Desynthesis => Text.OriginDesynthesis,
        InfoPage.Reduction => Text.OriginReduction,
        InfoPage.Spots => Text.PageSpots,
        InfoPage.Rewards => Text.InfoRewards,
        InfoPage.Harvest => Text.OriginGathering,
        _ => Text.PageUses,
    });

    /// <summary>R-741: the items to start from, the most likely first.</summary>
    private IEnumerable<Origin> Salvaged(uint item)
    {
        var items = data.GetExcelSheet<Item>();
        return new[] { OriginKind.Desynthesis, OriginKind.Reduction }.SelectMany(kind => catalog.Origins.SalvagedFrom(item, kind)
            .OrderByDescending(f => f.Result.Chance).ThenBy(f => f.Source)
            .Select(f => items.GetRowOrDefault(f.Source) is { } from && from.Name.ExtractText() is { Length: > 0 } name
                ? new Origin(kind, Names.Capitalize(name)!) { Second = f.Result.Percent(L.Language), Icon = from.Icon, Inside = new InfoTarget(InfoKind.Item, f.Source) }
                : null)
            .OfType<Origin>());
    }

    /// <summary>R-740, R-741.</summary>
    private IReadOnlyList<QuestInfoRow> SalvageOf(uint id, bool desynthesis)
    {
        var items = data.GetExcelSheet<Item>();
        if (items.GetRowOrDefault(id) is not { } item || Single(id) is not { } named)
        {
            return [];
        }

        string? Job(Item of) => desynthesis ? Names.Capitalize(of.ClassJobRepair.ValueNullable?.Name.ExtractText()) : null;
        int Level(Item of) => desynthesis ? (int)of.LevelItem.RowId : 0;
        var from = new List<SalvageSource>();
        foreach (var (source, result) in catalog.Origins.SalvagedFrom(id, desynthesis ? OriginKind.Desynthesis : OriginKind.Reduction))
        {
            if (Single(source) is { } giver && items.GetRowOrDefault(source) is { } row)
            {
                from.Add(new SalvageSource(giver, result, desynthesis ? row.ClassJobRepair.RowId : 0, Job(row), Level(row)));
            }
        }

        var salvage = catalog.Origins.Salvage;
        var results = (desynthesis ? salvage.Desynthesis : salvage.Reduction).GetValueOrDefault(id) ?? [];
        var allowed = desynthesis ? item.Desynth > 0 : salvage.Reduces(id, item.AetherialReduce); // R-1361
        return SalvageInfo.Rows(
            new SalvageFacts(named.Name)
            {
                Allowed = allowed,
                Job = Job(item),
                Level = Level(item),
                Results = allowed ? [.. results.Select(r => (Item: Single(r.Item), Result: r)).Where(r => r.Item is not null).Select(r => (r.Item!, r.Result))] : [],
                From = from,
            },
            L.Language);
    }

    /// <summary>R-730: the item of a fish.</summary>
    private IReadOnlyList<QuestInfoRow> FishOf(uint itemId)
    {
        const uint Intuition = 568; // Status
        var id = LineOf(itemId);
        if (id == 0 || Single(itemId) is not { } fish)
        {
            return [];
        }

        var book = Fishing.IsSpearfish(id) ? null : data.GetExcelSheet<FishParameter>().GetRowOrDefault(id)?.GatheringSubCategory.ValueNullable?.Item is { RowId: not 0 } item ? item.ValueNullable : null;
        return FishInfo.Rows(
            new FishFacts(fish, uses.GetAwaiter().GetResult().Guides.GetValueOrDefault(itemId))
            {
                Book = book is { } folklore ? new RecipeNeed(folklore.Name.ExtractText(), folklore.RowId, character.HasRead(folklore)) { Icon = folklore.Icon } : null,
                Spots = [.. OriginsOf(itemId).Where(o => o.Kind == OriginKind.Fishing && o.Place is null)], // R-774, R-1231: the others are on the map
            },
            new FishNames(
                i => WithCatch(Single(i)),
                i => LineOf(i) != 0,
                w => data.GetExcelSheet<Weather>().GetRowOrDefault(w)?.Name.ExtractText(),
                a => data.GetExcelSheet<Lumina.Excel.Sheets.Action>().GetRowOrDefault(a) is { } action ? (action.Name.ExtractText(), action.Icon) : null)
            {
                Intuition = data.GetExcelSheet<Status>().GetRowOrDefault(Intuition)?.Name.ExtractText(),
            },
            L.Language,
            SkyOf(itemId));
    }

    /// <summary>A fish and whether it was caught.</summary>
    private LootItem? WithCatch(LootItem? item)
        => item is not null && LineOf(item.Id) is var line and not 0 ? item with { State = states.State((CollectibleKind.Fish, line)) } : item;

    /// <summary>R-735: ocean fishing has no spot in the sheets, only the place of its line.</summary>
    public IReadOnlyList<Origin> OriginsOf(uint item)
    {
        IReadOnlyList<Origin> known = [.. catalog.Origins.Of(item), .. Salvaged(item), .. HuntSource(item)];
        var line = LineOf(item);
        return line == 0 || known.Any(o => o.Kind == OriginKind.Fishing)
            ? known
            : [.. catalog.Fish.Sources.For(line).Select(s => new Origin(OriginKind.Fishing, s.Label) { Place = catalog.Places.GetValueOrDefault((CollectibleKind.Fish, line)) }), .. known];
    }

    /// <summary>The line of the fish tab that stands for an item, 0 for none.</summary>
    private uint LineOf(uint item) => fishLines.GetValueOrDefault(item);

    /// <summary>R-695, F67.</summary>
    private IReadOnlyList<QuestInfoRow> RecipeOf(uint id)
    {
        const uint Crystals = 59; // ItemUICategory
        const uint FirstCrafter = 8;
        const long Percent = 100;
        if (data.GetExcelSheet<Recipe>().GetRowOrDefault(id) is not { } recipe || ItemOf(recipe.ItemResult.RowId) is not { } result)
        {
            return [];
        }

        var parts = new List<RecipePart>();
        var items = data.GetExcelSheet<Item>();
        for (var i = 0; i < recipe.Ingredient.Count; i++)
        {
            var part = recipe.Ingredient[i].RowId;
            if (part != 0 && recipe.AmountIngredient[i] != 0 && ItemOf(part) is { } item)
            {
                parts.Add(new RecipePart(item, recipe.AmountIngredient[i], items.GetRowOrDefault(part)?.ItemUICategory.RowId == Crystals));
            }
        }

        var crafter = catalog.Crafts.Jobs.GetValueOrDefault(id) ?? string.Empty;
        var table = recipe.RecipeLevelTable.ValueNullable;
        var job = data.GetExcelSheet<ClassJob>().GetRowOrDefault(recipe.CraftType.RowId + FirstCrafter);
        return RecipeInfo.Rows(
            new RecipeFacts(result, recipe.AmountResult, crafter, parts)
            {
                Level = table is { ClassJobLevel: > 0 } asked ? $"{asked.ClassJobLevel} {new string('★', asked.Stars)}".TrimEnd() : null,
                LevelMet = job is { } j && table is { } t ? character.HasLevel(j, t.ClassJobLevel) : null,
                Difficulty = (table?.Difficulty ?? 0) * recipe.DifficultyFactor / Percent,
                Durability = (table?.Durability ?? 0) * recipe.DurabilityFactor / Percent,
                Quality = (table?.Quality ?? 0) * recipe.QualityFactor / Percent,
                AdjustedAt = recipe.MaxAdjustableJobLevel.RowId == 0 ? 0 : table?.ClassJobLevel ?? 0,
                Book = recipe.SecretRecipeBook.RowId != 0 && recipe.SecretRecipeBook.ValueNullable is { } book ? new RecipeNeed(book.Name.ExtractText(), book.Item.RowId, character.Knows(book)) { Icon = book.Item.ValueNullable?.Icon ?? 0u } : null,
                Quest = recipe.Quest.RowId != 0 && recipe.Quest.ValueNullable is { } quest ? new RecipeNeed(quest.Name.ExtractText().TrimStart('\uE0BE', '\uE0BF', ' '), quest.RowId, character.Done(quest)) : null,
                Craftsmanship = recipe.RequiredCraftsmanship,
                Control = recipe.RequiredControl,
                MinQuality = recipe.RequiredQuality,
                Equipment = recipe.ItemRequired.RowId != 0 && Single(recipe.ItemRequired.RowId) is { } tool ? new RecipeNeed(tool.Name, tool.Id) { Icon = tool.Icon } : null,
                Status = recipe.StatusRequired.RowId == 0 ? null : recipe.StatusRequired.ValueNullable?.Name.ExtractText(),
                Specialist = recipe.IsSpecializationRequired ? crafter : null,
            },
            character.Stock,
            L.Language);
    }

    /// <summary>R-698: with its contents for a coffer.</summary>
    private LootItem? ItemOf(uint id)
        => Single(id) is { } item && catalog.Origins.Supplement.Containers.TryGetValue(id, out var contents)
            ? item with { Contents = [.. contents.Select(Won).OfType<LootItem>()] }
            : Single(id);

    /// <summary>R-1722: these items, without what the settings leave out.</summary>
    public IReadOnlyList<LootItem> Rewards(IEnumerable<uint> items) => [.. items.Select(Won).OfType<LootItem>()];

    /// <summary>R-1425: a reward, null when the settings leave it out.</summary>
    private LootItem? Won(uint id) => states.LeavesOut(id) ? null : Single(id);

    private LootItem? Given(uint id) => states.LeavesOut(id) ? null : ItemOf(id);

    private LootItem? Single(uint id)
        => data.GetExcelSheet<Item>().GetRowOrDefault(id) is { } item && item.Name.ExtractText() is { Length: > 0 } name
            ? new LootItem(id, Names.Capitalize(name)!, item.Icon, item.EquipSlotCategory.RowId != 0, states.StateOf(new QuestGain(QuestGainKind.Item, id, name)))
            : null;

    private QuestState? DutyState(Origin origin) => origin is { Kind: OriginKind.Duty, Inside: { Kind: InfoKind.Duty } duty } ? states.State((duty.Tab, duty.Id)) : null;
}

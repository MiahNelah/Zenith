using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Game;
using Zenith.Services;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Ui;

/// <summary>What the window shows, with the choices of the player.</summary>
/// <param name="Version">Changes with what the character has and with the wishlist.</param>
/// <param name="Hidden">R-2095: neither shown nor counted.</param>
/// <param name="Folds">Changes with the closed sections of the loot.</param>
internal sealed record LogbookAsked(uint Zone, LootPlace? Place, int Version, LogbookSections Hidden, LogbookSections Closed, bool HideOwned, int Folds, ReminderKinds Reminders, bool RemindersClosed);

/// <param name="Loot">Some of it is loot.</param>
internal sealed record LogbookPage(QuestInfoRow? Overall, IReadOnlyList<QuestInfoRow> Rows, bool Loot);

/// <summary>Spec F219: what is left to do in a zone. Framework thread only, but for <see cref="Prepare"/>.</summary>
internal sealed class LogbookOverview(IDataManager data, GameDataCatalog catalog, SpoilerGuard spoilers, CollectibleTracker tracker, DetailCards details, LootOverview loots, Func<IReadOnlyList<CollectibleTab>> tabs)
{
    private readonly Lazy<ILookup<uint, (RawCollectible Quest, QuestPlace Place)>> quests = new(() => QuestsByZone(data, catalog));
    private readonly Lazy<ILookup<uint, (uint Fish, QuestPlace Place)>> fish = new(() => FishByZone(data, catalog));
    private (uint Zone, int Version, IReadOnlyList<LogbookGroup> Groups)? known;
    private (LootPlace Place, int Version, IReadOnlyList<LootSection> Sections)? given;
    private (LogbookAsked Asked, IReadOnlyList<QuestInfoRow> Rows)? lines; // the same ones while nothing changes

    /// <summary>R-2091: the wished items, in any tab.</summary>
    public Func<IEnumerable<uint>> Wishes { get; set; } = () => [];

    /// <summary>R-2111.</summary>
    public Func<RemindersSeen> Reminders { get; set; } = () => RemindersSeen.Empty;

    /// <summary>The first opening does not wait for the sheets.</summary>
    public void Prepare() => _ = (quests.Value, fish.Value);

    /// <summary>A story version of a zone has the map of the usual one.</summary>
    private uint Usual(uint territory)
        => data.GetExcelSheet<TerritoryType>().GetRowOrDefault(territory)?.Map.ValueNullable?.TerritoryType.RowId is { } usual and not 0 ? usual : territory;

    public string? NameOf(uint territory) => data.GetExcelSheet<TerritoryType>().GetRowOrDefault(territory)?.PlaceName.ValueNullable?.Name.ExtractText() is { Length: > 0 } name ? name : null;

    /// <summary>R-2100: a duty has its loot, a field operation its loot and its zone, any other place its zone.</summary>
    public LogbookPage Read(LogbookAsked asked, IReadOnlySet<string> closedLoot)
    {
        IReadOnlyList<LootSection> loot = [];
        IReadOnlyList<QuestInfoRow> icons = [];
        if (asked.Place is { } place)
        {
            if (given is not { } had || had.Place != place || had.Version != asked.Version)
            {
                given = had = (place, asked.Version, loots.Sections(place));
            }

            loot = had.Sections;
            if (lines is not { } before || before.Asked != asked)
            {
                lines = before = (asked, DutyLoots.Rows(loot, asked.HideOwned, closedLoot, Native.LootSlotsNode.Icons, L.Language));
            }

            icons = before.Rows;
        }

        IReadOnlyList<LogbookGroup> groups = asked.Place?.Duty is null ? [.. Groups(Usual(asked.Zone), asked.Version).Where(g => !asked.Hidden.HasFlag(g.Section))] : [];
        var zone = Usual(asked.Zone);
        IReadOnlyList<LogbookGroup> now = [.. groups.Select(g => asked.Closed.HasFlag(g.Section) ? g : g with { Left = [.. g.Left.Select(s => s with { Hours = HoursOf(s, zone), Awaited = s.Kind == CollectibleKind.Vista ? details.VistaAwaits(s.Id) : null })] })];
        IReadOnlyList<QuestInfoRow> reminders = asked.Place?.Duty is null // R-2110: nothing can be done about them in a duty
            ? Core.Collectibles.Reminders.Rows(Reminders(), asked.Reminders, asked.RemindersClosed, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), LengthOf, L.Language) : [];
        return new LogbookPage(LogbookInfo.Overall(loot, groups, L.Language), [.. reminders, .. LogbookInfo.Page(icons, now, asked.Closed, L.Language)], loot.Count > 0);
    }

    private long LengthOf(uint task) => (data.GetExcelSheet<RetainerTask>().GetRowOrDefault(task)?.MaxTimemin ?? 0) * 60L; // R-2113

    private IReadOnlyList<LogbookGroup> Groups(uint zone, int version)
    {
        if (known is not { } made || made.Zone != zone || made.Version != version)
        {
            known = made = (zone, version, [.. ((LogbookGroup?[])[Currents(zone), VistasOf(zone), .. QuestsOf(zone), FishOf(zone), Sold(zone)]).OfType<LogbookGroup>()]);
        }

        return made.Groups;
    }

    private (uint Zone, int Version, IReadOnlyList<LogbookSpot> Spots)? watched;

    /// <summary>R-2140: what can be done now, but for what the player hid; null while something is not read yet. Asked every two seconds, the window closed.</summary>
    public ReadyNow? Ready(uint territory, int version, LogbookSections hidden, ReminderKinds kinds)
    {
        if (!fish.IsValueCreated || !details.KnowsFish || tracker.UnlockTest(CollectibleKind.Vista) is null || tracker.UnlockTest(CollectibleKind.Fish) is null)
        {
            return null;
        }

        var zone = Usual(territory);
        if (watched is not { } made || made.Zone != zone || made.Version != version)
        {
            watched = made = (zone, version, [.. new[] { VistasOf(zone), FishOf(zone) }.OfType<LogbookGroup>().SelectMany(g => g.Left)]);
        }

        IReadOnlyList<uint> Open(CollectibleKind kind, LogbookSections section)
            => hidden.HasFlag(section) ? [] : [.. made.Spots.Where(s => s.Kind == kind && HoursOf(s, zone) == HoursState.Open).Select(s => s.Id)];
        return new ReadyNow(
            Core.Collectibles.Reminders.Ready(Reminders(), kinds, DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
            Open(CollectibleKind.Vista, LogbookSections.Vistas),
            Open(CollectibleKind.Fish, LogbookSections.Fish));
    }

    private HoursState? HoursOf(LogbookSpot spot, uint zone) => spot.Kind switch
    {
        CollectibleKind.Vista => details.VistaNow(spot.Id),
        CollectibleKind.Fish => details.FishNow(spot.Id, zone),
        _ => null,
    };

    /// <summary>R-2093: null for a tab that is not followed, or not read.</summary>
    private (CollectibleTab Tab, Func<uint, bool> Has)? Followed(CollectibleKind kind)
        => tabs().FirstOrDefault(t => t.Kind == kind) is { Follows: true } tab && tracker.UnlockTest(kind) is { } has ? (tab, has) : null;

    private LogbookGroup? Currents(uint zone)
    {
        if (Followed(CollectibleKind.AetherCurrent) is not { } own
            || catalog.Currents.Details.Values.FirstOrDefault(z => z.Spots.Any(s => s.Quest == 0 && s.Place?.Territory == zone)) is not { } here || spoilers.Hides(own.Tab, here.Id))
        {
            return null;
        }

        var page = new InfoTarget(InfoKind.AetherCurrent, here.Id, CollectibleKind.AetherCurrent);
        var field = here.Spots.Where(s => s.Quest == 0).Select((s, i) => (Spot: s, Name: L.F(Text.CurrentName, i + 1)));
        var given = here.Spots.Where(s => s.Quest != 0).Select(s => (Spot: s, Name: s.QuestName?.Trim() ?? string.Empty));
        return new LogbookGroup(
            LogbookSections.Currents,
            (here.Spots.Count(s => own.Has(s.Id)), here.Spots.Count),
            [
                .. field.Concat(given).Where(c => !own.Has(c.Spot.Id) && (c.Spot.Quest == 0 || !spoilers.HidesQuest(c.Spot.Quest)))
                    .Select(c => new LogbookSpot(c.Name, c.Spot.Quest == 0 ? SpotMap.Current : SpotMap.Quest, c.Spot.Place) { Kind = CollectibleKind.AetherCurrent, Id = c.Spot.Id, Quest = c.Spot.Quest, Page = c.Spot.Quest == 0 ? page : null }),
            ]);
    }

    private LogbookGroup? VistasOf(uint zone)
    {
        if (Followed(CollectibleKind.Vista) is not { } own)
        {
            return null;
        }

        var here = catalog.Collectibles[CollectibleKind.Vista]
            .Where(v => catalog.Places.GetValueOrDefault((CollectibleKind.Vista, v.Id))?.Territory == zone && own.Tab.FollowsItem(v.Id) && !spoilers.Hides(own.Tab, v.Id) && tracker.GateOf(v.Id)?.Locked != true /* R-2492 */).ToList();
        return new LogbookGroup(
            LogbookSections.Vistas,
            (here.Count(v => own.Has(v.Id)), here.Count),
            [
                .. here.Where(v => !own.Has(v.Id)).Select(v => new LogbookSpot(v.Name, v.Icon, catalog.Places[(CollectibleKind.Vista, v.Id)])
                {
                    Kind = CollectibleKind.Vista, Id = v.Id, Page = new InfoTarget(InfoKind.Sources, v.Id, CollectibleKind.Vista),
                    Emote = EmoteOf(v.Id),
                    Note = catalog.Vistas.Sources.For(v.Id).Select(s => string.Join(", ", new[] { s.Facts?.Hours, s.Facts?.Weather }.OfType<string>())).FirstOrDefault(n => n.Length > 0),
                }),
            ]);
    }

    private RowEmote? EmoteOf(uint vista)
        => data.GetExcelSheet<Adventure>().GetRowOrDefault(vista)?.Emote is { RowId: > 0 } asked && asked.ValueNullable is { Icon: not 0 } emote ? new RowEmote(asked.RowId, emote.Name.ExtractText(), emote.Icon) : null;

    /// <summary>R-2091: only those that can be taken now are named; a repeatable one always could, one that is gone never.</summary>
    private IReadOnlyList<LogbookGroup> QuestsOf(uint zone)
    {
        if (Followed(CollectibleKind.Quest) is not { } own)
        {
            return [];
        }

        var here = quests.Value[zone].DistinctBy(q => q.Quest.Id)
            .Select(q => (q.Quest, q.Place, Row: catalog.Quests.Raw.Rows.GetValueOrDefault(q.Quest.Id), Status: details.QuestStateOf(q.Quest.Id)?.Status))
            .Where(q => q.Row?.Repeatable != true && own.Tab.FollowsItem(q.Quest.Id) && (q.Status == RowStatus.Owned || (tracker.QuestGone(q.Quest.Id) != true && !spoilers.HidesQuest(q.Quest.Id)))).ToList();
        var side = here.ToLookup(q => q.Row is not { } row || Quests.TypeOf(row) == QuestType.Side); // R-2096
        return
        [
            .. new[] { (LogbookSections.KeyQuests, false), (LogbookSections.Quests, true) }.Select(s => new LogbookGroup(
                s.Item1,
                (side[s.Item2].Count(q => q.Status == RowStatus.Owned), side[s.Item2].Count()),
                [
                    .. side[s.Item2].Where(q => q.Status == RowStatus.Available).OrderBy(q => q.Row is { } row ? Quests.TypeOf(row) : QuestType.Side).ThenBy(q => q.Row?.Level)
                        .Select(q => new LogbookSpot(q.Quest.Name ?? string.Empty, q.Quest.Icon, q.Place)
                        {
                            Kind = CollectibleKind.Quest, Id = q.Quest.Id, Quest = q.Quest.Id,
                            Note = q.Row is { } row && Quests.TypeOf(row) is not (QuestType.Side or QuestType.Unlock) ? Quests.TypeName(row, L.Language, null) : null, // the blue icon tells the others
                        }),
                ])),
        ];
    }

    private LogbookGroup? FishOf(uint zone)
    {
        if (Followed(CollectibleKind.Fish) is not { } own)
        {
            return null;
        }

        var lines = fish.Value[zone].DistinctBy(f => f.Fish).ToDictionary(f => f.Fish, f => f.Place);
        var here = catalog.Collectibles[CollectibleKind.Fish].Where(f => lines.ContainsKey(f.Id) && own.Tab.FollowsItem(f.Id) && !spoilers.Hides(own.Tab, f.Id)).ToList();
        return new LogbookGroup(
            LogbookSections.Fish,
            (here.Count(f => own.Has(f.Id)), here.Count),
            [
                .. here.Where(f => !own.Has(f.Id)).Select(f => (Line: f, Item: catalog.Fish.Items.GetValueOrDefault(f.Id)))
                    .Select(f => new LogbookSpot(f.Line.Name, f.Line.Icon, lines[f.Line.Id]) { Kind = CollectibleKind.Fish, Id = f.Item, Page = new InfoTarget(InfoKind.Fish, f.Item, CollectibleKind.Fish) }),
            ]);
    }

    /// <summary>R-2091: the wishes that someone sells or exchanges here.</summary>
    private LogbookGroup Sold(uint zone)
    {
        var items = data.GetExcelSheet<Item>();
        var sold = new List<LogbookSpot>();
        foreach (var id in Wishes().Distinct().Where(i => !spoilers.HidesItem(i)))
        {
            if (details.OriginsOf(id).FirstOrDefault(o => o.Kind is OriginKind.Shop or OriginKind.Exchange or OriginKind.Company && o.Place?.Territory == zone) is { } way && items.GetRowOrDefault(id) is { } item)
            {
                sold.Add(new LogbookSpot(item.Name.ExtractText(), item.Icon, way.Place) { Id = id, Page = new InfoTarget(InfoKind.Item, id), Note = way.Seller is { } seller ? catalog.Origins.Merchant(seller.Id)?.Name : null });
            }
        }

        return new LogbookGroup(LogbookSections.Wishes, null, sold);
    }

    private static ILookup<uint, (RawCollectible Quest, QuestPlace Place)> QuestsByZone(IDataManager data, GameDataCatalog catalog)
    {
        var sheet = data.GetExcelSheet<Quest>();
        return catalog.Quests.Rows
            .SelectMany(r => (catalog.Quests.Variants.GetValueOrDefault(r.Id) ?? [r.Id]).Select(v => (Quest: r, Place: sheet.TryGetRow(v, out var quest) ? QuestFactsReader.PlaceOf(quest) : null)))
            .Where(q => q.Place is { Territory: not 0 }).ToLookup(q => q.Place!.Territory, q => (q.Quest, q.Place!));
    }

    /// <summary>A fish may be in several zones; its line only tells the first one.</summary>
    private static ILookup<uint, (uint Fish, QuestPlace Place)> FishByZone(IDataManager data, GameDataCatalog catalog)
    {
        var lines = catalog.Fish.Items.Where(f => Fishing.IsLogged(f.Key)).ToLookup(f => f.Value, f => f.Key);
        var found = new List<(uint Fish, QuestPlace Place)>();
        foreach (var spot in data.GetExcelSheet<FishingSpot>())
        {
            if (MapPlaces.AtPixels(spot.TerritoryType.ValueNullable, spot.X, spot.Z) is { } place)
            {
                found.AddRange(spot.Item.Where(i => i.RowId != 0).SelectMany(i => lines[i.RowId]).Where(f => !Fishing.IsSpearfish(f)).Select(f => (f, place)));
            }
        }

        found.AddRange(catalog.Places.Where(p => p.Key.Kind == CollectibleKind.Fish).Select(p => (p.Key.Id, p.Value)));
        return found.ToLookup(f => f.Place.Territory);
    }
}

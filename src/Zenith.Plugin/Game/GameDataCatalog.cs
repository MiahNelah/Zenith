using Zenith.Core.Collectibles;
using Zenith.Core.Outfits;
using Zenith.Core.Sources;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Game;

/// <summary>Static game data (Excel sheets, client language), loaded once.</summary>
internal sealed class GameDataCatalog
{
    private GameDataCatalog(
        IReadOnlyList<OutfitSet> sets, IReadOnlyList<CabinetEntry> cabinet, IReadOnlyDictionary<uint, uint> icons, CollectibleData collectibles)
    {
        Collectibles = collectibles.Catalogs;
        HairstyleRows = collectibles.HairstyleRows;
        FacewearStyleOfItem = collectibles.FacewearStyleOfItem;
        FrameSources = collectibles.FrameSources;
        AchievementSources = collectibles.AchievementSources;
        AchievementCategoryNames = collectibles.AchievementCategoryNames;
        Titles = collectibles.Titles;
        UnlockItems = collectibles.UnlockItems;
        told = Task.Run(ReadTold);
        Fish = collectibles.Fish;
        Vistas = collectibles.Vistas;
        Leves = collectibles.Extra.Leves;
        Dungeons = collectibles.Extra.Dungeons;
        Trials = collectibles.Extra.Trials;
        Raids = collectibles.Extra.Raids;
        AllianceRaids = collectibles.Extra.AllianceRaids;
        VariantDungeons = collectibles.Extra.VariantDungeons;
        DeepDungeons = collectibles.Extra.DeepDungeons;
        TreasureDungeons = collectibles.Extra.TreasureDungeons;
        Quests = collectibles.Extra.Quests;
        Weapons = collectibles.Extra.Weapons;
        Tools = collectibles.Extra.Tools;
        Armours = collectibles.Extra.Armours;
        Crafts = collectibles.Extra.Crafts;
        Fates = collectibles.Extra.Fates;
        Origins = collectibles.Extra.Origins;
        Misc = collectibles.Extra.Misc;
        Monsters = collectibles.Extra.Monsters;
        Npcs = collectibles.Extra.Npcs;
        Areas = collectibles.Extra.Areas;
        Voyages = collectibles.Extra.Voyages;
        Currents = collectibles.Extra.Currents;
        HuntingLogs = collectibles.Extra.HuntingLogs;
        Standings = collectibles.Extra.Standings;
        Jobs = collectibles.Extra.Jobs;
        AllDuties = collectibles.Extra.AllDuties;
        Events = collectibles.Extra.Events;
        Places = collectibles.Extra.Places;
        RelicSeries = collectibles.Extra.Series;
        CategoryNames = collectibles.Extra.Names;
        Sets = sets;
        SetIds = sets.Select(s => s.SetId).ToHashSet();
        Cabinet = cabinet;
        Icons = icons;
        Resolver = new OwnershipResolver(sets);
    }

    public IReadOnlyList<OutfitSet> Sets { get; }

    public IReadOnlySet<uint> SetIds { get; }

    public IReadOnlyList<CabinetEntry> Cabinet { get; }

    /// <summary>Icon id of every set and piece item.</summary>
    public IReadOnlyDictionary<uint, uint> Icons { get; }

    public OwnershipResolver Resolver { get; }

    /// <summary>R-531, R-535: groupings of the outfits.</summary>
    public IReadOnlyList<Core.Overview.Facet> OutfitFacets { get; private init; } = [];

    /// <summary>R-1660: who wears an outfit, as the game says it.</summary>
    public IReadOnlyDictionary<uint, string> OutfitClasses { get; private init; } = new Dictionary<uint, string>();

    /// <summary>R-884.</summary>
    public IReadOnlyDictionary<uint, Core.Overview.ItemProperties> Properties { get; private init; } = new Dictionary<uint, Core.Overview.ItemProperties>();

    /// <summary>R-980.</summary>
    public ItemStatSheet Stats { get; private init; } = new([], new Dictionary<uint, Core.Overview.StatValue[]>());

    /// <summary>R-1113.</summary>
    public IReadOnlySet<uint> Reserved { get; private init; } = new HashSet<uint>();

    /// <summary>R-1122: ClassJobCategory → its classes and jobs, none for all of them.</summary>
    public IReadOnlyDictionary<uint, IReadOnlyList<uint>> JobsOfCategory { get; private init; } = new Dictionary<uint, IReadOnlyList<uint>>();

    public IReadOnlyDictionary<uint, IReadOnlyList<uint>> LeveJobs { get; private init; } = new Dictionary<uint, IReadOnlyList<uint>>();

    /// <summary>R-1122: recipe → its class.</summary>
    public IReadOnlyDictionary<uint, uint> Crafters { get; private init; } = new Dictionary<uint, uint>();

    public IReadOnlyDictionary<int, string> Waters { get; private init; } = new Dictionary<int, string>();

    /// <summary>Minions, mounts and Triple Triad cards (spec F12).</summary>
    public IReadOnlyDictionary<CollectibleKind, IReadOnlyList<Collectible>> Collectibles { get; }

    /// <summary>Hairstyle id (UnlockLink) → a representative CharaMakeCustomize row (spec R-141, R-145).</summary>
    public IReadOnlyDictionary<uint, uint> HairstyleRows { get; }

    /// <summary>Facewear unlock item → GlassesStyle row (spec R-174).</summary>
    public IReadOnlyDictionary<uint, uint> FacewearStyleOfItem { get; }

    /// <summary>Portrait frame sources, from the game's own hints (spec R-144).</summary>
    public SourceMetadata FrameSources { get; }

    /// <summary>Achievement sources, from the game's kinds and categories (spec R-251).</summary>
    public SourceMetadata AchievementSources { get; }

    /// <summary>(kind, sheet row) → item that unlocks it, for the game's item tooltips (spec R-302).</summary>
    public IReadOnlyDictionary<(CollectibleKind Kind, uint Id), uint> UnlockItems { get; }

    /// <summary>Titles, their sources and awarding achievements (spec F29).</summary>
    public TitleCatalog Titles { get; }

    /// <summary>F43: fish sources, expansions and items (R-461 to R-463).</summary>
    public FishCatalog Fish { get; }

    /// <summary>F43: sightseeing log sources and expansions (R-465).</summary>
    public VistaCatalog Vistas { get; }

    /// <summary>F44: levequests.</summary>
    public LeveCatalog Leves { get; }

    /// <summary>F45.</summary>
    public DutyCatalog Dungeons { get; }

    public DutyCatalog Trials { get; } // F50

    public DutyCatalog Raids { get; }

    /// <summary>F184.</summary>
    public DutyCatalog AllianceRaids { get; }

    /// <summary>F188.</summary>
    public DutyCatalog VariantDungeons { get; }

    public DutyCatalog DeepDungeons { get; }

    /// <summary>F232.</summary>
    public DutyCatalog TreasureDungeons { get; }

    /// <summary>The tabs of duties, each duty in one of them.</summary>
    public IReadOnlyList<(CollectibleKind Kind, DutyCatalog Catalog)> DutyTabs => [(CollectibleKind.Dungeon, Dungeons), (CollectibleKind.VariantDungeon, VariantDungeons), (CollectibleKind.DeepDungeon, DeepDungeons), (CollectibleKind.TreasureDungeon, TreasureDungeons), (CollectibleKind.Trial, Trials), (CollectibleKind.Raid, Raids), (CollectibleKind.AllianceRaid, AllianceRaids)];

    public QuestCatalog Quests { get; } // F52

    /// <summary>F47: weapons and their relic stages.</summary>
    public RelicCatalog Weapons { get; }

    public RelicCatalog Tools { get; }

    public ArmourCatalog Armours { get; } // F59

    public CraftCatalog Crafts { get; } // F60

    public FateCatalog Fates { get; } // F65

    public IReadOnlyDictionary<CollectibleKind, MiscCatalog> Misc { get; } // F68

    public MonsterCatalog Monsters { get; } // F74

    public NpcCatalog Npcs { get; } // F108

    public IReadOnlyDictionary<CollectibleKind, AreaCatalog> Areas { get; } // F116

    public VoyageCatalog Voyages { get; } // F130

    public CurrentCatalog Currents { get; } // F147

    public LogCatalog HuntingLogs { get; } // F149

    /// <summary>F164.</summary>
    public IReadOnlyDictionary<CollectibleKind, StandingCatalog> Standings { get; }

    public JobCatalog Jobs { get; } // F166

    /// <summary>F167: those of the three tabs.</summary>
    public DutyCatalog AllDuties { get; }

    public EventCatalog Events { get; } // F131

    /// <summary>R-1183: the quests that start in each zone.</summary>
    public IReadOnlyDictionary<uint, IReadOnlyList<NpcQuest>> AreaQuests { get; private init; } = new Dictionary<uint, IReadOnlyList<NpcQuest>>();

    private IReadOnlyDictionary<uint, (CollectibleKind Kind, uint Id)>? itemTabs;

    /// <summary>R-725: the line of a tab that shows an item, made at the first use.</summary>
    public IReadOnlyDictionary<uint, (CollectibleKind Kind, uint Id)> ItemTabs => itemTabs ??= Core.Collectibles.ItemTabs.Build(
        Collectibles.SelectMany(tab => tab.Value.SelectMany(line => line.Variants.Prepend(line.Id).Distinct().Select(v => (tab.Key, line.Id, tab.Key switch
        {
            CollectibleKind.Fish => Fish.Items.GetValueOrDefault(v),
            CollectibleKind.Weapon or CollectibleKind.Tool or CollectibleKind.Armour => v,
            _ when MiscItems.Kinds.Contains(tab.Key) => v,
            _ => UnlockItems.GetValueOrDefault((tab.Key, v)),
        })))));

    public ItemOrigins Origins { get; private set; } // F64

    private readonly Task<IReadOnlyDictionary<DungeonGifts, IReadOnlyList<uint>>> told; // R-1852: the texts are long to read

    /// <summary>The loot of a duty; for a variant or a deep dungeon, with what the texts say and what its currencies buy (F195).</summary>
    public IReadOnlyList<LootGroup> LootOf(DutyRow duty)
    {
        var won = Loot.Of(Origins.Loot, duty);
        return DungeonRewards.Of(duty) is not { } dungeon ? won
            : DungeonRewards.Merge(won, dungeon.Sacks.Concat(told.GetAwaiter().GetResult().GetValueOrDefault(dungeon) ?? []), Origins.BoughtWith(dungeon.Currencies), i => Origins.Supplement.Containers.GetValueOrDefault(i) ?? []);
    }

    private IReadOnlyDictionary<DungeonGifts, IReadOnlyList<uint>> ReadTold()
    {
        var lines = Services.EmbeddedSources.Written.SelectMany(kind => Services.EmbeddedSources.Original(kind).Sets
            .Select(line => (Item: kind == CollectibleKind.Facewear ? line.Key : UnlockItems.GetValueOrDefault((kind, line.Key)), Sources: line.Value))).Where(l => l.Item != 0).ToList();
        return DungeonRewards.All.ToDictionary(d => d, d => (IReadOnlyList<uint>)[.. lines.Where(l => l.Sources.Any(s => DungeonRewards.Gives(d, s))).Select(l => l.Item).Distinct()]);
    }

    /// <summary>R-1482: the lines that are named by an item.</summary>
    public IEnumerable<(Core.Localization.NameKey Line, Core.Localization.NameKey Named)> SameNames
        => Crafts.Items.Select(c => (Core.Localization.NameKeys.Recipe, c)).Concat(Fish.Items.Select(f => (Core.Localization.NameKeys.Fish, f)))
            .Select(l => (new Core.Localization.NameKey(l.Item1, l.Item2.Key), new Core.Localization.NameKey(Core.Localization.NameKeys.Item, l.Item2.Value)));

    /// <summary>R-1483: the same lines, whose origins are told in another language.</summary>
    public GameDataCatalog In(IDataManager language)
    {
        _ = ItemTabs; // made once for all
        var made = (GameDataCatalog)MemberwiseClone();
        made.Origins = Origins.In(language);
        return made;
    }

    /// <summary>R-699: where the lines of the tabs are.</summary>
    public IReadOnlyDictionary<(CollectibleKind Kind, uint Id), QuestPlace> Places { get; }

    public IReadOnlyList<RelicSeries> RelicSeries { get; }

    /// <summary>R-473: levequest type (English key) → name in the client language.</summary>
    public IReadOnlyDictionary<string, string> CategoryNames { get; }

    /// <summary>Filter category (English key) → name in the client language (spec R-251).</summary>
    public IReadOnlyDictionary<string, string> AchievementCategoryNames { get; }

    public static GameDataCatalog Load(IDataManager data)
    {
        var items = data.GetExcelSheet<Item>();

        ItemInfo? Lookup(uint id)
        {
            if (!items.TryGetRow(id, out var row))
            {
                return null;
            }

            var (male, female) = row.EquipRestriction.ValueNullable is { } restriction ? (restriction.Male, restriction.Female) : (true, true);
            return new ItemInfo(id, row.Name.ExtractText(), row.EquipSlotCategory.RowId != 0, male, female);
        }

        var rows = data.GetExcelSheet<MirageStoreSetItem>().Select(r => new RawSetRow(r.RowId,
        [
            r.MainHand.RowId, r.OffHand.RowId, r.Head.RowId, r.Body.RowId, r.Hands.RowId, r.Legs.RowId,
            r.Feet.RowId, r.Earrings.RowId, r.Necklace.RowId, r.Bracelets.RowId, r.Ring.RowId,
        ]));

        var sets = OutfitCatalogBuilder.Build(rows, Lookup);

        var cabinet = data.GetExcelSheet<Cabinet>()
            .Where(c => c.Item.RowId != 0)
            .Select(c => new CabinetEntry(c.RowId, c.Item.RowId))
            .ToList();

        var icons = new Dictionary<uint, uint>();
        foreach (var id in sets.SelectMany(s => s.Pieces.Select(p => p.ItemId).Prepend(s.SetId)))
        {
            if (items.TryGetRow(id, out var row))
            {
                icons[id] = row.Icon;
            }
        }

        const uint FirstCrafter = 8;
        var (_, _, jobs) = LoadJobs(data);
        var loaded = LoadCollectibles(data, sets);
        var (outfitFacets, outfitClasses) = LoadOutfitFacets(data, sets);
        return new GameDataCatalog(sets, cabinet, icons, loaded)
        {
            Reserved = ItemPropertyReader.Reserved(data),
            AreaQuests = NpcReader.QuestsIn(data, Core.Collectibles.Areas.All),
            JobsOfCategory = jobs,
            LeveJobs = data.GetExcelSheet<Leve>().ToDictionary(l => l.RowId, l => jobs.GetValueOrDefault(l.ClassJobCategory.RowId) ?? []),
            Crafters = data.GetExcelSheet<Recipe>().ToDictionary(r => r.RowId, r => r.CraftType.RowId + FirstCrafter),
            OutfitFacets = outfitFacets,
            OutfitClasses = outfitClasses,
            Properties = ItemPropertyReader.Load(data, loaded.Extra.Origins.Salvage), Stats = ItemStatReader.Load(data), Waters = ItemPropertyReader.Waters(data),
        };
    }

    /// <summary>R-1358: that every character has.</summary>
    public static bool IsBase(Emote emote) => Emotes.IsBase(emote.UnlockLink, emote.TextCommand.RowId, emote.Icon == 0 ? 0 : emote.Order);

    private sealed record CollectibleData(
        Dictionary<CollectibleKind, IReadOnlyList<Collectible>> Catalogs, Dictionary<uint, uint> HairstyleRows, SourceMetadata FrameSources,
        Dictionary<uint, uint> FacewearStyleOfItem, SourceMetadata AchievementSources, IReadOnlyDictionary<string, string> AchievementCategoryNames,
        TitleCatalog Titles, IReadOnlyDictionary<(CollectibleKind Kind, uint Id), uint> UnlockItems, FishCatalog Fish, VistaCatalog Vistas, ExtraData Extra);

    /// <summary>F44, F45, F47.</summary>
    private sealed record ExtraData(
        LeveCatalog Leves, DutyCatalog Dungeons, DutyCatalog VariantDungeons, DutyCatalog DeepDungeons, DutyCatalog TreasureDungeons, DutyCatalog Trials, DutyCatalog Raids, DutyCatalog AllianceRaids, RelicCatalog Weapons, RelicCatalog Tools, IReadOnlyList<RelicSeries> Series, Dictionary<string, string> Names, QuestCatalog Quests, ArmourCatalog Armours, CraftCatalog Crafts, FateCatalog Fates, ItemOrigins Origins,
        IReadOnlyDictionary<(CollectibleKind Kind, uint Id), QuestPlace> Places,
        IReadOnlyDictionary<CollectibleKind, MiscCatalog> Misc, MonsterCatalog Monsters, NpcCatalog Npcs, IReadOnlyDictionary<CollectibleKind, AreaCatalog> Areas, VoyageCatalog Voyages, EventCatalog Events, CurrentCatalog Currents, LogCatalog HuntingLogs, IReadOnlyDictionary<CollectibleKind, StandingCatalog> Standings, JobCatalog Jobs, DutyCatalog AllDuties);

    private static CollectibleData LoadCollectibles(IDataManager data, IReadOnlyList<OutfitSet> sets)
    {
        IReadOnlyList<Collectible> Build(CollectibleKind kind, IEnumerable<RawCollectible> rows)
            => CollectibleCatalogBuilder.Build(kind, rows, CollectibleVariants.For(kind));

        var supplement = Services.EmbeddedSources.LoadSupplement(); // R-690
        var people = Task.Run(() => new MerchantPlaces(data, supplement.Shops)); // read while the rest is
        var residents = data.GetExcelSheet<TripleTriadCardResident>();
        var catalogs = new Dictionary<CollectibleKind, IReadOnlyList<Collectible>>
        {
            [CollectibleKind.Minion] = Build(CollectibleKind.Minion, data.GetExcelSheet<Companion>()
                .Select(c => new RawCollectible(c.RowId, c.Singular.ExtractText(), c.Icon, c.Order))),
            [CollectibleKind.Mount] = Build(CollectibleKind.Mount, data.GetExcelSheet<Mount>()
                .Select(m => new RawCollectible(m.RowId, m.Singular.ExtractText(), m.Icon, m.Order))),
            // Card icons are 88000 + id; the card number is the resident row's Order.
            [CollectibleKind.TripleTriadCard] = Build(CollectibleKind.TripleTriadCard, data.GetExcelSheet<TripleTriadCard>()
                .Select(c => residents.TryGetRow(c.RowId, out var r)
                    ? new RawCollectible(c.RowId, c.Name.ExtractText(), 88000 + c.RowId, r.Order, (byte)r.TripleTriadCardRarity.RowId)
                    : new RawCollectible(c.RowId, null, 0, 0))),
            // R-140, R-1358: those with an unlock and a text command, then the base ones.
            [CollectibleKind.Emote] = Build(CollectibleKind.Emote, data.GetExcelSheet<Emote>()
                .Select(e => new RawCollectible(e.RowId, Emotes.IsListed(e.UnlockLink, e.TextCommand.RowId, e.Icon == 0 ? 0 : e.Order) ? e.Name.ExtractText() : null, e.Icon, e.Order))),
            [CollectibleKind.Orchestrion] = Build(CollectibleKind.Orchestrion, LoadOrchestrion(data)),
        };

        // R-141: hairstyles are groups of CharaMakeCustomize rows sharing an UnlockLink.
        var items = data.GetExcelSheet<Item>();
        var lobby = data.GetExcelSheet<Lobby>();
        var hairRows = new Dictionary<uint, uint>();
        var hairs = new List<RawCollectible>();
        foreach (var group in data.GetExcelSheet<CharaMakeCustomize>().Where(c => c.UnlockLink != 0).GroupBy(c => (uint)c.UnlockLink))
        {
            var first = group.First();
            // Rows are structs: a default row cannot be read, so look up the item id, not the row.
            var itemId = group.Select(c => c.HintItem.RowId).FirstOrDefault(id => id != 0);
            var name = itemId != 0 && items.TryGetRow(itemId, out var item)
                ? ItemTitle.Extract(item.Name.ExtractText())
                : lobby.TryGetRow(first.Hint.RowId, out var hint) ? hint.Text.ExtractText() : null;
            hairRows[group.Key] = first.RowId;
            hairs.Add(new RawCollectible(group.Key, name, first.Icon, (int)group.Key));
        }

        catalogs[CollectibleKind.Hairstyle] = Build(CollectibleKind.Hairstyle, hairs);

        // R-144: portrait frames, sources from the game's category and obtain hint.
        var portraits = PortraitReader.Read(data);
        var frames = data.GetExcelSheet<BannerFrame>().Select(f => f.RowId).Concat(portraits.SelectMany(PortraitKits.Lines)).Distinct() // R-1623
            .Select(id => (Id: id, Row: PortraitReader.RowOf(data, id))).Where(f => f.Row is not null).Select(f => (f.Id, Row: f.Row!)).ToList();
        catalogs[CollectibleKind.PortraitFrame] = Build(CollectibleKind.PortraitFrame, frames.Select(f => new RawCollectible(f.Id, f.Row.Name, (uint)Math.Max(0, f.Row.Image), f.Row.Order)));
        var frameSources = new Dictionary<uint, IReadOnlyList<SetSource>>();
        foreach (var (id, frame) in frames)
        {
            var category = frame.Category?.Trim();
            if (string.IsNullOrEmpty(category))
            {
                continue;
            }

            var hint = frame.Condition?.UnlockHint.ValueNullable?.Text.ExtractText() ?? string.Empty;
            var colon = hint.IndexOf(':', StringComparison.Ordinal);
            frameSources[id] = [new SetSource(category, (colon >= 0 ? hint[(colon + 1)..] : hint).Trim())];
        }

        // R-170: fashion accessories, without the former glasses sharing a generic icon.
        catalogs[CollectibleKind.FashionAccessory] = Build(CollectibleKind.FashionAccessory, RawCollectibles.WithoutSharedIcons(
            data.GetExcelSheet<Ornament>().Select(o => new RawCollectible(o.RowId, o.Singular.ExtractText(), o.Icon, o.Order))));

        // R-174: unlock item → style, to place FFXIV Collect's sources; R-171: only styles some item unlocks.
        var glasses = data.GetExcelSheet<Glasses>();
        var styleOfItem = new Dictionary<uint, uint>();
        foreach (var item in items)
        {
            if (item.ItemAction.ValueNullable?.Action.RowId == FacewearUnlockAction
                && glasses.TryGetRow(item.AdditionalData.RowId, out var g) && g.Style.RowId != 0)
            {
                styleOfItem[item.RowId] = g.Style.RowId;
            }
        }

        var unlockable = styleOfItem.Values.ToHashSet();
        catalogs[CollectibleKind.Facewear] = Build(CollectibleKind.Facewear, data.GetExcelSheet<GlassesStyle>()
            .Select(s => new RawCollectible(s.RowId, unlockable.Contains(s.RowId) ? s.Name.ExtractText() : null, (uint)Math.Max(0, s.Icon), s.Order)));

        // R-172: blue magic, numbered like cards.
        var aozTransient = data.GetExcelSheet<AozActionTransient>();
        catalogs[CollectibleKind.BlueMagic] = Build(CollectibleKind.BlueMagic, data.GetExcelSheet<AozAction>()
            .Select(a => a.Action.RowId != 0 && aozTransient.TryGetRow(a.RowId, out var tr)
                ? new RawCollectible(a.RowId, a.Action.ValueNullable?.Name.ExtractText(), tr.Icon, tr.Number)
                : new RawCollectible(a.RowId, null, 0, 0)));

        // R-173: beastmaster beasts.
        catalogs[CollectibleKind.Beast] = Build(CollectibleKind.Beast, LoadBeasts(data));

        var (achievements, achievementSources, achievementNames, rewards) = LoadAchievements(data);
        catalogs[CollectibleKind.Achievement] = Build(CollectibleKind.Achievement, achievements);

        // F29: titles, with the achievements that award them.
        var titles = Core.Collectibles.Titles.Build(
            data.GetExcelSheet<Title>().Select(t => new TitleRow(t.RowId, t.Masculine.ExtractText(), t.Feminine.ExtractText(), t.IsPrefix, t.Order)),
            rewards,
            Ui.L.Language);
        catalogs[CollectibleKind.Title] = Build(CollectibleKind.Title, titles.Rows);

        // F43: fish and the sightseeing log.
        var fish = LoadFish(data);
        catalogs[CollectibleKind.Fish] = Build(CollectibleKind.Fish, fish.Rows);
        var vistas = LoadVistas(data);
        catalogs[CollectibleKind.Vista] = Build(CollectibleKind.Vista, vistas.Rows);

        // F44: chocobo bardings and levequests; F45: duties; F47: weapons and relics.
        catalogs[CollectibleKind.Barding] = Build(CollectibleKind.Barding, data.GetExcelSheet<BuddyEquip>()
            .Select(b => new RawCollectible(b.RowId, b.Name.ExtractText(), (uint)(b.IconBody != 0 ? b.IconBody : b.IconHead != 0 ? b.IconHead : b.IconLegs), b.Order)));
        var names = new Dictionary<string, string>(SourceCategories.Comparer);
        var leves = LoadLeves(data, names);
        catalogs[CollectibleKind.Leve] = Build(CollectibleKind.Leve, leves.Rows);
        var duties = WithUnlockQuests(data, LoadDuties(data));
        var dungeons = Duties.Build(CollectibleKind.Dungeon, duties, Ui.L.Language);
        var trials = Duties.Build(CollectibleKind.Trial, duties, Ui.L.Language);
        catalogs[CollectibleKind.Trial] = Build(CollectibleKind.Trial, trials.Rows);
        var raids = Duties.Build(CollectibleKind.Raid, duties, Ui.L.Language);
        catalogs[CollectibleKind.Dungeon] = Build(CollectibleKind.Dungeon, dungeons.Rows);
        catalogs[CollectibleKind.Raid] = Build(CollectibleKind.Raid, raids.Rows);
        var alliances = Duties.Build(CollectibleKind.AllianceRaid, duties, Ui.L.Language); // F184
        catalogs[CollectibleKind.AllianceRaid] = Build(CollectibleKind.AllianceRaid, alliances.Rows);
        var variants = Duties.Build(CollectibleKind.VariantDungeon, duties, Ui.L.Language); // F188
        catalogs[CollectibleKind.VariantDungeon] = Build(CollectibleKind.VariantDungeon, variants.Rows);
        var deeps = Duties.Build(CollectibleKind.DeepDungeon, duties, Ui.L.Language);
        catalogs[CollectibleKind.DeepDungeon] = Build(CollectibleKind.DeepDungeon, deeps.Rows);
        var treasures = Duties.Build(CollectibleKind.TreasureDungeon, duties, Ui.L.Language); // F232
        catalogs[CollectibleKind.TreasureDungeon] = Build(CollectibleKind.TreasureDungeon, treasures.Rows);
        var allDuties = Duties.Build(CollectibleKind.Instance, duties, Ui.L.Language); // F167
        catalogs[CollectibleKind.Instance] = Build(CollectibleKind.Instance, allDuties.Rows);
        var series = Services.EmbeddedSources.LoadRelics();
        var fates = FateReader.Load(data, supplement);
        catalogs[CollectibleKind.Fate] = Build(CollectibleKind.Fate, fates.Rows);
        var voyages = VoyageReader.Load(data);
        catalogs[CollectibleKind.Voyage] = Build(CollectibleKind.Voyage, voyages.Rows);
        var currents = CurrentReader.Load(data);
        catalogs[CollectibleKind.AetherCurrent] = Build(CollectibleKind.AetherCurrent, currents.Rows); // F147
        var events = VoyageReader.Events(data);
        catalogs[CollectibleKind.Event] = Build(CollectibleKind.Event, events.Rows);
        var origins = new ItemOrigins(data, voyages, supplement, Services.EmbeddedSources.LoadSalvage(), Services.EmbeddedSources.LoadLoot(), Services.EmbeddedSources.LoadPrizes(), [.. new[] { dungeons, variants, deeps, treasures, trials, raids, alliances }.SelectMany(c => c.Details.Values)], fates.Details, people);
        Core.Overview.Facet OriginOf(IReadOnlyList<RawCollectible> rows) => Core.Collectibles.Origins.Facet(rows.Select(r => r.Id), origins.KindsOf, Ui.L.Language); // R-691
        var reserved = ItemPropertyReader.Reserved(data); // R-880, R-1113
        var (weapons, tools) = LoadWeapons(data, series, supplement.Retired);
        weapons = weapons with { Facets = [.. weapons.Facets, OriginOf(weapons.Rows)] };
        tools = tools with { Facets = [.. tools.Facets, OriginOf(tools.Rows)] };
        catalogs[CollectibleKind.Weapon] = Build(CollectibleKind.Weapon, weapons.Rows);
        catalogs[CollectibleKind.Tool] = Build(CollectibleKind.Tool, tools.Rows);
        var armours = LoadArmours(data, sets, series, supplement.Retired);
        armours = armours with { Facets = [.. armours.Facets, OriginOf(armours.Rows)] };
        catalogs[CollectibleKind.Armour] = Build(CollectibleKind.Armour, armours.Rows);
        var crafts = LoadCrafts(data, weapons.Rows.Select(r => r.Id).ToHashSet(), tools.Rows.Select(r => r.Id).ToHashSet());
        catalogs[CollectibleKind.Craft] = Build(CollectibleKind.Craft, crafts.Rows);
        var quests = LoadQuests(data, names);
        catalogs[CollectibleKind.Quest] = Build(CollectibleKind.Quest, quests.Rows);
        var logs = MonsterReader.Logs(data);
        catalogs[CollectibleKind.HuntingLog] = Build(CollectibleKind.HuntingLog, logs.Rows); // F149
        var standings = new Dictionary<CollectibleKind, StandingCatalog> { [CollectibleKind.Delivery] = StandingReader.Deliveries(data, c => origins.Currency(c, 16 /* the scrips */)), [CollectibleKind.Tribe] = StandingReader.Tribes(data) }; // F164, F165
        foreach (var (kind, tab) in standings)
        {
            catalogs[kind] = Build(kind, tab.Rows);
        }

        catalogs[CollectibleKind.Memento] = Build(CollectibleKind.Memento, Core.Collectibles.Mementos.Rows(data.GetExcelSheet<McGuffin>().Select(m => (m.RowId, Shown: m.UIData.RowId == 0 ? null : m.UIData.ValueNullable))
            .Select(m => (m.RowId, m.Shown?.Name.ExtractText(), m.Shown?.Icon ?? 0, (int)(m.Shown?.Order ?? 0))))); // F148

        // R-302: the item that unlocks each collectible.
        var emotesOfLink = data.GetExcelSheet<Emote>()
            .Where(e => e.UnlockLink != 0)
            .GroupBy(e => (uint)e.UnlockLink)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<uint>)[.. g.Select(e => e.RowId)]);
        var unlockRows = data.GetExcelSheet<Item>()
            .Where(i => i.ItemAction.RowId != 0)
            .Select(i => i.ItemAction.ValueNullable is { } action
                ? new ItemUnlockRow(i.RowId, action.Action.RowId, action.Data[0], i.AdditionalData.RowId)
                : null)
            .OfType<ItemUnlockRow>();
        var unlockItems = ItemUnlocks.Build(unlockRows, emotesOfLink, styleOfItem);

        // R-720: what no tab has.
        HashSet<uint> taken =
        [
            .. reserved, .. unlockItems.Values, .. weapons.Rows.Select(r => r.Id), .. tools.Rows.Select(r => r.Id), .. armours.Rows.Select(r => r.Id), .. fish.Items.Values,
            .. sets.Select(s => s.SetId), .. sets.SelectMany(s => s.Pieces).Select(p => p.ItemId),
        ];
        // R-1620: after what is taken, so that these items stay in their tab and in the wishlists.
        unlockItems = unlockItems.Concat(portraits.SelectMany(p => PortraitKits.Lines(p).Select(line => KeyValuePair.Create((CollectibleKind.PortraitFrame, line), p.Key)))).DistinctBy(u => u.Key).ToDictionary(u => u.Key, u => u.Value);
        var gone = GoneItems.Load(data, supplement.Retired);
        List<MiscRow> free =
        [
            .. data.GetExcelSheet<Item>().Where(i => !taken.Contains(i.RowId)).Select(i => i.ItemUICategory.ValueNullable is var type
                ? new MiscRow(i.RowId, i.Name.ExtractText(), i.Icon, i.ItemUICategory.RowId, type?.Name.ExtractText(), ((type?.OrderMajor ?? 0) * 1000) + (type?.OrderMinor ?? 0), (int)i.LevelItem.RowId, supplement.Retired.Contains(i.RowId)) { Gone = gone.Contains(i.RowId), Tab = TabOf(i) }
                : null).OfType<MiscRow>(),
        ];
        CollectibleKind? TabOf(Item item) // R-1221
        {
            const uint TreasureMaps = 18; // FilterGroup
            return item.FilterGroup == TreasureMaps ? CollectibleKind.TreasureMap
                : item.ItemAction.ValueNullable?.Action.RowId == PortraitKits.Action ? CollectibleKind.PortraitKit // R-1632
                : MiscItems.KindOf(item.ItemUICategory.RowId) is CollectibleKind.Misc or CollectibleKind.OtherMisc && supplement.Containers.ContainsKey(item.RowId) ? CollectibleKind.Coffer : null;
        }

        var misc = MiscItems.BuildAll(free, taken, origins.KindsOf, Ui.L.Language);
        fish = Fishing.WithOthers(fish, free.Where(i => i.Type == MiscItems.Seafood), origins.KindsOf, Ui.L.Language); // R-755
        catalogs[CollectibleKind.Fish] = Build(CollectibleKind.Fish, fish.Rows);
        foreach (var (kind, tab) in misc)
        {
            catalogs[kind] = Build(kind, tab.Rows);
        }

        var monsters = MonsterReader.Load(data, supplement, origins.Loot, [.. new[] { dungeons, variants, deeps, treasures, trials, raids, alliances }.SelectMany(c => c.Details.Values)]);
        catalogs[CollectibleKind.Monster] = Build(CollectibleKind.Monster, monsters.Rows);
        var npcs = NpcReader.Load(data, people.GetAwaiter().GetResult(), origins.Games.Values.Select(g => g.Npc).Where(n => n != 0).ToHashSet());
        catalogs[CollectibleKind.Npc] = Build(CollectibleKind.Npc, npcs.Rows);
        var jobs = JobReader.Load(data, LoadJobs(data).IdsOf, sets, npcs); // F166
        catalogs[CollectibleKind.Job] = Build(CollectibleKind.Job, jobs.Rows);
        var areas = AreaReader.Load(data); // F116
        foreach (var (kind, area) in areas)
        {
            catalogs[kind] = Build(kind, area.Rows);
        }

        var extra = new ExtraData(leves, dungeons, variants, deeps, treasures, trials, raids, alliances, weapons, tools, series, names, quests, armours, crafts, fates, origins, LoadPlaces(data, fates), misc, monsters, npcs, areas, voyages, events, currents, logs, standings, jobs, allDuties);

        return new CollectibleData(catalogs, hairRows, new SourceMetadata(frameSources), styleOfItem, achievementSources, achievementNames, titles, unlockItems, fish, vistas, extra);
    }

    /// <summary>R-473: levequests; <paramref name="names"/> receives the client names of their types.</summary>
    private static LeveCatalog LoadLeves(IDataManager data, Dictionary<string, string> names)
    {
        var english = data.GetExcelSheet<LeveAssignmentType>(Dalamud.Game.ClientLanguage.English);
        var rows = new List<LeveRow>();
        foreach (var leve in data.GetExcelSheet<Leve>())
        {
            var type = leve.LeveAssignmentType.ValueNullable;
            var key = english.TryGetRow(leve.LeveAssignmentType.RowId, out var e) ? e.Name.ExtractText().Trim() : null;
            if (type is { } t && !string.IsNullOrEmpty(key))
            {
                names.TryAdd(key, t.Name.ExtractText().Trim());
            }

            var territory = leve.LevelLevemete.ValueNullable?.Territory.ValueNullable;
            rows.Add(new LeveRow(
                leve.RowId,
                leve.Name.ExtractText(),
                (uint)Math.Max(0, type?.Icon ?? 0),
                leve.ClassJobLevel,
                leve.LeveAssignmentType.RowId,
                key,
                territory?.PlaceNameRegion.ValueNullable?.Name.ExtractText(),
                leve.PlaceNameStartZone.ValueNullable?.Name.ExtractText(),
                territory is { } place ? (int)place.ExVersion.RowId : null,
                leve.Description.ExtractText(),
                type?.Name.ExtractText().Trim()));
        }

        var companies = data.GetExcelSheet<GrandCompany>().ToDictionary(c => c.RowId, c => c.Name.ExtractText());
        return Core.Collectibles.Leves.Build(rows, companies, Ui.L.Language);
    }

    /// <summary>R-560 to R-563: every quest; <paramref name="names"/> receives the client names of the journal sections.</summary>
    private static QuestCatalog LoadQuests(IDataManager data, Dictionary<string, string> names)
    {
        const uint Blue = 8;
        var sections = data.GetExcelSheet<JournalSection>(Dalamud.Game.ClientLanguage.English);
        var (jobsOf, order, idsOf) = LoadJobs(data);
        var rows = new List<QuestRow>();
        var gates = new QuestGateReader(data);
        foreach (var quest in data.GetExcelSheet<Quest>())
        {
            var name = quest.Name.ExtractText();
            name = name[name.TakeWhile(c => char.IsWhiteSpace(c) || c is >= '\uE000' and < '\uF900').Count()..]; // the game's own icons before some names
            if (name.Length == 0)
            {
                continue;
            }

            var genre = quest.JournalGenre.RowId == 0 ? null : quest.JournalGenre.ValueNullable;
            var category = genre?.JournalCategory.ValueNullable;
            var listed = category is { RowId: not 0 };
            var key = listed && sections.TryGetRow(category!.Value.JournalSection.RowId, out var section) ? section.Name.ExtractText().Trim() : null;
            var sectionName = category?.JournalSection.ValueNullable?.Name.ExtractText().Trim();
            if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(sectionName))
            {
                names.TryAdd(key, sectionName);
            }

            var duties = quest.InstanceContent.Where(i => i.RowId != 0).ToList();
            var tribe = quest.BeastTribe.RowId == 0 ? null : quest.BeastTribe.ValueNullable?.Name.ExtractText().Trim();
            var rank = quest.BeastReputationRank.RowId == 0 ? null : quest.BeastReputationRank.ValueNullable?.Name.ExtractText().Trim();
            var reputation = string.IsNullOrEmpty(tribe) ? null : string.IsNullOrEmpty(rank) ? tribe : $"{tribe} ({rank})";
            var (previous, any) = gates.Previous(quest); // R-2510
            rows.Add(new QuestRow(quest.RowId, name, QuestIconReader.Of(quest), quest.SortKey, quest.ClassJobLevel[0], (int)quest.Expansion.RowId)
            {
                Previous = previous,
                AnyPrevious = any,
                Begun = quest.Unknown7 == 0 ? default : (quest.PreviousQuest[0].RowId, quest.Unknown7), // R-2515
                Gates = gates.Of(quest, reputation), // R-2511
                Locks = [.. quest.QuestLock.Select(p => p.RowId).Where(p => p != 0)],
                Section = category?.JournalSection.RowId ?? 0,
                SectionKey = key,
                SectionName = sectionName,
                Category = listed ? category!.Value.RowId : 0,
                CategoryName = category?.Name.ExtractText(),
                Genre = quest.JournalGenre.RowId,
                GenreName = genre?.Name.ExtractText(),
                Region = quest.IssuerLocation.ValueNullable?.Territory.ValueNullable?.PlaceNameRegion.ValueNullable?.Name.ExtractText(), // "???" is a region of the game
                Jobs = idsOf.GetValueOrDefault(quest.ClassJobCategory0.RowId) ?? [],
                JobNames = jobsOf.GetValueOrDefault(quest.ClassJobCategory0.RowId) ?? [],
                Company = quest.GrandCompany.RowId,
                CompanyName = quest.GrandCompany.ValueNullable?.Name.ExtractText(),
                Instances = [.. duties.Select(i => i.RowId)],
                InstanceNames = [.. duties.Select(i => i.ValueNullable?.ContentFinderCondition.ValueNullable?.Name.ExtractText().Trim()).OfType<string>().Where(n => n.Length > 0)],
                Reputation = reputation,
                Unlocks = quest.EventIconType.RowId == Blue, // R-583
                Repeatable = quest.IsRepeatable,
                Event = quest.Festival.RowId != 0,
                Retired = quest.IssuerLocation.RowId == 0, // R-1450
                LastDay = Services.EmbeddedSources.Events.LastDay(quest.Festival.RowId), // R-1161
            });
        }

        var expansions = data.GetExcelSheet<ExVersion>();
        var quests = Core.Collectibles.Quests.Build(rows, order, Ui.L.Language, e => expansions.GetRowOrDefault((uint)e)?.Name.ExtractText() ?? "?");
        foreach (var (source, label) in quests.SourceNames)
        {
            names.TryAdd(source, label); // R-592
        }

        return quests;
    }

    /// <summary>R-480: duties that are one instance.</summary>
    private static List<DutyRow> LoadDuties(IDataManager data)
    {
        const byte InstanceLink = 1;
        const uint TreasureType = 9;
        const uint DeepType = 21;
        const uint VariantType = 30;
        var categories = data.GetExcelSheet<ContentUICategory>(Dalamud.Game.ClientLanguage.English);
        var english = data.GetExcelSheet<ContentFinderCondition>(Dalamud.Game.ClientLanguage.English);
        var supported = data.GetExcelSheet<DawnContent>().Select(d => d.Content.RowId).ToHashSet(); // R-1400
        return
        [
            .. data.GetExcelSheet<ContentFinderCondition>()
                .Where(c => c.ContentLinkType == InstanceLink && c.ContentType.RowId is not (DeepType or VariantType) && Duties.KindOf(c.ContentType.RowId) is not null)
                .Select(c => new DutyRow(
                    c.RowId,
                    c.Content.RowId,
                    c.Name.ExtractText(),
                    c.ContentType.ValueNullable?.Icon ?? 0,
                    c.ContentType.RowId == TreasureType ? c.ClassJobLevelSync : c.ClassJobLevelRequired, // R-1062
                    c.ContentType.RowId,
                    categories.TryGetRow(c.ContentUICategory.RowId, out var category) ? category.Name.ExtractText() : null,
                    c.SortKey,
                    c.ContentType.RowId == TreasureType ? Duties.TreasureExpansion(c.ClassJobLevelSync)
                        : c.TerritoryType.ValueNullable is { } territory ? (int)territory.ExVersion.RowId : null,
                    english.TryGetRow(c.RowId, out var named) ? named.Name.ExtractText() : null) 
                {
                    Support = supported.Contains(c.RowId),
                    Image = c.ContentType.RowId == TreasureType && c.Image == 0 ? ZonePicture.Of(c.TerritoryType.ValueNullable?.LoadingImage.ValueNullable?.FileName.ExtractText()) /* R-2213 */ : c.Image,
                }),
            .. LoadVariantDungeons(data),
            .. LoadDeepDungeons(data),
            .. LoadBozjaRaids(data),
        ];
    }

    /// <summary>R-611.</summary>
    private static List<DutyRow> WithUnlockQuests(IDataManager data, List<DutyRow> duties)
    {
        const uint Delubrum = 30;
        const uint DelubrumQuest = 69562; // an instance of another sheet, which no column names
        var rewards = new Dictionary<uint, uint>();
        var hints = new Dictionary<uint, List<DutyHint>>();
        foreach (var quest in data.GetExcelSheet<Quest>().Where(q => q.JournalGenre.RowId != 0)) // not the former versions, out of the journal
        {
            if (quest.InstanceContentUnlock.RowId != 0)
            {
                rewards.TryAdd(quest.InstanceContentUnlock.RowId, quest.RowId);
            }

            var instances = new List<uint>();
            var announces = false;
            foreach (var param in quest.QuestParams)
            {
                var name = param.ScriptInstruction.ExtractText();
                if (name.StartsWith("INSTANCEDUNGEON", StringComparison.Ordinal))
                {
                    instances.Add(param.ScriptArg);
                }

                announces |= name.StartsWith("UNLOCK_ADD_NEW", StringComparison.Ordinal) || name.StartsWith("UNLOCK_IMAGE_DUNGEON", StringComparison.Ordinal)
                             || name.StartsWith("UNLOCK_IMAGE_RAID", StringComparison.Ordinal) || name.StartsWith("UNLOCK_DUNGEON", StringComparison.Ordinal);
            }

            foreach (var instance in instances.Distinct())
            {
                if (!hints.TryGetValue(instance, out var list))
                {
                    hints[instance] = list = [];
                }

                list.Add(new DutyHint(quest.RowId, quest.ClassJobLevel[0], announces));
            }
        }

        var conditions = data.GetExcelSheet<ContentFinderCondition>();
        return [.. Duties.WithPriorQuests([.. duties.Select(d =>
        {
            if (d.Public)
            {
                return d with { UnlockedBy = d.Quest != 0 ? d.Quest : d.Instance == Delubrum ? DelubrumQuest : 0 };
            }

            var condition = conditions.GetRowOrDefault(d.Id);
            return d with
            {
                UnlockedBy = Duties.UnlockQuest(
                    [
                        d.Quest,
                        condition?.UnlockCriteria.Is<Quest>() == true ? condition.Value.UnlockCriteria.RowId : 0,
                        condition?.UnlockCriteria2.Is<Quest>() == true ? condition.Value.UnlockCriteria2.RowId : 0,
                        rewards.GetValueOrDefault(d.Instance),
                    ],
                    hints.GetValueOrDefault(d.Instance) ?? []),
            };
        })])]; // R-613
    }

    private static DutyRow DutyOf(ContentFinderCondition c, string name) => new(
        c.RowId, c.Content.RowId, name, c.ContentType.ValueNullable?.Icon ?? 0, c.ClassJobLevelRequired, c.ContentType.RowId, null, c.SortKey,
        c.TerritoryType.ValueNullable is { } territory ? (int)territory.ExVersion.RowId : null) { Image = c.Image };

    /// <summary>R-570, R-573: the notebook of a series goes with its first dungeon.</summary>
    private static IEnumerable<DutyRow> LoadVariantDungeons(IDataManager data)
    {
        const byte Normal = 1;
        var notebooks = data.GetExcelSheet<VVDNotebookSeries>();
        foreach (var series in data.GetExcelSheet<VVDData>().Where(d => d.ContentFinderCondition.RowId != 0 && d.ContentFinderCondition.IsValid).GroupBy(d => d.Series))
        {
            var versions = series.OrderBy(d => d.ContentFinderCondition.Value.SortKey).ToList();
            var main = versions.FindIndex(d => d.Sequence == Normal);
            if (main < 0)
            {
                continue;
            }

            var duty = versions[main].ContentFinderCondition.Value;
            versions.RemoveAt(main);
            yield return DutyOf(duty, Duties.PlainName(duty.Name.ExtractText())) with
            {
                Contents = [duty.RowId, .. versions.Select(v => v.ContentFinderCondition.RowId)], // R-683
                Versions = [.. versions.Select(v => v.ContentFinderCondition.Value).Select(v => new DutyRoute(v.Content.RowId, Duties.PlainName(v.Name.ExtractText())))],
                Routes = notebooks.TryGetRow(series.Key, out var notebook)
                    ? [.. notebook.Contents.Where(c => c.RowId != 0 && c.IsValid).Select(c => new DutyRoute(c.RowId, c.Value.Name.ExtractText()) { Icon = (uint)Math.Max(0, c.Value.Icon) })]
                    : [],
            };
        }
    }

    /// <summary>R-570, R-572, R-574: one line per deep dungeon, from its first floors.</summary>
    private static IEnumerable<DutyRow> LoadDeepDungeons(IDataManager data)
    {
        const uint DeepType = 21;
        var local = data.GetExcelSheet<DeepDungeon>();
        var english = data.GetExcelSheet<ContentFinderCondition>(Dalamud.Game.ClientLanguage.English);
        var floors = data.GetExcelSheet<Achievement>(Dalamud.Game.ClientLanguage.English)
            .Select(a => (a.RowId, Floor: Duties.FloorOf(a.Description.ExtractText())))
            .Where(a => a.Floor is not null)
            .ToLookup(a => a.Floor!.Value.Dungeon, a => new DutyFloor(a.Floor!.Value.Floor, a.RowId), StringComparer.OrdinalIgnoreCase);
        var parts = data.GetExcelSheet<ContentFinderCondition>().Where(c => c.ContentType.RowId == DeepType).ToList();
        foreach (var dungeon in data.GetExcelSheet<DeepDungeon>(Dalamud.Game.ClientLanguage.English))
        {
            var name = dungeon.Name.ExtractText();
            if (name.Length == 0)
            {
                continue;
            }

            var first = parts.Where(c => english.TryGetRow(c.RowId, out var named) && named.Name.ExtractText().StartsWith(name, StringComparison.OrdinalIgnoreCase)).OrderBy(c => c.RowId).ToList();
            var proofs = floors[name.StartsWith("the ", StringComparison.OrdinalIgnoreCase) ? name[4..] : name].ToList();
            if (first.Count == 0 || proofs.Count == 0)
            {
                continue;
            }

            yield return DutyOf(first[0], local.GetRow(dungeon.RowId).Name.ExtractText()) with
            {
                Floors = proofs,
                Contents = [.. first.Select(c => c.RowId)], // R-683
                Quest = first[0].UnlockCriteria.Is<Quest>() ? first[0].UnlockCriteria.RowId : 0,
            };
        }
    }

    /// <summary>R-570, R-571: Delubrum Reginae is a content of its own; Castrum Lacus Litore and the Dalriada are events of their zone.</summary>
    private static IEnumerable<DutyRow> LoadBozjaRaids(IDataManager data)
    {
        const uint EventBase = 2_000_000; // apart from the ContentFinderCondition rows
        const uint Delubrum = 30;
        const uint DelubrumSavage = 31;
        var contents = data.GetExcelSheet<PublicContent>();
        var events = data.GetExcelSheet<DynamicEvent>();
        var quests = data.GetExcelSheet<Quest>();
        (uint Content, uint Event, uint Quest)[] raids = [(27, 16, 69487), (Delubrum, 0, 0), (DelubrumSavage, 0, 0), (33, 32, 69624)];
        for (var i = 0; i < raids.Length; i++)
        {
            var (content, happening, proof) = raids[i];
            if (contents.GetRowOrDefault(content)?.ContentFinderCondition.ValueNullable is not { } zone)
            {
                continue;
            }

            var name = zone.Name.ExtractText();
            yield return happening == 0
                ? DutyOf(zone, name) with { Public = true, Instance = content, SortKey = i }
                : DutyOf(zone, events.GetRowOrDefault(happening)?.Name.ExtractText() ?? string.Empty) with
                {
                    Id = EventBase + happening, Public = true, Instance = content, SortKey = i, Place = name, ProofQuest = proof,
                    Quest = quests.GetRowOrDefault(proof)?.PreviousQuest[0].RowId ?? 0, // R-572
                };
        }
    }

    /// <summary>
    /// ClassJobCategory row → job names (R-510), from its English abbreviations, or its own name when it lists none
    /// ("all classes", R-535); and the jobs in display order.
    /// </summary>
    private static (Dictionary<uint, IReadOnlyList<string>> JobsOf, List<string> Order, Dictionary<uint, IReadOnlyList<uint>> IdsOf) LoadJobs(IDataManager data)
    {
        var jobs = data.GetExcelSheet<ClassJob>();
        var idOf = new Dictionary<string, uint>(StringComparer.Ordinal);
        foreach (var job in data.GetExcelSheet<ClassJob>(Dalamud.Game.ClientLanguage.English))
        {
            idOf.TryAdd(job.Abbreviation.ExtractText(), job.RowId);
        }

        string NameOf(uint id) => jobs.GetRow(id).Name.ExtractText() is { Length: > 0 } name ? char.ToUpper(name[0], System.Globalization.CultureInfo.CurrentCulture) + name[1..] : string.Empty;
        var local = data.GetExcelSheet<ClassJobCategory>();
        var jobsOf = new Dictionary<uint, IReadOnlyList<string>>();
        var idsOf = new Dictionary<uint, IReadOnlyList<uint>>();

        // "Disciples of War or Magic": the jobs whose own category ("Disciple of War") ends with one of these words.
        var disciplines = data.GetExcelSheet<ClassJob>(Dalamud.Game.ClientLanguage.English)
            .Select(j => (Id: j.RowId, Word: j.ClassJobCategory.ValueNullable?.Name.ExtractText().Split(' ')[^1] ?? string.Empty))
            .Where(j => j.Word.Length > 0)
            .ToList();
        foreach (var category in data.GetExcelSheet<ClassJobCategory>(Dalamud.Game.ClientLanguage.English))
        {
            var ids = category.Name.ExtractText().Split([' ', ','], StringSplitOptions.RemoveEmptyEntries) /* "BSM, ARM, GSM" */.Where(idOf.ContainsKey).Select(a => idOf[a]).ToList();
            var bases = ids.Select(id => (Id: id, Parent: jobs.GetRow(id).ClassJobParent.RowId)).Where(j => j.Parent != j.Id).Select(j => j.Parent).ToHashSet();
            List<string> names = [.. ids.Where(id => !bases.Contains(id)).Select(NameOf).Where(n => n.Length > 0)];
            if (names.Count == 0 && local.TryGetRow(category.RowId, out var own) && own.Name.ExtractText().Trim() is { Length: > 0 } whole)
            {
                names.Add(whole);
            }

            jobsOf[category.RowId] = names;
            var words = category.Name.ExtractText().Split(' ');
            idsOf[category.RowId] = ids.Count > 0 ? ids : [.. disciplines.Where(d => words.Contains(d.Word)).Select(d => d.Id)];
        }

        return (jobsOf, [.. jobs.OrderBy(j => j.UIPriority).ThenBy(j => j.RowId).Select(j => NameOf(j.RowId))], idsOf);
    }

    /// <summary>R-535: job category of most pieces, highest level.</summary>
    private static (IReadOnlyList<Core.Overview.Facet> Facets, IReadOnlyDictionary<uint, string> Classes) LoadOutfitFacets(IDataManager data, IReadOnlyList<OutfitSet> sets)
    {
        var (jobsOf, order, _) = LoadJobs(data);
        var items = data.GetExcelSheet<Item>();
        var categories = data.GetExcelSheet<ClassJobCategory>();
        var classes = new Dictionary<uint, string>();
        var rows = new List<(uint, IReadOnlyList<string>, int)>();
        foreach (var set in sets)
        {
            var pieces = set.Pieces.Where(p => items.HasRow(p.ItemId)).Select(p => items.GetRow(p.ItemId)).ToList();
            var category = pieces.GroupBy(p => p.ClassJobCategory.RowId).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? 0;
            classes[set.SetId] = categories.GetRowOrDefault(category)?.Name.ExtractText() ?? string.Empty;
            rows.Add((set.SetId, jobsOf.GetValueOrDefault(category) ?? [], pieces.Select(p => (int)p.LevelEquip).DefaultIfEmpty().Max()));
        }

        return (Core.Overview.OutfitFacets.Build(rows, order), classes);
    }

    /// <summary>R-510: main hand and off hand items; jobs from the English abbreviations of ClassJobCategory.</summary>
    private static (RelicCatalog Weapons, RelicCatalog Tools) LoadWeapons(IDataManager data, IReadOnlyList<RelicSeries> series, IReadOnlySet<uint> retired)
    {
        var (jobsOf, order, _) = LoadJobs(data);
        var english = data.GetExcelSheet<Item>(Dalamud.Game.ClientLanguage.English);
        var rows = data.GetExcelSheet<Item>()
            .Where(i => i.EquipSlotCategory.ValueNullable is { } slot && slot.RowId != 0 && (slot.MainHand == 1 || slot.OffHand == 1))
            .Select(i => new WeaponRow(
                i.RowId,
                i.Name.ExtractText(),
                i.Icon,
                i.LevelEquip,
                (int)i.LevelItem.RowId,
                Core.Collectibles.Weapons.CategoryOf(i.ItemUICategory.RowId),
                jobsOf.GetValueOrDefault(i.ClassJobCategory.RowId) ?? [],
                retired.Contains(i.RowId) || (english.TryGetRow(i.RowId, out var e) && e.Name.ExtractText().StartsWith("Dated ", StringComparison.Ordinal))))
            .ToList();
        return (Core.Collectibles.Weapons.Build(series, rows, false, order, Ui.L.Language), Core.Collectibles.Weapons.Build(series, rows, true, order, Ui.L.Language));
    }

    /// <summary>R-650 to R-655: every recipe, its crafter being the class with the same rank after the eighth.</summary>
    private static CraftCatalog LoadCrafts(IDataManager data, HashSet<uint> weapons, HashSet<uint> tools)
    {
        const uint FirstCrafter = 8;
        var jobs = data.GetExcelSheet<ClassJob>();
        var cosmic = data.GetExcelSheet<WKSMissionRecipe>().SelectMany(m => m.Recipe).Select(r => r.RowId).ToHashSet();
        var weapon = Core.Localization.Loc.Get(Ui.L.Language, Core.Localization.Text.TabWeapons);
        var tool = Core.Localization.Loc.Get(Ui.L.Language, Core.Localization.Text.TabTools);
        var rows = new List<CraftRow>();
        foreach (var recipe in data.GetExcelSheet<Recipe>())
        {
            if (recipe.ItemResult.RowId == 0 || recipe.ItemResult.ValueNullable is not { } item)
            {
                continue;
            }

            var level = recipe.RecipeLevelTable.ValueNullable;
            var category = item.ItemUICategory.ValueNullable;
            var (type, order) = weapons.Contains(item.RowId) ? (weapon, 0)
                : tools.Contains(item.RowId) ? (tool, 1)
                : (category?.Name.ExtractText() ?? string.Empty, 2 + ((category?.OrderMajor ?? 0) * 256) + (category?.OrderMinor ?? 0));
            rows.Add(new CraftRow(
                recipe.RowId, item.RowId, item.Name.ExtractText(), item.Icon, recipe.CraftType.RowId,
                jobs.TryGetRow(recipe.CraftType.RowId + FirstCrafter, out var job) ? job.Name.ExtractText() : string.Empty,
                level?.ClassJobLevel ?? 0, level?.Stars ?? 0, recipe.PatchNumber)
            {
                ItemType = type,
                ItemTypeOrder = order,
                Book = recipe.SecretRecipeBook.RowId == 0 ? null : recipe.SecretRecipeBook.ValueNullable?.Name.ExtractText(),
                Cosmic = cosmic.Contains(recipe.RowId),
                Collectable = item.AlwaysCollectable,
            });
        }

        return Crafting.Build(rows, Ui.L.Language);
    }

    /// <summary>R-640: what is worn elsewhere than in the hands; a slot is worn when 1, hidden when -1.</summary>
    private static ArmourCatalog LoadArmours(IDataManager data, IReadOnlyList<OutfitSet> sets, IReadOnlyList<RelicSeries> series, IReadOnlySet<uint> retired)
    {
        static EquipSlot? SlotOf(EquipSlotCategory c)
            => c.Head == 1 ? EquipSlot.Head : c.Body == 1 ? EquipSlot.Body : c.Gloves == 1 ? EquipSlot.Hands : c.Legs == 1 ? EquipSlot.Legs : c.Feet == 1 ? EquipSlot.Feet
                : c.Ears == 1 ? EquipSlot.Earrings : c.Neck == 1 ? EquipSlot.Necklace : c.Wrists == 1 ? EquipSlot.Bracelets : c.FingerL == 1 || c.FingerR == 1 ? EquipSlot.Ring : null;

        var (jobsOf, order, _) = LoadJobs(data);
        var english = data.GetExcelSheet<Item>(Dalamud.Game.ClientLanguage.English);
        var rows = data.GetExcelSheet<Item>()
            .Select(i => i.EquipSlotCategory.ValueNullable is { RowId: not 0 } category && SlotOf(category) is { } slot
                ? new ArmourRow(i.RowId, i.Name.ExtractText(), i.Icon, i.LevelEquip, (int)i.LevelItem.RowId, slot, jobsOf.GetValueOrDefault(i.ClassJobCategory.RowId) ?? [],
                    retired.Contains(i.RowId) || (english.TryGetRow(i.RowId, out var e) && e.Name.ExtractText().StartsWith("Dated ", StringComparison.Ordinal)))
                : null)
            .OfType<ArmourRow>();
        return Core.Collectibles.Armours.Build(rows, sets, order, Ui.L.Language, series);
    }

    /// <summary>R-699.</summary>
    private static Dictionary<(CollectibleKind Kind, uint Id), QuestPlace> LoadPlaces(IDataManager data, FateCatalog fates)
    {
        var places = new Dictionary<(CollectibleKind Kind, uint Id), QuestPlace>();
        void Add(CollectibleKind kind, uint id, QuestPlace? place)
        {
            if (place is not null)
            {
                places[(kind, id)] = place;
            }
        }

        foreach (var fate in fates.Details.Values)
        {
            Add(CollectibleKind.Fate, fate.Id, fate.Place);
        }

        foreach (var fish in data.GetExcelSheet<FishParameter>().Where(f => f.IsInLog))
        {
            Add(CollectibleKind.Fish, fish.RowId, fish.FishingSpot.ValueNullable is { } spot ? MapPlaces.AtHole(spot.TerritoryType.ValueNullable, spot.X, spot.Z, spot.Radius) : null);
        }

        var notebooks = data.GetExcelSheet<SpearfishingNotebook>();
        foreach (var fish in data.GetExcelSheet<SpearfishingItem>().Where(s => s.IsVisible))
        {
            Add(CollectibleKind.Fish, fish.RowId, notebooks.TryGetRow(fish.TerritoryType.RowId, out var notebook) ? MapPlaces.AtHole(notebook.TerritoryType.ValueNullable, notebook.X, notebook.Y, notebook.Radius) : null); // R-462
        }

        var levels = data.GetExcelSheet<Level>();
        foreach (var vista in data.GetExcelSheet<Adventure>())
        {
            Add(CollectibleKind.Vista, vista.RowId, MapPlaces.AtLevel(levels.GetRowOrDefault(vista.Level.RowId)));
        }

        foreach (var leve in data.GetExcelSheet<Leve>())
        {
            Add(CollectibleKind.Leve, leve.RowId, MapPlaces.AtLevel(leve.LevelLevemete.ValueNullable)); // R-704
        }

        return places;
    }

    /// <summary>R-461 to R-463: rod fish of the log and visible spear fish, with their item, place, level and expansion.</summary>
    private static FishCatalog LoadFish(IDataManager data)
    {
        var items = data.GetExcelSheet<Item>();
        var notebooks = data.GetExcelSheet<SpearfishingNotebook>();
        FishRow? Row(uint id, uint itemId, string? place, uint level, int? expansion, string? region)
            => itemId != 0 && items.TryGetRow(itemId, out var item)
                ? new FishRow(id, itemId, item.Name.ExtractText(), item.Icon, place, (int)level, expansion, region)
                : null;

        var rod = data.GetExcelSheet<FishParameter>()
            .Where(f => f.IsInLog && f.Item.Is<Item>())
            .Select(f =>
            {
                var spot = f.FishingSpot.ValueNullable;
                var expansion = spot?.TerritoryType.ValueNullable is { } territory ? (int?)territory.ExVersion.RowId : null;
                return Row(f.RowId, f.Item.RowId, spot?.PlaceName.ValueNullable?.Name.ExtractText(), f.GatheringItemLevel.ValueNullable?.GatheringItemLevel ?? 0, expansion,
                    spot?.TerritoryType.ValueNullable?.PlaceNameRegion.ValueNullable?.Name.ExtractText());
            })
            .OfType<FishRow>();
        var spear = data.GetExcelSheet<SpearfishingItem>()
            .Where(s => s.IsVisible)
            .Select(s =>
            {
                // R-462: this column points to the spearfishing notebook, not to a territory.
                var notebook = notebooks.TryGetRow(s.TerritoryType.RowId, out var n) ? n : (SpearfishingNotebook?)null;
                var expansion = notebook?.TerritoryType.ValueNullable is { } territory ? (int?)territory.ExVersion.RowId : null;
                return Row(s.RowId, s.Item.RowId, notebook?.PlaceName.ValueNullable?.Name.ExtractText(), s.GatheringItemLevel.ValueNullable?.GatheringItemLevel ?? 0, expansion,
                    notebook?.TerritoryType.ValueNullable?.PlaceNameRegion.ValueNullable?.Name.ExtractText());
            })
            .OfType<FishRow>();
        return Fishing.Build(rod.ToList(), spear.ToList(), Ui.L.Language);
    }

    /// <summary>R-465: vistas in sheet order, with region, place, emote, time window and expansion of their zone.</summary>
    private static VistaCatalog LoadVistas(IDataManager data)
    {
        var levels = data.GetExcelSheet<Level>();
        var growth = data.GetExcelSheet<ParamGrow>();
        var rows = data.GetExcelSheet<Adventure>().Select(a =>
        {
            var territory = levels.TryGetRow(a.Level.RowId, out var level) ? level.Territory.ValueNullable : null;
            var weathers = Services.EmbeddedSources.VistaWeathers.GetValueOrDefault(a.RowId) ?? []; // R-2130
            return new VistaRow(
                a.RowId,
                a.Name.ExtractText(),
                (uint)Math.Max(0, a.IconList),
                a.PlaceName.ValueNullable?.Name.ExtractText(),
                territory?.PlaceNameRegion.ValueNullable?.Name.ExtractText(),
                a.Emote.ValueNullable?.Name.ExtractText(),
                a.MinTime,
                a.MaxTime,
                territory is { } t ? (int)t.ExVersion.RowId : null)
            {
                Picture = ZonePicture.Of(territory?.LoadingImage.ValueNullable?.FileName.ExtractText()), // R-1880
                Weathers = weathers,
                Weather = weathers.Count == 0 ? null : string.Join(", ", weathers.Select(w => data.GetExcelSheet<Weather>().GetRowOrDefault(w)?.Name.ExtractText()).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct()),
                Sky = weathers.Count > 0 && territory is { } place ? WeatherReader.Of(data, place.RowId) : [],
                SkyZone = territory?.RowId ?? 0,
                Experience = a.MinLevel > 0 && growth.GetRowOrDefault((uint)a.MinLevel) is { } at ? Core.Collectibles.Vistas.Experience(a.MinLevel, at.ScaledQuestXP, at.QuestExpModifier) : 0,
            };
        });
        return Core.Collectibles.Vistas.Build(rows.ToList(), Ui.L.Language);
    }

    /// <summary>R-1161: that of the quest an achievement asks for.</summary>
    private static DateOnly? EventEnd(IDataManager data, Achievement achievement)
        => achievement.Type is 6 or 9 && data.GetExcelSheet<Quest>().GetRowOrDefault(achievement.Key.RowId) is { } quest ? Services.EmbeddedSources.Events.LastDay(quest.Festival.RowId) : null;

    /// <summary>F26: achievements; filter categories from the English names (R-251), labels in the client language.</summary>
    private static (List<RawCollectible> Rows, SourceMetadata Sources, Dictionary<string, string> Names, List<TitleReward> Rewards) LoadAchievements(IDataManager data)
    {
        var englishKinds = data.GetExcelSheet<AchievementKind>(Dalamud.Game.ClientLanguage.English);
        var englishCategories = data.GetExcelSheet<AchievementCategory>(Dalamud.Game.ClientLanguage.English);
        var rows = new List<RawCollectible>();
        var sources = new Dictionary<uint, IReadOnlyList<SetSource>>();
        var names = new Dictionary<string, string>(SourceCategories.Comparer);
        var rewards = new List<TitleReward>();
        foreach (var achievement in data.GetExcelSheet<Achievement>())
        {
            if (achievement.AchievementCategory.ValueNullable is not { } category || category.RowId == 0
                || category.AchievementKind.ValueNullable is not { } kind || kind.RowId == 0)
            {
                continue;
            }

            var kindEnglish = englishKinds.TryGetRow(kind.RowId, out var k) ? k.Name.ExtractText() : null;
            var categoryEnglish = englishCategories.TryGetRow(category.RowId, out var c) ? c.Name.ExtractText() : null;
            var filter = Core.Collectibles.AchievementSources.Category(kindEnglish, categoryEnglish);
            var label = category.Name.ExtractText().Trim();
            var source = new SetSource(filter, label) { LastDay = filter == SourceCategories.Event ? EventEnd(data, achievement) : null };
            if (filter != SourceCategories.Event)
            {
                names.TryAdd(filter, kind.Name.ExtractText().Trim());
            }

            sources[achievement.RowId] = [source with { Facts = new SourceFacts { Condition = achievement.Description.ExtractText().Trim() } }]; // R-1213
            if (achievement.Title.RowId != 0)
            {
                rewards.Add(new TitleReward(achievement.Title.RowId, achievement.RowId, achievement.Name.ExtractText(), achievement.Icon, source)); // R-291
            }

            rows.Add(new RawCollectible(
                achievement.RowId,
                achievement.Name.ExtractText(),
                achievement.Icon,
                Core.Collectibles.AchievementSources.Order(kind.Order, category.Order, Math.Min((int)achievement.Order, 9999)),
                achievement.Points,
                null,
                achievement.Description.ExtractText()));
        }

        return (rows, new SourceMetadata(sources), names, rewards);
    }

    private const uint FacewearUnlockAction = 37312;

    /// <summary>
    /// R-173: XBMPet is read raw because Dalamud's sheet definition no longer matches the game data:
    /// column 0 = Pet row (name), column 4 = icon. Returns nothing if the layout is not the expected one.
    /// </summary>
    private static IEnumerable<RawCollectible> LoadBeasts(IDataManager data)
    {
        var sheet = data.GetExcelSheet<Lumina.Excel.RawRow>(name: "XBMPet");
        var columns = sheet.Columns;
        if (columns.Count < 5
            || columns[0].Type != Lumina.Data.Structs.Excel.ExcelColumnDataType.Int32
            || columns[4].Type != Lumina.Data.Structs.Excel.ExcelColumnDataType.UInt32)
        {
            return [];
        }

        var pets = data.GetExcelSheet<Pet>();
        return sheet.Select(row =>
        {
            var pet = row.ReadInt32Column(0);
            var name = pet > 0 && pets.TryGetRow((uint)pet, out var p) ? p.Name.ExtractText() : null;
            return new RawCollectible(row.RowId, name, row.ReadUInt32Column(4), (int)row.RowId);
        }).ToList();
    }

    /// <summary>R-143 and F16: orchestrion rolls, with the faded copies that can be crafted into them.</summary>
    private static IEnumerable<RawCollectible> LoadOrchestrion(IDataManager data)
    {
        const uint OrchestrionRollAction = 25183;
        var items = data.GetExcelSheet<Item>();
        var rollOf = new Dictionary<uint, uint>();
        var icons = new Dictionary<uint, uint>();
        foreach (var item in items)
        {
            if (item.ItemAction.ValueNullable?.Action.RowId == OrchestrionRollAction && item.AdditionalData.RowId != 0)
            {
                rollOf.TryAdd(item.RowId, item.AdditionalData.RowId);
                icons.TryAdd(item.AdditionalData.RowId, item.Icon);
            }
        }

        var rollCategory = rollOf.Keys.Select(id => items.GetRow(id).ItemUICategory.RowId).FirstOrDefault();
        var recipes = data.GetExcelSheet<Recipe>()
            .Select(r => new CraftRecipe(r.ItemResult.RowId, [.. r.Ingredient.Select(i => i.RowId).Where(id => id != 0)]))
            .ToList();
        var faded = CraftRecipes.FindPrecursors(
            recipes, rollOf, id => items.TryGetRow(id, out var item) && item.ItemUICategory.RowId == rollCategory); // R-155
        var precursors = CraftRecipes.PrecursorRecipes(recipes, rollOf, faded);
        var order = data.GetExcelSheet<OrchestrionUiparam>();
        return data.GetExcelSheet<Orchestrion>().Select(o => new RawCollectible(
            o.RowId, o.Name.ExtractText(), icons.GetValueOrDefault(o.RowId), order.TryGetRow(o.RowId, out var ui) ? ui.Order : int.MaxValue, 0, precursors.GetValueOrDefault(o.RowId)));
    }
}

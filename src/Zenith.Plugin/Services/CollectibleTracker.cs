using Zenith.Core.Collectibles;
using Zenith.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Services;

/// <summary>
/// Polls which collectibles (minions, mounts, cards, emotes, hairstyles, orchestrion rolls, portrait frames) are unlocked, through Dalamud's read-only <see cref="IUnlockState"/>
/// (spec R-133, no game memory access). Runs on the framework thread.
/// </summary>
internal sealed class CollectibleTracker : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    private readonly IFramework framework;
    private readonly IPlayerState player;
    private readonly IUnlockState unlocks;
    private readonly IDataManager data;
    private readonly GameDataCatalog catalog;
    private readonly CharacterFile file;
    private readonly OwnershipTracker holdings;
    private readonly SideLevelTracker sideLevels;
    private (int Holdings, ulong Character, int Achievements)? weaponsRead;
    private DateTime nextPoll = DateTime.MinValue;
    private ulong character;
    private UnlockCache? cache;
    private (ulong Character, Task<UnlockCache?> Read)? loading; // R-2383
    private HashSet<uint> questsAvailable = []; // R-562, never cached
    private QuestProgress? questProgress;
    private string questLevels = string.Empty;
    private IReadOnlyList<Core.Collectibles.QuestRow>? questsWithDuties;
    private HashSet<uint>? routes; // R-573
    private HashSet<uint> versions = []; // R-570

    public CollectibleTracker(
        IFramework framework, IPlayerState player, IUnlockState unlocks, IDataManager data, GameDataCatalog catalog, IPluginLog log, DirectoryInfo directory,
        OwnershipTracker holdings, SideLevelTracker sideLevels)
    {
        this.sideLevels = sideLevels;
        this.holdings = holdings;
        file = new CharacterFile(log, directory, "unlocks", "unlocked collectibles");
        this.framework = framework;
        this.player = player;
        this.unlocks = unlocks;
        this.data = data;
        this.catalog = catalog;
        framework.Update += OnUpdate;
    }

    /// <summary>Incremented whenever an unlock state changes.</summary>
    public int Version { get; private set; }

    /// <summary>R-252: whether the game has loaded the completed achievements this session.</summary>
    public bool AchievementListLoaded { get; private set; }

    /// <summary>R-293: whether the game has loaded the obtained titles this session.</summary>
    public bool TitleListLoaded { get; private set; }

    /// <summary>R-374: whether a portrait frame was ever read (the game gives them only in the portrait editor); null without character.</summary>
    public bool? FramesRead => cache is { } c ? c.For(CollectibleKind.PortraitFrame).Any(id => id < PortraitKits.FirstBackground) : null;

    /// <summary>Unlock test for one kind, or null when no character is loaded (spec R-121). Includes cached unlocks (R-161).</summary>
    public Func<uint, bool>? UnlockTest(CollectibleKind kind)
        => cache?.For(kind) is not { } set ? null
            : kind == CollectibleKind.Quest ? id => catalog.Quests.Done(id, set.Contains) // R-580
            : set.Contains;

    /// <summary>R-582; true without character.</summary>
    public bool QuestPossible(uint id) => cache?.For(CollectibleKind.Quest) is not { } done || catalog.Quests.Possible(id, done.Contains);

    /// <summary>R-1451.</summary>
    public bool QuestGone(uint id) => catalog.Quests.Gone(id, DateOnly.FromDateTime(DateTime.UtcNow));

    /// <summary>R-621: the character against the conditions of the quests; null without character.</summary>
    public QuestProgress? QuestProgress => cache is null ? null : questProgress;

    /// <summary>R-1122: classes and jobs with a level; another object when they change, null while unknown.</summary>
    public IReadOnlySet<uint>? UnlockedJobs { get; private set; }

    private Dictionary<uint, uint>? aetherytes; // R-930: the zone of each
    private HashSet<uint> attuned = [];

    /// <summary>R-930: by zone, whether one of its aetherytes is attuned; a zone without aetheryte is not there.</summary>
    public IReadOnlyDictionary<uint, bool> VisitedZones { get; private set; } = new Dictionary<uint, bool>();

    private void UpdateZones()
    {
        aetherytes ??= data.GetExcelSheet<Aetheryte>().Where(a => a.RowId != 0 && a.IsAetheryte && a.Territory.RowId != 0).ToDictionary(a => a.RowId, a => a.Territory.RowId);
        var now = GameStateReader.ReadAetherytes(aetherytes.Keys) ?? [];
        if (VisitedZones.Count == 0 || !now.SetEquals(attuned))
        {
            attuned = now;
            VisitedZones = aetherytes.GroupBy(a => a.Value, a => a.Key).ToDictionary(z => z.Key, z => z.Any(now.Contains));
            Version++;
        }
    }

    /// <summary>R-564.</summary>
    public bool QuestCounted(uint id) => catalog.Quests.Counted(id, cache?.For(CollectibleKind.Quest) is { } done ? done.Contains : null, player.IsLoaded ? player.GrandCompany.RowId : 0);

    /// <summary>R-483: unlocked contents, done or not; null without character.</summary>
    public Func<uint, bool>? AvailableTest(CollectibleKind kind)
        => kind == CollectibleKind.Quest ? cache is null ? null : questsAvailable.Contains
            : cache?.AvailableFor(kind) is { } set ? set.Contains : null;

    public void Dispose() => framework.Update -= OnUpdate;

    private void OnUpdate(IFramework _)
    {
        var now = DateTime.UtcNow;
        if (now < nextPoll)
        {
            return;
        }

        nextPoll = now + PollInterval;
        if (!player.IsLoaded || player.ContentId == 0)
        {
            if (cache is not null)
            {
                cache = null;
                character = 0;
                Version++;
            }

            return;
        }

        if (cache is null || character != player.ContentId)
        {
            var current = player.ContentId;
            if (cache is not null)
            {
                cache = null; // that of another character
                Version++;
            }

            if (loading is not { } asked || asked.Character != current)
            {
                loading = asked = (current, Task.Run(() => file.Load(current, UnlockCache.TryParse)));
            }

            if (!asked.Read.IsCompleted)
            {
                nextPoll = DateTime.MinValue; // R-2383: at the next update
                return;
            }

            loading = null;
            character = current;
            cache = asked.Read.GetAwaiter().GetResult() ?? UnlockCache.Empty;
            questsAvailable = [];
            questProgress = null;
            UnlockedJobs = null;
            vistaPart = null;
            standings.Clear();
            JobLevels = null;
            Version++;
        }

        var weapons = ReadWeapons(cache.For(CollectibleKind.Achievement)); // R-502, R-510
        var live = new Dictionary<CollectibleKind, IReadOnlySet<uint>>
        {
            [CollectibleKind.Minion] = Read(CollectibleKind.Minion, data.GetExcelSheet<Companion>(), unlocks.IsCompanionUnlocked),
            [CollectibleKind.Mount] = Read(CollectibleKind.Mount, data.GetExcelSheet<Mount>(), unlocks.IsMountUnlocked),
            [CollectibleKind.TripleTriadCard] = Read(CollectibleKind.TripleTriadCard, data.GetExcelSheet<TripleTriadCard>(), unlocks.IsTripleTriadCardUnlocked),
            [CollectibleKind.Emote] = Read(CollectibleKind.Emote, data.GetExcelSheet<Emote>(), e => GameDataCatalog.IsBase(e) || unlocks.IsEmoteUnlocked(e)), // R-1358
            [CollectibleKind.Orchestrion] = Read(CollectibleKind.Orchestrion, data.GetExcelSheet<Orchestrion>(), unlocks.IsOrchestrionUnlocked),
            // Only readable while the portrait editor is open: the cache keeps them afterwards (F17).
            [CollectibleKind.PortraitFrame] = Read(CollectibleKind.PortraitFrame, data.GetExcelSheet<BannerFrame>(), unlocks.IsBannerFrameUnlocked).Concat(ReadPortraits()).ToHashSet(),
            [CollectibleKind.Hairstyle] = ReadHairstyles(),
            [CollectibleKind.FashionAccessory] = Read(CollectibleKind.FashionAccessory, data.GetExcelSheet<Ornament>(), unlocks.IsOrnamentUnlocked),
            [CollectibleKind.Facewear] = Read(CollectibleKind.Facewear, data.GetExcelSheet<GlassesStyle>(), unlocks.IsGlassesStyleUnlocked),
            [CollectibleKind.BlueMagic] = Read(CollectibleKind.BlueMagic, data.GetExcelSheet<AozAction>(), unlocks.IsAozActionUnlocked),
            [CollectibleKind.Beast] = ReadBeasts(),
            [CollectibleKind.Achievement] = ReadAchievements(),
            [CollectibleKind.Title] = ReadTitles(),
            [CollectibleKind.Fish] = ReadFish(), // F43, R-464
            [CollectibleKind.Vista] = Read(CollectibleKind.Vista, data.GetExcelSheet<Adventure>(), unlocks.IsAdventureComplete), // R-466
            [CollectibleKind.HuntingLog] = ReadLogs(), // R-1416
            [CollectibleKind.AetherCurrent] = AetherCurrents.Obtained(catalog.Currents, ReadCurrent), // R-1407
            [CollectibleKind.Barding] = Read(CollectibleKind.Barding, data.GetExcelSheet<BuddyEquip>(), unlocks.IsBuddyEquipUnlocked), // R-472
            [CollectibleKind.Leve] = Read(CollectibleKind.Leve, data.GetExcelSheet<Leve>(), unlocks.IsLeveCompleted), // R-473
            [CollectibleKind.Dungeon] = ReadCompleted(catalog.Dungeons, cache.For(CollectibleKind.Quest)), // R-482
            [CollectibleKind.VariantDungeon] = ReadCompleted(catalog.VariantDungeons, cache.For(CollectibleKind.Quest)), // F188
            [CollectibleKind.DeepDungeon] = ReadCompleted(catalog.DeepDungeons, cache.For(CollectibleKind.Quest)),
            [CollectibleKind.TreasureDungeon] = ReadCompleted(catalog.TreasureDungeons, cache.For(CollectibleKind.Quest)), // F232
            [CollectibleKind.Trial] = ReadCompleted(catalog.Trials, cache.For(CollectibleKind.Quest)), // R-540
            [CollectibleKind.Raid] = ReadCompleted(catalog.Raids, cache.For(CollectibleKind.Quest)),
            [CollectibleKind.AllianceRaid] = ReadCompleted(catalog.AllianceRaids, cache.For(CollectibleKind.Quest)), // F184
            [CollectibleKind.Weapon] = Among(CollectibleKind.Weapon, weapons),
            [CollectibleKind.Tool] = Among(CollectibleKind.Tool, weapons),
            [CollectibleKind.Armour] = Among(CollectibleKind.Armour, weapons), // R-642
            [CollectibleKind.Craft] = ReadCrafts(cache.For(CollectibleKind.Craft), catalog.Crafts.Items.Keys.Where(Crafting.IsTracked)), // R-651
            [CollectibleKind.Quest] = ReadQuests(cache.For(CollectibleKind.Quest)), // R-560
        };
        var available = new Dictionary<CollectibleKind, IReadOnlySet<uint>>
        {
            [CollectibleKind.Dungeon] = ReadUnlocked(catalog.Dungeons),
            [CollectibleKind.VariantDungeon] = ReadUnlocked(catalog.VariantDungeons),
            [CollectibleKind.DeepDungeon] = ReadUnlocked(catalog.DeepDungeons),
            [CollectibleKind.TreasureDungeon] = ReadUnlocked(catalog.TreasureDungeons),
            [CollectibleKind.Trial] = ReadUnlocked(catalog.Trials),
            [CollectibleKind.Raid] = ReadUnlocked(catalog.Raids),
            [CollectibleKind.AllianceRaid] = ReadUnlocked(catalog.AllianceRaids),
        };

        CollectibleKind[] duties = [.. catalog.DutyTabs.Select(t => t.Kind)]; // R-1571
        live[CollectibleKind.Instance] = duties.SelectMany(k => live[k].Concat(cache.For(k))).ToHashSet();
        available[CollectibleKind.Instance] = duties.SelectMany(k => available[k].Concat(cache.AvailableFor(k) ?? available[k])).ToHashSet();
        foreach (var (kind, states) in ReadStandings()) // R-1542
        {
            (live[kind], available[kind]) = states;
        }

        if (ReadJobs() is { } levels)
        {
            (live[CollectibleKind.Job], available[CollectibleKind.Job]) = levels;
        }

        var merged = cache.Merge(live, available); // R-160, R-483
        if (!merged.SameContent(cache))
        {
            cache = merged;
            Version++;
            file.Save(character, merged.Serialize());
        }

        UpdateAvailableQuests(cache.For(CollectibleKind.Quest));
        UpdateRoutes();
        UpdateZones();
        if (GameStateReader.ReadVistaPart() is >= 0 and var part && part != vistaPart)
        {
            vistaPart = part;
            Version++;
        }
    }

    private int? vistaPart; // R-2490, never cached

    /// <summary>R-2490: what opens a vista, null for one that waits for no other.</summary>
    public VistaGate? GateOf(uint vista) => catalog.Vistas.GateOf(vista, cache is null ? null : vistaPart, UnlockTest(CollectibleKind.Vista));

    /// <summary>R-1624: the portraits without frame, by the item that gives them.</summary>
    private IEnumerable<uint> ReadPortraits()
    {
        var items = data.GetExcelSheet<Item>();
        return catalog.UnlockItems.Where(u => u.Key is { Kind: CollectibleKind.PortraitFrame, Id: >= PortraitKits.FirstBackground } && items.TryGetRow(u.Value, out var item) && unlocks.IsItemUnlocked(item)).Select(u => u.Key.Id);
    }

    /// <summary>R-651: a recipe once made stays so, only the others are read again.</summary>
    private static HashSet<uint> ReadCrafts(IReadOnlySet<uint> known, IEnumerable<uint> tracked)
        => GameStateReader.ReadCompletedRecipes([.. tracked.Where(id => !known.Contains(id))]) ?? [];

    /// <summary>R-560: a completed quest stays so, only the others are read again.</summary>
    private HashSet<uint> ReadQuests(IReadOnlySet<uint> known)
    {
        var sheet = data.GetExcelSheet<Quest>();
        return catalog.Quests.Raw.Rows.Keys.Where(id => !known.Contains(id) && sheet.TryGetRow(id, out var row) && unlocks.IsQuestCompleted(row)).ToHashSet();
    }

    /// <summary>R-562.</summary>
    private void UpdateAvailableQuests(IReadOnlySet<uint> done)
    {
        var levels = data.GetExcelSheet<ClassJob>().Where(j => j.RowId != 0 && j.ExpArrayIndex >= 0).ToDictionary(j => j.RowId, j => (int)player.GetClassJobLevel(j));
        var best = levels.Values.DefaultIfEmpty(0).Max();
        questsWithDuties ??= [.. catalog.Quests.Raw.Rows.Values.Where(q => q.Instances.Count > 0)];
        var instances = GameStateReader.ReadCompletedInstances([.. questsWithDuties.SelectMany(q => q.Instances).Distinct()]) ?? [];
        var clients = GameStateReader.ReadDeliveries() ?? [];
        var tribes = GameStateReader.ReadTribes() ?? [];
        var rank = player.GrandCompany.ValueNullable is { RowId: not 0 } own ? (int)player.GetGrandCompanyRank(own) : 0;
        questProgress = new QuestProgress(
            done.Contains,
            jobs => jobs.Count == 0 ? best : jobs.Max(j => levels.GetValueOrDefault(j)),
            player.GrandCompany.RowId,
            instances.Contains)
        {
            Gate = gate => GateOf(gate, clients, tribes, rank),
            Begun = (quest, step) => unlocks.IsUnlockLinkUnlocked(quest, (byte)step), // R-2515
        };
        var unlocked = levels.Where(l => l.Value > 0).Select(l => l.Key).ToHashSet();
        if (UnlockedJobs?.SetEquals(unlocked) != true)
        {
            UnlockedJobs = unlocked;
            Version++;
        }

        var now = catalog.Quests.Available(questProgress);
        var state = string.Join(',', levels.Values.Append((int)player.GrandCompany.RowId).Append(instances.Count).Append(rank).Append(sideLevels.Version).Concat(clients.Concat(tribes).SelectMany(s => new[] { s.Key, s.Value.Rank, s.Value.Points })));
        if (!now.SetEquals(questsAvailable) || state != questLevels)
        {
            questsAvailable = now;
            questLevels = state;
            Version++;
        }
    }

    /// <summary>R-2511: a rank that is not read is 0, as for a character who has none.</summary>
    private GateState GateOf(QuestGate gate, Dictionary<int, Standing> clients, Dictionary<int, Standing> tribes, int companyRank)
    {
        Standing At(Dictionary<int, Standing> read) => read.GetValueOrDefault((int)gate.Id - 1) ?? new Standing(0, 0);
        return gate.Kind switch
        {
            QuestGateKind.Client => QuestGates.Of(gate, At(clients), r => Ui.L.F(Core.Localization.Text.GateRank, r), Ui.L.Language),
            QuestGateKind.Tribe => QuestGates.Of(gate, At(tribes), r => data.GetExcelSheet<BeastReputationRank>().GetRowOrDefault((uint)r)?.Name.ExtractText() ?? "?", Ui.L.Language),
            QuestGateKind.Company when gate.Id == player.GrandCompany.RowId => QuestGates.Of(gate, new Standing(companyRank, 0), r => new QuestGateReader(data).CompanyRank(gate.Id, (uint)r), Ui.L.Language),
            QuestGateKind.Company => new GateState(false),
            QuestGateKind.Mount => new GateState(data.GetExcelSheet<Mount>().TryGetRow(gate.Id, out var mount) && unlocks.IsMountUnlocked(mount)),
            QuestGateKind.Level => QuestGates.Of(gate, sideLevels.Seen, Ui.L.Language), // R-2517
            QuestGateKind.Unlock or QuestGateKind.Spell => new GateState(unlocks.IsUnlockLinkUnlocked(gate.Id)), // R-2514
            _ => default,
        };
    }

    /// <summary>
    /// R-173: the XBMPet sheet definition does not match the game data, so rows cannot be read typed;
    /// IsXBMPetUnlocked only uses the row id, so a row carrying just the id is enough.
    /// </summary>
    private HashSet<uint> ReadBeasts()
    {
        var result = new HashSet<uint>();
        foreach (var item in catalog.Collectibles[CollectibleKind.Beast])
        {
            if (unlocks.IsXBMPetUnlocked(new XBMPet(null!, 0, item.Id)))
            {
                result.Add(item.Id);
            }
        }

        return result;
    }

    /// <summary>R-482, R-571: completed duties, through the game-state gateway or their quest.</summary>
    private static HashSet<uint> ReadCompleted(DutyCatalog duties, IReadOnlySet<uint> quests)
    {
        var instances = GameStateReader.ReadCompletedInstances([.. duties.Instances.Values]) ?? [];
        var contents = GameStateReader.ReadCompletedPublicContents([.. duties.Details.Values.Where(d => d.Public && d.ProofQuest == 0).Select(d => d.Instance)]) ?? [];
        return duties.Details.Values.Where(d => Duties.IsDone(d, instances.Contains, contents.Contains, quests.Contains)).Select(d => d.Id).ToHashSet();
    }

    /// <summary>R-482, R-572.</summary>
    private HashSet<uint> ReadUnlocked(DutyCatalog duties)
    {
        var instances = data.GetExcelSheet<InstanceContent>();
        var contents = data.GetExcelSheet<PublicContent>();
        var quests = data.GetExcelSheet<Quest>();
        return duties.Details.Values
            .Where(d => Duties.AlwaysOpen(d) || (d.Quest != 0 ? quests.TryGetRow(d.Quest, out var quest) && unlocks.IsQuestCompleted(quest)
                : d.Public ? contents.TryGetRow(d.Instance, out var content) && unlocks.IsPublicContentUnlocked(content)
                : instances.TryGetRow(d.Instance, out var instance) && unlocks.IsInstanceContentUnlocked(instance)))
            .Select(d => d.Id).ToHashSet();
    }

    /// <summary>R-573: always read again, never cached.</summary>
    private void UpdateRoutes()
    {
        var now = GameStateReader.ReadRoutes([.. catalog.VariantDungeons.Details.Values.SelectMany(d => d.Routes).Select(r => r.Id)]);
        var completed = GameStateReader.ReadCompletedInstances([.. catalog.VariantDungeons.Details.Values.SelectMany(d => d.Versions).Select(v => v.Id)]) ?? [];
        if (now is null != routes is null || (now is not null && !now.SetEquals(routes!)) || !completed.SetEquals(versions))
        {
            routes = now;
            versions = completed;
            Version++;
        }
    }

    /// <summary>R-1900: whether a route is found, null when it is not readable.</summary>
    public Func<uint, bool>? RouteTest => cache is null || routes is null ? null : routes.Contains;

    /// <summary>R-1900: the same for the other versions of a variant dungeon.</summary>
    public Func<uint, bool>? VersionTest => cache is null ? null : versions.Contains;

    /// <summary>R-1891: null while the game has not told the achievements and none is kept.</summary>
    private Func<uint, bool>? Achieved => AchievementListLoaded || cache?.For(CollectibleKind.Achievement).Count > 0 ? UnlockTest(CollectibleKind.Achievement) : null;

    /// <summary>R-1781.</summary>
    public IReadOnlyList<SideCount> DutySteps(DutyRow duty, bool done)
        => Duties.Steps(duty, done, RouteTest, Achieved, VersionTest, Ui.L.Language);

    /// <summary>F53: what a duty's line adds; null for the plain ones.</summary>
    public RowExtra? DutyExtra(DutyRow duty)
        => Duties.Extra(duty, RouteTest, Achieved, Ui.L.Language, VersionTest);

    /// <summary>
    /// R-502, R-504, R-510: items held anywhere, and the relic stages they or the achievements prove; computed again only
    /// when one of these changed (the cache keeps the earlier results).
    /// </summary>
    private HashSet<uint> ReadWeapons(IReadOnlySet<uint> achievements)
    {
        if (holdings.ContentId != character)
        {
            return [];
        }

        var state = (holdings.Version, character, achievements.Count);
        if (weaponsRead == state)
        {
            return [];
        }

        weaponsRead = state;
        var owned = holdings.Snapshot;
        IReadOnlySet<uint>[] places = [owned.Inventory, owned.Saddlebag, owned.Retainers, owned.Dresser, owned.Armoire, owned.Gearsets];
        var held = places.SelectMany(p => p).ToHashSet();
        var result = Relics.Obtained(catalog.RelicSeries, held.Contains, achievements.Contains);
        result.UnionWith(held);
        result.UnionWith(Armours.Registered(catalog.Sets, owned)); // R-642
        return result;
    }

    private HashSet<uint> Among(CollectibleKind kind, HashSet<uint> ids)
        => ids.Count == 0 ? [] : catalog.Collectibles[kind].Select(c => c.Id).Where(ids.Contains).ToHashSet();

    /// <summary>R-464: read through the game-state gateway; nothing while the player state is not loaded (the cache keeps the last reading).</summary>
    private HashSet<uint> ReadFish()
        => GameStateReader.ReadCaughtFish([.. catalog.Collectibles[CollectibleKind.Fish].SelectMany(c => c.Variants).Where(Fishing.IsLogged)]) ?? [];

    /// <summary>R-145: a hairstyle is unlocked when its representative CharaMakeCustomize row is.</summary>
    /// <summary>R-252: only meaningful once the game has loaded the list (achievements window opened).</summary>
    private HashSet<uint> ReadAchievements()
    {
        AchievementListLoaded = unlocks.IsAchievementListLoaded;
        return AchievementListLoaded
            ? Read(CollectibleKind.Achievement, data.GetExcelSheet<Achievement>(), unlocks.IsAchievementComplete)
            : [];
    }

    /// <summary>R-293: only meaningful once the game has loaded the list (titles window opened).</summary>
    private HashSet<uint> ReadTitles()
    {
        TitleListLoaded = unlocks.IsTitleListLoaded;
        return TitleListLoaded
            ? Read(CollectibleKind.Title, data.GetExcelSheet<Title>(), unlocks.IsTitleUnlocked)
            : [];
    }

    private HashSet<uint> ReadHairstyles()
    {
        var sheet = data.GetExcelSheet<CharaMakeCustomize>();
        var result = new HashSet<uint>();
        foreach (var (id, row) in catalog.HairstyleRows)
        {
            if (sheet.TryGetRow(row, out var customize) && unlocks.IsCharaMakeCustomizeUnlocked(customize))
            {
                result.Add(id);
            }
        }

        return result;
    }

    /// <summary>R-1417: by the number of the log; empty without character.</summary>
    public IReadOnlyDictionary<int, LogProgress> HuntingLogs { get; private set; } = new Dictionary<int, LogProgress>();

    private IReadOnlySet<uint> ReadLogs()
    {
        var now = GameStateReader.ReadHuntingLogs() ?? [];
        if (now.Count != HuntingLogs.Count || now.Any(l => HuntingLogs.GetValueOrDefault(l.Key) is not { } old || old.Rank != l.Value.Rank || !old.Slain.SelectMany(s => s).SequenceEqual(l.Value.Slain.SelectMany(s => s))))
        {
            HuntingLogs = now;
            Version++;
        }

        return Core.Collectibles.HuntingLogs.Done(catalog.HuntingLogs, now);
    }

    private readonly Dictionary<CollectibleKind, IReadOnlyDictionary<int, Standing>> standings = [];

    /// <summary>R-1540: what was last read of a line, null when nothing is known.</summary>
    public Standing? StandingOf(CollectibleKind kind, StandingRow row) => cache is null ? null : standings.GetValueOrDefault(kind)?.GetValueOrDefault(row.Index);

    /// <summary>R-1562: by ClassJob row, null when nothing is known.</summary>
    public IReadOnlyDictionary<uint, JobLevel>? JobLevels { get => cache is null ? null : field; private set; }

    /// <summary>R-1563.</summary>
    public bool CountsJob(uint id) => JobLevels is not { } levels || Jobs.Counts(catalog.Jobs, id, levels);

    private (IReadOnlySet<uint> Done, IReadOnlySet<uint> Begun)? ReadJobs()
    {
        var quests = data.GetExcelSheet<Quest>();
        var now = data.GetExcelSheet<ClassJob>().Where(j => catalog.Jobs.Details.ContainsKey(j.RowId)).ToDictionary(
            j => j.RowId,
            j => new JobLevel(player.GetClassJobLevel(j), player.GetClassJobExperience(j), quests.TryGetRow(j.UnlockQuest.RowId, out var quest) && unlocks.IsQuestCompleted(quest)));
        if (!Jobs.IsRead(now))
        {
            return null;
        }

        if (JobLevels is not { } old || now.Any(l => old.GetValueOrDefault(l.Key) != l.Value))
        {
            JobLevels = now;
            Version++;
        }

        return Jobs.States(catalog.Jobs, now);
    }

    /// <summary>R-1545: nothing for a tab whose reading only has zeros.</summary>
    private Dictionary<CollectibleKind, (IReadOnlySet<uint> Done, IReadOnlySet<uint> Begun)> ReadStandings()
    {
        var states = new Dictionary<CollectibleKind, (IReadOnlySet<uint>, IReadOnlySet<uint>)>();
        foreach (var (kind, tab) in catalog.Standings)
        {
            var read = kind switch { CollectibleKind.Delivery => GameStateReader.ReadDeliveries(), CollectibleKind.Tribe => GameStateReader.ReadTribes(), _ => null };
            if (read is not { } now || !Standings.IsRead(now))
            {
                continue;
            }

            if (standings.GetValueOrDefault(kind) is not { } old || old.Count != now.Count || now.Any(s => old.GetValueOrDefault(s.Key) != s.Value))
            {
                standings[kind] = now;
                Version++;
            }

            states[kind] = Standings.States(tab, now);
        }

        return states;
    }

    /// <summary>R-1407: once unlocked it stays so.</summary>
    private bool ReadCurrent(uint id) => cache?.For(CollectibleKind.AetherCurrent).Contains(id) == true || (data.GetExcelSheet<AetherCurrent>().TryGetRow(id, out var current) && unlocks.IsAetherCurrentUnlocked(current));

    private HashSet<uint> Read<T>(CollectibleKind kind, Lumina.Excel.ExcelSheet<T> sheet, Func<T, bool> isUnlocked)
        where T : struct, Lumina.Excel.IExcelRow<T>
    {
        var result = new HashSet<uint>();
        foreach (var item in catalog.Collectibles[kind])
        {
            foreach (var id in item.Variants)
            {
                if (sheet.TryGetRow(id, out var row) && isUnlocked(row))
                {
                    result.Add(id);
                }
            }
        }

        return result;
    }
}

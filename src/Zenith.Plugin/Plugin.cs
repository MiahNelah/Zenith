using Zenith.Core.Overview;
using Dalamud.Game.ClientState.Conditions;
using Zenith.Core.Collectibles;
using Zenith.Game;
using Zenith.Services;
using Zenith.Ui;
using Zenith.Ui.Native;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace Zenith;

/// <summary>
/// Entry point. The plugin reads game state (spec P-0): it registers chat commands to open its own windows and
/// never sends commands. Exceptions asked for by the user: a local chat message (R-96) and a native window built
/// with KamiToolKit (F28, R-97), which creates its own nodes in the game's UI.
/// </summary>
public sealed class Plugin : IAsyncDalamudPlugin
{
    public const string CommandName = "/zenith";

    /// <summary>R-1504: the commands of the former name still work.</summary>
    internal static readonly string[] CommandAliases = ["/ctracker", "/collectiontracker"];

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commands;
    private readonly WindowSystem windows = new("Zenith");
    private readonly OwnershipTracker tracker;
    private readonly CollectibleTracker collectibles;
    private readonly CompletionNotifier notifier;
    private readonly SideLevelTracker sideLevels; // F175
    private readonly ReminderTracker reminders; // F221
    private readonly KeyboardShortcut shortcut;
    private readonly UnrealTracker unreal;
    private readonly Notifier alerts;
    private readonly UnlockNotifier unlockNotifier;
    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;
    private readonly IFramework framework;
    private readonly OtherLanguages languages; // F159
    private readonly NativeUi nativeUi;
    private readonly ShopTint shopTint;
    private readonly ItemTooltip itemTooltip;
    private readonly GameItemMenu gameItemMenu; // F180
    private readonly Func<Action?>? hoveredSheet; // R-2440: null until the sheets are ready
    private readonly IPluginLog log;
    private readonly Action warmUp; // R-1910
    private readonly CancellationTokenSource closing = new();

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commands,
        IDataManager data,
        IPlayerState player,
        IUnlockState unlocks,
        IClientState client,
        IChatGui chat,
        IToastGui toasts,
        INotificationManager notifications,
        IGameGui gameGui,
        IAetheryteList aetherytes,
        IContextMenu gameMenus,
        IFramework framework,
        ISeStringEvaluator evaluator,
        ITextureProvider textures,
        IKeyState keys,
        IDutyState duties,
        ICondition conditions,
        ITargetManager targets,
        IAddonLifecycle addons,
        IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.commands = commands;
        this.log = log;

        TakeOverFormerData(pluginInterface, log); // F160: before anything is read
        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        void Save() => pluginInterface.SavePluginConfig(config);
        if (config.Upgrade())
        {
            Save();
        }

        L.Initialize(client.ClientLanguage, EmbeddedSources.LoadCategoryNames); // R-180
        var catalog = GameDataCatalog.Load(data);
        var moved = false;
        foreach (var wishes in config.Wishlists.Values.Append(config.Wishlist).OfType<HashSet<string>>())
        {
            moved |= Core.Overview.Wishlist.Move(wishes, nameof(CollectibleKind.Raid), nameof(CollectibleKind.AllianceRaid), catalog.AllianceRaids.Details.ContainsKey); // R-1741
            moved |= Core.Overview.Wishlist.Move(wishes, nameof(CollectibleKind.Dungeon), nameof(CollectibleKind.VariantDungeon), catalog.VariantDungeons.Details.ContainsKey); // R-1782
            moved |= Core.Overview.Wishlist.Move(wishes, nameof(CollectibleKind.Dungeon), nameof(CollectibleKind.DeepDungeon), catalog.DeepDungeons.Details.ContainsKey);
            moved |= Core.Overview.Wishlist.Move(wishes, nameof(CollectibleKind.Dungeon), nameof(CollectibleKind.TreasureDungeon), catalog.TreasureDungeons.Details.ContainsKey); // R-2212
        }

        if (moved)
        {
            Save();
        }

        var metadata = EmbeddedSources.Load(log, EmbeddedSources.Outfits, L.Suffix);
        log.Information("Loaded {Sets} outfit sets, {Sources} with sources.", catalog.Sets.Count, metadata.Sets.Count);

        tracker = new OwnershipTracker(framework, player, log, catalog, pluginInterface.ConfigDirectory);
        alerts = new Notifier(config, chat, toasts, notifications); // F40
        notifier = new CompletionNotifier(framework, tracker, catalog, config, alerts, player); // F27
        sideLevels = new SideLevelTracker(framework, player, client, log, pluginInterface.ConfigDirectory);
        collectibles = new CollectibleTracker(framework, player, unlocks, data, catalog, log, pluginInterface.ConfigDirectory, tracker, sideLevels);
        reminders = new ReminderTracker(framework, player, log, pluginInterface.ConfigDirectory);
        unreal = new UnrealTracker(framework, player, data, log, pluginInterface.ConfigDirectory); // F237
        var gameShortcuts = data.GetExcelSheet<Lumina.Excel.Sheets.ConfigKey>().Select(k => (Label: k.Label.ExtractText(), Name: k.Text.ExtractText().Trim())).Where(k => k.Label.Length > 0 && k.Name.Length > 0).DistinctBy(k => k.Label).ToDictionary(k => k.Label, k => k.Name);
        shortcut = new KeyboardShortcut(framework, keys, config, Save, () => nativeUi?.IsReady != true /* still loading */ || (config.CombatLock && conditions[ConditionFlag.InCombat]) /* R-2456 */ || !player.IsLoaded || conditions[ConditionFlag.OccupiedInCutSceneEvent] || conditions[ConditionFlag.WatchingCutscene] || conditions[ConditionFlag.WatchingCutscene78], OnShortcut, gameShortcuts); // F229

        var items = data.GetExcelSheet<Lumina.Excel.Sheets.Item>();
        string ItemName(uint id) => items.TryGetRow(id, out var item) ? item.Name.ExtractText() : $"#{id}";
        var recipes = data.GetExcelSheet<Lumina.Excel.Sheets.RecipeLookup>();
        var ornaments = data.GetExcelSheet<Lumina.Excel.Sheets.Ornament>();
        bool OrnamentOwned(uint id) => ornaments.TryGetRow(id, out var ornament) && unlocks.IsOrnamentUnlocked(ornament); // R-343
        var spells = data.GetExcelSheet<Lumina.Excel.Sheets.AozAction>();
        uint SpellAction(uint id) => spells.TryGetRow(id, out var spell) ? spell.Action.RowId : 0; // R-355
        const uint SoulCrystalSlot = 17;
        var materials = data.GetExcelSheet<Lumina.Excel.Sheets.Recipe>().Where(r => r.ItemResult.RowId != 0).SelectMany(r => r.Ingredient.Where((part, i) => part.RowId != 0 && r.AmountIngredient[i] != 0)).Select(p => p.RowId).ToHashSet(); // R-1070
        var gathered = data.GetExcelSheet<Lumina.Excel.Sheets.GatheringNotebookList>().SelectMany(l => l.GatheringItem).Select(g => g.ValueNullable?.Item.RowId ?? 0).Where(i => i is not 0 and <= ushort.MaxValue).ToHashSet();
        var fished = data.GetExcelSheet<Lumina.Excel.Sheets.FishParameter>().Where(f => f.IsInLog).Select(f => f.Item.RowId).ToHashSet();
        var speared = data.GetExcelSheet<Lumina.Excel.Sheets.SpearfishingItem>().Where(f => f.IsVisible).Select(f => f.Item.RowId).ToHashSet();
        var outfitPieces = catalog.Sets.ToDictionary(s => s.SetId, s => (IReadOnlyList<uint>)[.. s.Pieces.OrderBy(p => p.Slot).Select(p => p.ItemId)]); // R-1710
        Core.Overview.ItemFacts ItemFacts(uint id) // R-326
            => items.TryGetRow(id, out var item)
                ? new Core.Overview.ItemFacts(item.EquipSlotCategory.RowId != 0 || catalog.FacewearStyleOfItem.ContainsKey(id), recipes.HasRow(id)) // R-337: facewear can be tried on
                {
                    Comparable = item.EquipSlotCategory.RowId is not (0 or SoulCrystalSlot), // R-630
                    Known = !item.Name.IsEmpty, // R-1070
                    Pieces = outfitPieces.GetValueOrDefault(id, []),
                    Material = materials.Contains(id),
                    Recipe = UseReader.FirstRecipe(data, id),
                    Gathered = gathered.Contains(id) || fished.Contains(id) || speared.Contains(id),
                    Fished = fished.Contains(id),
                    Speared = speared.Contains(id),
                }
                : new Core.Overview.ItemFacts(false, false);

        Core.Overview.DisposalFacts DisposalFacts(uint id) // R-404
            => items.TryGetRow(id, out var item)
                ? new Core.Overview.DisposalFacts(
                    !item.IsUntradable && item.ItemSearchCategory.RowId != 0,
                    item.PriceLow > 0,
                    item.Rarity is 2 or 3 && item.EquipSlotCategory.RowId != 0)
                : new Core.Overview.DisposalFacts(false, false, false);
        uint ItemIcon(uint id) => items.TryGetRow(id, out var item) ? item.Icon : 0u;

        // F21: expansion names from the game (client language), patches from FFXIV Collect.
        var expansionNames = data.GetExcelSheet<Lumina.Excel.Sheets.ExVersion>().OrderBy(r => r.RowId).Select(r => r.Name.ExtractText()).ToList();
        var patches = EmbeddedSources.LoadPatches();
        var searched = new SearchNames(catalog, log); // F153
        var ui = new UiContext(config, Save, textures, expansionNames, () => player.IsLoaded ? player.ContentId : 0) { Gender = () => tracker.Character, NamesFor = searched.For, Seen = () => new SeenWeather(client.TerritoryType, GameStateReader.ReadWeather(), DateTimeOffset.UtcNow) };
        var epic = new EpicProgress(catalog, collectibles, ui); // F93
        var craftState = new CraftState(player, unlocks, data) { SideLevels = sideLevels }; // F67
        WishedItems? wishedItems = null; // made last
        LanguageParts Parts(IDataManager sheets, GameDataCatalog from, Core.Sources.SourceMetadata outfits, LanguageParts? client = null, Lazy<Core.Localization.Phrases>? phrases = null)
        {
            LanguageParts made = new(sheets, from, outfits, patches, config, ui, tracker, collectibles, epic, craftState, evaluator, log, client, phrases);
            made.Logbook.Wishes = () => wishedItems is null ? [] : wishedItems.All; // F219
            made.Logbook.Reminders = () => reminders.Seen; // F221
            return made;
        }

        var parts = Parts(data, catalog, metadata);
        var (outfitView, spoilers) = (parts.Outfits, parts.Spoilers);
        notifier.Counts = outfitView.Counts; // R-1121
        mainWindow = new MainWindow(ui, outfitView, parts.Tabs);
        configWindow = new ConfigWindow(config, Save);
        Core.Overview.WarmUp? steps = null;
        unlockNotifier = new UnlockNotifier(framework, mainWindow.Tabs, alerts, player, character => steps?.Ready(character) == true, tracker.Arrivals.All.Contains); // R-424
        var questMap = new QuestMap(gameGui); // R-626
        var native = parts.Fill(new NativeSources(
            () => mainWindow.Recap.Current, mainWindow.Recap.SectionTitle, ui.ExpansionName, outfitView, mainWindow.Tabs, ui, ShowInImGui,
            mainWindow.PruneWishlist, ItemFacts, OrnamentOwned, SpellAction)
        {
            Advice = new AdviceView(outfitView, mainWindow.Tabs, catalog, DisposalFacts, config, ui, craftState) // F39, F187
            {
                Offers = Task.Run(() => QuestFactsReader.Offers(data, catalog)), // R-1240
                AvailableQuests = () => collectibles.AvailableTest(CollectibleKind.Quest),
                HidesQuest = spoilers.HidesQuest,
                HidesSet = set => spoilers.Hides(set, null),
                QuestVersion = () => HashCode.Combine(collectibles.Version, spoilers.Version),
            },
            ItemName = ItemName,
            ItemIcon = ItemIcon,
            Origins = new OriginSearch(catalog, data, log, closing.Token), // F241
            Log = log,
            EscapeHeld = () => keys[Dalamud.Game.ClientState.Keys.VirtualKey.ESCAPE] || Dalamud.Bindings.ImGui.ImGui.IsKeyDown(Dalamud.Bindings.ImGui.ImGuiKey.Escape), // R-2318
            PropertiesOf = id => catalog.Properties.TryGetValue(id, out var known) ? known : null, // R-1090
            Notifier = alerts,
            Epic = epic, // F93
            ShowsIds = () => keys[VirtualKey.CONTROL] || keys[VirtualKey.MENU] || keys[VirtualKey.SHIFT], // R-1381
            HidesDescriptions = () => config.HideDescriptions, // R-1344
            StockVersion = () => craftState.Version, // R-711
            ShowOnMap = questMap.Show,
            NoticePlace = new NoticePlace(gameGui).Read, // R-1685
            MapImage = MapPlaces.Images(data, textures), // R-1191
            OwnIcon = () => textures.GetFromManifestResource(typeof(Plugin).Assembly, "Zenith.icon.png").RentAsync(), // R-2390
            AetherytesOf = MapPlaces.Aetherytes(data), // R-2340
            Fares = () => MapPlaces.Fares(aetherytes),
            Territory = () => client.TerritoryType,
            Spoilers = spoilers, // F92
            Raids = parts.Raids, // F182
            Loots = parts.Loots, // F203
            DutyHere = () => DutyLoots.Here(duties.ContentFinderCondition.RowId, client.TerritoryType), // R-1930, R-1950
            Shortcut = shortcut, // F229
            Settled = () => player.IsLoaded && !conditions[ConditionFlag.BetweenAreas] && !conditions[ConditionFlag.BetweenAreas51],
            Prepared = () => player.IsLoaded && steps?.Ready(player.ContentId) == true,
            Standings = parts.Peoples, // F183
            Missing = parts.Missing, // F189
            Logbook = parts.Logbook, // F219
            ZoneHere = () => client.TerritoryType,
            Calm = () => duties.ContentFinderCondition.RowId == 0 && !conditions[ConditionFlag.InCombat] && !conditions[ConditionFlag.OccupiedSummoningBell] && !conditions[ConditionFlag.OccupiedInQuestEvent]
                && !conditions[ConditionFlag.OccupiedInCutSceneEvent] && !conditions[ConditionFlag.WatchingCutscene] && !conditions[ConditionFlag.WatchingCutscene78], // R-2140
            Events = parts.Events, // F192
            Jobs = parts.Jobs, // F193
            Logs = parts.Logs, // F196
            Currents = parts.Currents, // F197
            Vistas = parts.Vistas, // F198
        });
        languages = new OtherLanguages(() => config.OtherLanguages, searched, ReadNames, InLanguage, new MemoryCleanup(data, log));
        nativeUi = new NativeUi(native, languages.In(L.Language, native)) // F28
        {
            Refuses = () =>
            {
                var refused = config.CombatLock && conditions[ConditionFlag.InCombat];
                if (refused)
                {
                    alerts.Tell(L.T(Core.Localization.Text.CombatRefused)); // R-2456
                }

                return refused;
            },
        };
        const long AfterLogin = 3000;
        Action[] ahead = [() => _ = outfitView.View, .. mainWindow.Tabs.Select(t => (Action)(() => _ = (t.View, t.Held))), () => _ = mainWindow.Recap.Current, () => _ = native.Advice?.Current, () => _ = epic.Current];
        steps = new Core.Overview.WarmUp(ahead.Length, AfterLogin);
        warmUp = () =>
        {
            if (steps.Next(player.IsLoaded ? player.ContentId : 0, Environment.TickCount64) is { } step)
            {
                ahead[step]();
            }
        };
        this.framework = framework;
        framework.Update += UpdateLanguage;
        gameItemMenu = new GameItemMenu(gameMenus, gameGui, id => ItemFacts(id).Known, id => framework.RunOnTick(() => OpenSheet(id))); // F180: once the menu is closed

        Core.Localization.NameTable ReadNames(IReadOnlyCollection<Core.Localization.Language> asked, CancellationToken token) // R-1480, R-1511
        {
            var since = System.Diagnostics.Stopwatch.StartNew();
            // Sheets of its own: they are let go once read, the names alone stay.
            var own = asked.ToDictionary(l => l, l => (IDataManager)new LanguageData(data, L.Of(l)));
            var table = new NameReader(l => own[l], L.Language, asked, token).Load((language, sheets) =>
            {
                using var spoken = L.Enter(L.Make(language, EmbeddedSources.LoadCategoryNames));
                return language == L.Of(client.ClientLanguage) ? catalog.Events : VoyageReader.Events(sheets);
            }, catalog.SameNames);
            log.Information("{Count} names read in {Languages} languages after {Elapsed} ms.", table.Count, asked.Count, since.ElapsedMilliseconds);
            return table;
        }

        IEnumerable<Core.Collectibles.FittingSet> FittingSets() // R-1970
        {
            var outfits = catalog.Sets.ToLookup(s => string.Join(',', s.Pieces.Select(p => p.ItemId).Distinct().Order()), s => ItemName(s.SetId));
            foreach (var set in data.GetExcelSheet<Lumina.Excel.Sheets.FittingShopItemSet>())
            {
                uint[] pieces = [.. set.Item.Select(i => i.RowId).Where(i => i != 0).Distinct().Order()];
                yield return new(set.RowId, pieces, [set.Name.ExtractText(), .. outfits[string.Join(',', pieces)]]);
            }
        }

        NativeSources InLanguage(Core.Localization.Language language, Task<Core.Localization.NameTable> names, CancellationToken token) // R-1447
        {
            var since = System.Diagnostics.Stopwatch.StartNew();
            log.Information("Reading the sheets in {Language}.", language);
            try
            {
                token.ThrowIfCancellationRequested();
                var sheets = new LanguageData(data, L.Of(language));
                var told = Parts(sheets, catalog.In(sheets), EmbeddedSources.Load(log, EmbeddedSources.Outfits, L.SuffixOf(language)), parts, new(() => new Core.Localization.Phrases(names.GetAwaiter().GetResult(), language))); // R-1470, R-1481, R-1514
                told.Prepare(); // R-1472
                names.WaitAsync(token).GetAwaiter().GetResult(); // the game never waits for them
                var made = told.Fill(native);
                log.Information("The sheets are ready in {Language} after {Elapsed} ms.", language, since.ElapsedMilliseconds);
                return made;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.Warning(e, "The sheets could not be made in {Language}.", language);
                throw; // the client's language comes back
            }
        }

        int ShopVersion() => HashCode.Combine(native.UnlockVersion(), native.StockVersion(), ui.TrackingVersion, ui.WishlistVersion, ui.StarVersion, config.ShopColours);
        wishedItems = new WishedItems(catalog, mainWindow.Tabs, outfitView, ui, ShopVersion);
        _ = Task.Run(parts.Logbook.Prepare);
        IEnumerable<(uint Id, string Name)> DutyNames() // R-2020: the game shows them with a capital
            => data.GetExcelSheet<Lumina.Excel.Sheets.ContentFinderCondition>().Select(c => (c.RowId, Core.Collectibles.Names.Capitalize(c.Name.ExtractText()) ?? string.Empty));
        bool Wished(uint item) => config.ShopColours && wishedItems.Has(item); // R-2030: else it is only missing
        NameMark StarShown(NameMark mark) => ShopStates.Shown(mark, config.StarTypes.Count > 0, config.ShopObtained);
        shopTint = new ShopTint(
            addons, log, () => config.ShopColours || config.StarTypes.Count > 0 || config.ShopObtained, StarShown, ShopVersion, parts.Loots.Has,
            () => items.Select(i => (i.RowId, i.Name.ExtractText())), parts.Loots.Complete, FittingSets, parts.Loots.Holds, wishedItems.Has,
            Wished, DutyNames, id => parts.Loots.OfDuty(id, Wished)); // F206, F207, F209, F211 to F213
        itemTooltip = new ItemTooltip(addons, gameGui, log, () => config.TooltipBar, () => nativeUi.IsReady, parts.Loots.Contents, id => items.GetRowOrDefault(id)?.Description.ExtractText(),
            id => items.GetRowOrDefault(id)?.Name.ExtractText(), id => StarShown(ShopStates.Mark(parts.Loots.Has(id), Wished(id)))); // F217, F218
        var glasses = data.GetExcelSheet<Lumina.Excel.Sheets.Glasses>();
        (Core.Collectibles.CollectibleKind Kind, uint Id) Hovered() // R-2443
            => itemTooltip.Action switch
            {
                (Core.Collectibles.CollectibleKind.Facewear, var pair) => (Core.Collectibles.CollectibleKind.Facewear, glasses.GetRowOrDefault(pair)?.Style.RowId ?? 0),
                (Core.Collectibles.CollectibleKind.BlueMagic, var action) => (Core.Collectibles.CollectibleKind.BlueMagic, spells.FirstOrDefault(s => s.Action.RowId == action).RowId),
                var other => other,
            };
        const uint JobIcons = 62100; // R-2481: framed, by their numbers
        var world = new WorldHover(targets);
        var coffers = new Lazy<Core.Collectibles.Coffers>(EmbeddedSources.LoadCoffers);
        var glamours = Task.Run(() => new Glamours(items.Where(i => i.EquipSlotCategory.RowId != 0).Select(i => (i.RowId, i.EquipSlotCategory.RowId, i.Name.ExtractText())))); // R-2470: ahead, for the press not to wait
        Action SheetOf(uint item) // R-2440, R-2470
            => itemTooltip.Glamour is { Length: > 0 } shown && (items.GetRowOrDefault(item)?.EquipSlotCategory.RowId ?? 0) is not 0 and var slot
                && glamours.GetAwaiter().GetResult().Of(shown, item, slot) is not 0 and var glamour
                ? () => nativeUi.AskGlamour(item, glamour, OpenSheet)
                : () => OpenSheet(item);
        bool On(HoverKind kind) => HoverKinds.Has(config.HoverOff, kind); // R-2460
        Action? InWorld()
        {
            var under = world.Read();
            if (under.Kind == Core.Overview.WorldKind.Player)
            {
                return OfPlayer(under);
            }

            var page = under.Kind switch
            {
                Core.Overview.WorldKind.Person when On(HoverKind.Person) && catalog.Npcs.Lines.ContainsKey(under.Id) => new InfoTarget(InfoKind.Merchant, under.Id),
                Core.Overview.WorldKind.Monster when catalog.Monsters.Lines.ContainsKey(under.Id) => MonsterPage(under.Id),
                Core.Overview.WorldKind.Node when On(HoverKind.Node) && parts.Details.For(new InfoTarget(InfoKind.Node, under.Id)).Count > 0 => new InfoTarget(InfoKind.Node, under.Id),
                Core.Overview.WorldKind.Coffer when On(HoverKind.Coffer) => CofferPage(under.Id),
                Core.Overview.WorldKind.Minion when On(HoverKind.Collection) => LinePage(CollectibleKind.Minion, under.Id),
                _ => null,
            };
            return page is null ? null : () => nativeUi.OpenSheet(page);
        }

        Action? OfPlayer(Core.Overview.WorldTarget under) // R-2480
        {
            var choices = Core.Overview.WorldTargets.OfPlayer(under, player.EntityId, client.IsPvP, On(HoverKind.Player), On(HoverKind.Collection)).Select(side => side switch
            {
                Core.Overview.PlayerSide.Mount => Shown(Core.Localization.Text.ChoiceMount, CollectibleKind.Mount, under.Mount),
                Core.Overview.PlayerSide.Accessory => Shown(Core.Localization.Text.ChoiceAccessory, CollectibleKind.FashionAccessory, under.Accessory),
                _ => new Ui.Native.ChoiceLine(Core.Localization.Text.ChoiceExamine, under.Name ?? string.Empty, JobIcons + under.Job, () => Examine(under)),
            }).OfType<Ui.Native.ChoiceLine>().ToList();
            return choices.Count switch
            {
                0 => null,
                1 => choices[0].Open,
                _ => () => nativeUi.Ask(L.T(Core.Localization.Text.ChoiceTitle), choices), // R-2481
            };
        }

        void Examine(Core.Overview.WorldTarget under) // R-2453: a fight or PvP may have begun since the question
        {
            if (!conditions[ConditionFlag.InCombat] && Core.Overview.WorldTargets.CanExamine(under, player.EntityId, client.IsPvP))
            {
                Ui.Native.ItemMenu.Examine(under.Entity);
            }
        }

        Ui.Native.ChoiceLine? Shown(Core.Localization.Text label, CollectibleKind kind, uint thing) // null when Zenith has no sheet for it
            => LinePage(kind, thing) is { } page && Core.Overview.Shortcuts.LineOf(catalog.Collectibles[kind], thing) is { } id && catalog.Collectibles[kind].First(l => l.Id == id) is var line
                ? new Ui.Native.ChoiceLine(label, line.Name, line.Icon, () => nativeUi.OpenSheet(page))
                : null;

        InfoTarget? MonsterPage(uint monster) // R-2452, R-2461
        {
            var beast = On(HoverKind.Monster) ? null : parts.Details.BeastPage(monster);
            return HoverKinds.OfMonster(config.HoverOff, beast is not null) switch
            {
                HoverKind.Monster => new InfoTarget(InfoKind.Monster, monster),
                HoverKind.Beast => beast,
                _ => null,
            };
        }

        InfoTarget? LinePage(CollectibleKind kind, uint thing) // R-2443
            => mainWindow.Tabs.FirstOrDefault(t => t.Kind == kind) is { } tab && Core.Overview.Shortcuts.LineOf(catalog.Collectibles[kind], thing) is { } id ? Ui.Native.SectionPage.PageOf(tab, id) : null;

        InfoTarget? CofferPage(uint treasure) // R-2455
        {
            var place = parts.Loots.Find(DutyLoots.Here(duties.ContentFinderCondition.RowId, client.TerritoryType));
            if (place?.Duty is { } duty && Duties.KindOf(duty) is { } kind)
            {
                var whole = new InfoTarget(InfoKind.Duty, duty.Id, kind);
                return coffers.Value.PartOf(treasure, duty.Id) is { } part && parts.Details.ButtonsOf(whole).Any(b => b.Key == part && b.Enabled) ? whole with { Part = part } : whole;
            }

            return place?.Area is { } area ? catalog.Areas.Where(a => a.Value.Details.ContainsKey(area.Id)).Select(a => new InfoTarget(InfoKind.Area, area.Id, a.Key)).FirstOrDefault() : null;
        }

        hoveredSheet = () =>
        {
            var line = Ui.Native.SheetHover.Now;
            if (line is not null && On(HoverKind.Line))
            {
                return line; // R-2442
            }

            if (Core.Overview.Shortcuts.SheetOf(itemTooltip.Shown, itemTooltip.Hovered, id => ItemFacts(id).Known) is var item and not 0)
            {
                return On(HoverKind.Item) ? SheetOf(item) : null; // R-2440
            }

            if (Hovered() is { Id: not 0 } thing)
            {
                return On(HoverKind.Collection) && LinePage(thing.Kind, thing.Id) is { } page ? () => nativeUi.OpenSheet(page) : null;
            }

            return line is not null || conditions[ConditionFlag.InCombat] ? null : InWorld(); // R-2450: the mouse is often on a monster
        };
        alerts.Card = nativeUi.ShowCard; // R-429
        if (ImGuiWindows.Enabled)
        {
            windows.AddWindow(mainWindow);
            windows.AddWindow(configWindow);
        }

        pluginInterface.UiBuilder.Draw += windows.Draw;
        pluginInterface.UiBuilder.OpenMainUi += OpenMain; // R-452
        pluginInterface.UiBuilder.OpenConfigUi += OpenConfig;

        commands.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = L.T(Core.Localization.Text.CommandHelp),
        });
        foreach (var alias in CommandAliases)
        {
            commands.AddHandler(alias, new CommandInfo(OnCommand) { ShowInHelp = false });
        }
    }

    /// <summary>R-1500: the settings saved when the plugin was called Collection Tracker. Never stops the launch (R-1503).</summary>
    private static void TakeOverFormerData(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        try
        {
            var done = Core.Renaming.FormerData.Import(pluginInterface.ConfigFile.DirectoryName!);
            if (done.Copied.Count > 0)
            {
                log.Information("{Count} files taken over from Collection Tracker.", done.Copied.Count);
            }

            foreach (var (file, reason) in done.Failed)
            {
                log.Warning(reason, "{File} of Collection Tracker could not be taken over.", file);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Warning(e, "The data of Collection Tracker could not be taken over.");
        }
    }

    /// <summary>R-1492: also without any window, to follow the setting.</summary>
    private void UpdateLanguage(IFramework _)
    {
        languages.Update();
        nativeUi.Tick(); // R-1710
        warmUp();
    }

    /// <summary>F28: KamiToolKit is initialized here, as its documentation requires.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await nativeUi.InitializeAsync(pluginInterface);
        CodeWarmUp.Start(log, closing.Token);
    }

    public async ValueTask DisposeAsync()
    {
        await closing.CancelAsync();
        gameItemMenu.Dispose();
        await framework.RunOnFrameworkThread(shopTint.Dispose);
        await framework.RunOnFrameworkThread(itemTooltip.Dispose);
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding); // leaves the game's thread, where no window can be closed: only a task already done forces it
        framework.Update -= UpdateLanguage;
        shortcut.Dispose();
        languages.Dispose(); // the names and the sheets that are being read
        foreach (var alias in CommandAliases)
        {
            commands.RemoveHandler(alias);
        }

        commands.RemoveHandler(CommandName);
        try
        {
            await nativeUi.DisposeAsync();
        }
        finally
        {
            Release(); // whatever happened to the windows, nothing stays on the game's updates
        }
    }

    private void Release()
    {
        pluginInterface.UiBuilder.OpenConfigUi -= OpenConfig;
        pluginInterface.UiBuilder.OpenMainUi -= OpenMain;
        pluginInterface.UiBuilder.Draw -= windows.Draw;
        windows.RemoveAllWindows();
        notifier.Dispose();
        unlockNotifier.Dispose();
        collectibles.Dispose();
        sideLevels.Dispose();
        reminders.Dispose();
        unreal.Dispose();
        tracker.Dispose();
    }

    private void OnCommand(string command, string arguments)
    {
        if (Core.Overview.Commands.Resolve(arguments) == Core.Overview.CommandTarget.Settings) // R-451
        {
            OpenConfig();
        }
        else if (Core.Overview.Commands.Sheet(arguments) is { } id) // R-1690
        {
            OpenSheet(id);
        }
        else
        {
            OpenMain();
        }
    }

    /// <summary>R-2181, R-2440.</summary>
    private void OnShortcut()
    {
        if (hoveredSheet?.Invoke() is { } sheet)
        {
            sheet();
        }
        else
        {
            OpenMain();
        }
    }

    private void OpenSheet(uint id)
    {
        if (!nativeUi.OpenSheet(id))
        {
            alerts.Tell(L.F(Core.Localization.Text.CommandNoSheet, id)); // R-1691
        }
    }

    /// <summary>R-450 to R-452: the native window, or the ImGui one while it is enabled.</summary>
    private void OpenMain()
    {
        if (ImGuiWindows.Enabled)
        {
            mainWindow.Toggle();
        }
        else
        {
            nativeUi.Toggle();
        }
    }

    private void OpenConfig()
    {
        if (ImGuiWindows.Enabled)
        {
            configWindow.Toggle();
        }
        else
        {
            nativeUi.OpenSettings();
        }
    }

    /// <summary>R-453: a non-native section opens in the ImGui window only while it is enabled.</summary>
    private void ShowInImGui(string section)
    {
        if (ImGuiWindows.Enabled)
        {
            mainWindow.Show(section);
        }
    }
}

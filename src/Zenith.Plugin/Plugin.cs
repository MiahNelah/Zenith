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
    private readonly Notifier alerts;
    private readonly UnlockNotifier unlockNotifier;
    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;
    private readonly IFramework framework;
    private readonly OtherLanguages languages; // F159
    private readonly CancellationTokenSource closing = new(); // R-1532
    private readonly NativeUi nativeUi;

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
        IFramework framework,
        ISeStringEvaluator evaluator,
        ITextureProvider textures,
        IKeyState keys,
        IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.commands = commands;

        TakeOverFormerData(pluginInterface, log); // F160: before anything is read
        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        void Save() => pluginInterface.SavePluginConfig(config);
        if (config.Upgrade())
        {
            Save();
        }

        L.Initialize(client.ClientLanguage, EmbeddedSources.LoadCategoryNames); // R-180
        var catalog = GameDataCatalog.Load(data);
        var metadata = EmbeddedSources.Load(log, EmbeddedSources.Outfits, L.Suffix);
        log.Information("Loaded {Sets} outfit sets, {Sources} with sources.", catalog.Sets.Count, metadata.Sets.Count);

        tracker = new OwnershipTracker(framework, player, log, catalog, pluginInterface.ConfigDirectory);
        alerts = new Notifier(config, chat, toasts, notifications); // F40
        notifier = new CompletionNotifier(framework, tracker, catalog, config, alerts, player); // F27
        collectibles = new CollectibleTracker(framework, player, unlocks, data, catalog, log, pluginInterface.ConfigDirectory, tracker);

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
        Core.Overview.ItemFacts ItemFacts(uint id) // R-326
            => items.TryGetRow(id, out var item)
                ? new Core.Overview.ItemFacts(item.EquipSlotCategory.RowId != 0 || catalog.FacewearStyleOfItem.ContainsKey(id), recipes.HasRow(id)) // R-337: facewear can be tried on
                {
                    Comparable = item.EquipSlotCategory.RowId is not (0 or SoulCrystalSlot), // R-630
                    Known = !item.Name.IsEmpty, // R-1070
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
        var ui = new UiContext(config, Save, textures, expansionNames, () => player.IsLoaded ? player.ContentId : 0) { Gender = () => tracker.Character, NamesFor = searched.For };
        var epic = new EpicProgress(catalog, collectibles, ui); // F93
        var craftState = new CraftState(player, unlocks); // F67
        LanguageParts Parts(IDataManager sheets, GameDataCatalog from, Core.Sources.SourceMetadata outfits, LanguageParts? client = null, Lazy<Core.Localization.Phrases>? phrases = null) => new(sheets, from, outfits, patches, config, ui, tracker, collectibles, epic, craftState, evaluator, log, client, phrases);
        var parts = Parts(data, catalog, metadata);
        var (outfitView, spoilers) = (parts.Outfits, parts.Spoilers);
        notifier.Counts = outfitView.Counts; // R-1121
        mainWindow = new MainWindow(ui, outfitView, parts.Tabs);
        configWindow = new ConfigWindow(config, Save);
        unlockNotifier = new UnlockNotifier(framework, mainWindow.Tabs, alerts, player); // R-424
        var questMap = new QuestMap(gameGui); // R-626
        var cleanup = new MemoryCleanup(data, log);
        var native = parts.Fill(new NativeSources(
            () => mainWindow.Recap.Current, mainWindow.Recap.SectionTitle, ui.ExpansionName, outfitView, mainWindow.Tabs, ui, ShowInImGui,
            mainWindow.PruneWishlist, ItemFacts, OrnamentOwned, SpellAction)
        {
            Advice = new AdviceView(outfitView, mainWindow.Tabs, catalog, DisposalFacts, config) // F39
            {
                Offers = Task.Run(() => QuestFactsReader.Offers(data, catalog)), // R-1240
                AvailableQuests = () => collectibles.AvailableTest(CollectibleKind.Quest),
                HidesQuest = spoilers.HidesQuest,
                HidesSet = set => spoilers.Hides(set, null),
                QuestVersion = () => HashCode.Combine(collectibles.Version, spoilers.Version),
            },
            ItemName = ItemName,
            ItemIcon = ItemIcon,
            PropertiesOf = id => catalog.Properties.TryGetValue(id, out var known) ? known : null, // R-1090
            Notifier = alerts,
            Epic = epic, // F93
            LanguageUse = () => languages is null ? null : (languages.Use, languages.Most), // R-1520: made below
            MeasureMemory = () => Task.Run(MeasureMemory, closing.Token),
            ShowsIds = () => keys[VirtualKey.CONTROL] || keys[VirtualKey.MENU] || keys[VirtualKey.SHIFT], // R-1381
            HidesDescriptions = () => config.HideDescriptions, // R-1344
            StockVersion = () => craftState.Version, // R-711
            ShowOnMap = questMap.Show,
            MapImage = MapPlaces.Images(data, textures), // R-1191
            Spoilers = spoilers, // F92
        });
        languages = new OtherLanguages(L.Language, native, searched, ReadNames, InLanguage, cleanup);
        nativeUi = new NativeUi(native, languages.Sheets); // F28
        this.framework = framework;
        framework.Update += UpdateLanguage;

        Core.Diagnostics.ObjectMemory MeasureMemory() // R-1532
        {
            var since = System.Diagnostics.Stopwatch.StartNew();
            var (core, own) = (typeof(Core.Diagnostics.ObjectMemory).Assembly, typeof(Plugin).Assembly);
            var measured = Core.Diagnostics.ObjectMemory.Measure([this, .. Core.Diagnostics.ObjectMemory.Shared(core)], type => type.Assembly == core || type.Assembly == own, closing.Token);
            log.Information("Zenith holds about {Size} MB in {Count} objects, measured in {Elapsed} ms.", measured.Bytes >> 20, measured.Objects, since.ElapsedMilliseconds);
            cleanup.Ask("the memory was measured"); // the measure itself takes some
            return measured;
        }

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

    /// <summary>R-1512: also without any window.</summary>
    private void UpdateLanguage(IFramework _) => languages.Update();

    /// <summary>F28: KamiToolKit is initialized here, as its documentation requires.</summary>
    public Task LoadAsync(CancellationToken cancellationToken) => nativeUi.InitializeAsync(pluginInterface);

    public async ValueTask DisposeAsync()
    {
        framework.Update -= UpdateLanguage;
        await closing.CancelAsync();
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
        tracker.Dispose();
    }

    private void OnCommand(string command, string arguments)
    {
        if (Core.Overview.Commands.Resolve(arguments) == Core.Overview.CommandTarget.Settings) // R-451
        {
            OpenConfig();
        }
        else
        {
            OpenMain();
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

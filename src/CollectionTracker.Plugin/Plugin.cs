using CollectionTracker.Core.Collectibles;
using CollectionTracker.Game;
using CollectionTracker.Services;
using CollectionTracker.Ui;
using CollectionTracker.Ui.Native;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace CollectionTracker;

/// <summary>
/// Entry point. The plugin reads game state (spec P-0): it registers chat commands to open its own windows and
/// never sends commands. Exceptions asked for by the user: a local chat message (R-96) and a native window built
/// with KamiToolKit (F28, R-97), which creates its own nodes in the game's UI.
/// </summary>
public sealed class Plugin : IAsyncDalamudPlugin
{
    /// <summary>"/collection" is a native game command, hence a plugin-specific name.</summary>
    public const string CommandName = "/ctracker";

    public const string CommandAlias = "/collectiontracker";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commands;
    private readonly WindowSystem windows = new("CollectionTracker");
    private readonly OwnershipTracker tracker;
    private readonly CollectibleTracker collectibles;
    private readonly CompletionNotifier notifier;
    private readonly Notifier alerts;
    private readonly UnlockNotifier unlockNotifier;
    private readonly SearchNames names;
    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;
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
        names = new SearchNames(data, catalog, log); // F153
        var ui = new UiContext(config, Save, textures, expansionNames, () => player.IsLoaded ? player.ContentId : 0) { Gender = () => tracker.Character, NamesFor = names.For };
        L.AddCategoryNames(catalog.AchievementCategoryNames); // R-251
        L.AddCategoryNames(new Dictionary<string, string> // R-462
        {
            [Core.Collectibles.Fishing.RodCategory] = L.T(Core.Localization.Text.CategoryFishing),
            [Core.Collectibles.Fishing.SpearCategory] = L.T(Core.Localization.Text.CategorySpearfishing),
        });
        L.AddCategoryNames(catalog.CategoryNames); // R-473
        L.AddCategoryNames(Core.Collectibles.Relics.Keys.ToDictionary(k => k, k => L.T(Core.Collectibles.Relics.Label(k)!.Value))); // R-500
        L.AddCategoryNames(new Dictionary<string, string> // R-481, R-510
        {
            [Core.Collectibles.Duties.Dungeon] = L.T(Core.Localization.Text.TabDungeons),
            [Core.Collectibles.Duties.VariantDungeon] = L.T(Core.Localization.Text.DutyVariant), // R-570
            [Core.Collectibles.Duties.DeepDungeon] = L.T(Core.Localization.Text.DutyDeep),
            [Core.Collectibles.Duties.TreasureDungeon] = L.T(Core.Localization.Text.DutyTreasure), // R-1060
            [Core.Collectibles.Duties.Novice] = L.T(Core.Localization.Text.DutyNovice), // R-1401
            [Core.Collectibles.Duties.BozjaRaid] = L.T(Core.Localization.Text.RaidBozja),
            [Core.Collectibles.Duties.NormalRaid] = L.T(Core.Localization.Text.RaidNormal),
            [Core.Collectibles.Duties.AllianceRaid] = L.T(Core.Localization.Text.RaidAlliance),
            [Core.Collectibles.Duties.SavageRaid] = L.T(Core.Localization.Text.RaidSavage),
            [Core.Collectibles.Duties.NormalTrial] = L.T(Core.Localization.Text.TrialNormal),
            [Core.Collectibles.Duties.ExtremeTrial] = L.T(Core.Localization.Text.TrialExtreme),
            [Core.Collectibles.Duties.UnrealTrial] = L.T(Core.Localization.Text.TrialUnreal),
            [Core.Collectibles.Duties.UltimateRaid] = L.T(Core.Localization.Text.RaidUltimate),
            [Core.Collectibles.Duties.ChaoticRaid] = L.T(Core.Localization.Text.RaidChaotic),
            [Core.Collectibles.Weapons.Combat] = L.T(Core.Localization.Text.WeaponCombat),
            [Core.Collectibles.Weapons.Shields] = L.T(Core.Localization.Text.WeaponShields),
            [Core.Collectibles.Weapons.Crafting] = L.T(Core.Localization.Text.WeaponCrafting),
            [Core.Collectibles.Weapons.Gathering] = L.T(Core.Localization.Text.WeaponGathering),
            [Core.Collectibles.Armours.Armour] = L.T(Core.Localization.Text.ArmourPieces), // R-642
            [Core.Collectibles.Armours.Accessories] = L.T(Core.Localization.Text.ArmourAccessories),
            [Core.Collectibles.Fates.Fate] = L.T(Core.Localization.Text.CategoryFate), // R-696
            [MiscItems.Item] = L.T(Core.Localization.Text.CategoryItem), // R-723
            [MiscItems.Obsolete] = L.T(Core.Localization.Text.CategoryObsolete),
            [Core.Collectibles.Fishing.OtherCategory] = L.T(Core.Localization.Text.CatchOther), // R-755
            [Emotes.Base] = L.T(Core.Localization.Text.FrameFree), // R-1358
            [Crafting.Log] = L.T(Core.Localization.Text.CraftLog),
            [Crafting.Master] = L.T(Core.Localization.Text.CraftMaster),
            [Crafting.Cosmic] = L.T(Core.Localization.Text.CraftCosmic),
            [Crafting.Collectable] = L.T(Core.Localization.Text.CraftCollectable),
            [Crafting.Other] = L.T(Core.Localization.Text.CraftOther),
        });
        L.AddCategoryNames(Core.Collectibles.Monsters.Labels.ToDictionary(k => k.Key, k => L.T(k.Value))); // R-761
        L.AddCategoryNames(Core.Collectibles.Voyages.Labels.Concat(GameEvents.Labels).ToDictionary(k => k.Key, k => L.T(k.Value))); // F130, F131
        L.AddCategoryNames(new Dictionary<string, string> { [Areas.Diadem] = AreaReader.DiademName(data) }); // R-1180
        L.AddCategoryNames(Core.Collectibles.Npcs.Labels.ToDictionary(k => k.Key, k => L.T(k.Value))); // R-1101

        uint? StyleOf(uint item) => catalog.FacewearStyleOfItem.TryGetValue(item, out var style) ? style : null;

        var relicStages = catalog.Weapons.Lines.Concat(catalog.Tools.Lines).SelectMany(l => l.Stages).ToHashSet();
        var cardSources = EmbeddedSources.Load(log, EmbeddedSources.Cards, L.Suffix);
        var cardPlaces = Task.Run(() => CardPlaces.Load(data, catalog.UnlockItems, cardSources)); // R-757: ready before the first page
        var cards = CardReader.Load(data); // F78
        var cardOfItem = catalog.UnlockItems.Where(u => u.Key.Kind == CollectibleKind.TripleTriadCard && u.Value != 0).GroupBy(u => u.Value, u => u.Key.Id).ToDictionary(g => g.Key, g => g.First());
        var packs = Cards.Packs(catalog.Origins.Supplement.Containers, cardOfItem.GetValueOrDefault); // R-826
        Func<uint, bool>? DoneLogs() => ui.Follows(Core.Overview.Sections.Of(CollectibleKind.HuntingLog)) ? collectibles.UnlockTest(CollectibleKind.HuntingLog) : null; // R-1417
        Func<uint, bool>? OwnedCurrents() => ui.Follows(Core.Overview.Sections.Of(CollectibleKind.AetherCurrent)) ? collectibles.UnlockTest(CollectibleKind.AetherCurrent) : null; // R-1407
        Func<uint, bool>? OwnedCards() => ui.Follows(Core.Overview.Sections.Of(CollectibleKind.TripleTriadCard)) ? collectibles.UnlockTest(CollectibleKind.TripleTriadCard) : null; // R-922
        Func<uint, bool>? OfQuests(Func<uint, bool>? test) => ui.Follows(Core.Overview.Sections.Of(CollectibleKind.Quest)) ? test : null;
        var epic = new EpicProgress(catalog, collectibles, ui); // F93
        var spoilers = new SpoilerGuard(data, catalog, collectibles, ui, epic, () => mainWindow!.Tabs); // F92
        var rules = new GlobalRules(catalog, metadata, collectibles, epic, ui); // F109, F110
        QuestCards? questCards = null; // made after the tabs, which ask it for the coffers
        DetailCards? sheets = null; // so are the sheets, asked for the maps and the zones
        var baseEmotes = data.GetExcelSheet<Lumina.Excel.Sheets.Emote>().Where(GameDataCatalog.IsBase).Select(e => e.RowId).ToHashSet(); // R-1358
        int StateVersion() => HashCode.Combine(collectibles.Version, tracker.Version, ui.TrackingVersion, spoilers.Version, config.QuestStateText, config.CompactHeads, config.HideDescriptions, HashCode.Combine(config.OppositeGender, tracker.Character));
        var wornBy = catalog.Sets.ToDictionary(s => s.SetId, s => s.Pieces.Select(p => p.Restriction).ToList());
        bool LeavesOut(uint item) => config.OppositeGender == Core.Outfits.OppositeGenderPolicy.Exclude
            && Core.Outfits.GenderRules.IsForOther(wornBy.GetValueOrDefault(item) ?? [catalog.Properties.GetValueOrDefault(item).Restriction], tracker.Character); // R-1425
        (int Owned, int Total)? Held(CollectibleKind kind, uint id) // R-1201, R-826, R-1364
            => Cards.Count(packs.GetValueOrDefault(id), OwnedCards()) ?? (kind == CollectibleKind.TreasureMap ? sheets?.HuntCount(id) : questCards?.OpenedOf(id));
        string? NoteOf(CollectibleKind kind, uint id)
            => kind == CollectibleKind.AetherCurrent ? sheets?.CurrentCount(id) is { } currents ? $"{currents.Owned} / {currents.Total}" : null // R-1405
                : Areas.Kinds.Contains(kind) ? sheets?.AreaCount(kind, id) is { } area ? $"{area.Owned} / {area.Total}" : null // R-1367
                : Held(kind, id) is { } held ? L.F(packs.ContainsKey(id) ? Core.Localization.Text.PackCount : Core.Localization.Text.ContentsCount, held.Owned, held.Total) : null;
        CollectibleTab Tab(
            CollectibleKind kind, Core.Sources.SourceMetadata sources, IReadOnlyDictionary<uint, string> kindPatches, Func<Collectible, string>? nameOf = null,
            IReadOnlyList<Core.Overview.Facet>? facets = null)
        {
            Func<uint, uint> itemOf = kind switch
            {
                CollectibleKind.Fish => id => catalog.Fish.Items.GetValueOrDefault(id), // R-467: a fish is its item
                CollectibleKind.Craft => id => catalog.Crafts.Items.GetValueOrDefault(id), // R-656
                CollectibleKind.Weapon or CollectibleKind.Tool or CollectibleKind.Armour => id => id, // R-501: so is a weapon
                _ when MiscItems.Kinds.Contains(kind) => id => id, // R-722
                _ => UnlockItemsOf(kind), // R-302
            };
            return new(
                kind, catalog.Collectibles[kind], sources, kindPatches, collectibles, ui, tracker, ItemName)
            {
                Global = rules,
                ItemOf = itemOf,
                PropertiesOf = id => catalog.Properties.TryGetValue(itemOf(id), out var known) ? known : null, // R-911
                Stats = kind is CollectibleKind.Weapon or CollectibleKind.Tool or CollectibleKind.Armour or CollectibleKind.Vessel ? catalog.Stats.Known : [], // R-980
                StatsOf = id => catalog.Stats.Values.GetValueOrDefault(itemOf(id)) ?? [],
                Duties = kind switch
                {
                    CollectibleKind.Dungeon => catalog.Dungeons.Details,
                    CollectibleKind.Raid => catalog.Raids.Details,
                    CollectibleKind.Trial => catalog.Trials.Details,
                    _ when Areas.Kinds.Contains(kind) => catalog.Areas[kind].Duties, // R-1181
                    _ => new Dictionary<uint, Core.Collectibles.DutyRow>(),
                }, // F53
                FacetList = [.. facets ?? [], .. Core.Overview.ItemFilters.Build(catalog.Collectibles[kind].Select(c => c.Id), itemOf, catalog.Properties, catalog.Waters, L.Language, Core.Overview.ColumnChoices.Gear(kind))], // R-474, R-884
                Note = kind == CollectibleKind.AetherCurrent || MiscItems.Kinds.Contains(kind) || Areas.Kinds.Contains(kind) ? id => NoteOf(kind, id) : null,
                NoteVersion = kind is CollectibleKind.AetherCurrent or CollectibleKind.Event || MiscItems.Kinds.Contains(kind) || Areas.Kinds.Contains(kind) ? StateVersion : null,
                Holds = kind == CollectibleKind.Event ? id => sheets?.EventState(id) : MiscItems.Kinds.Contains(kind) ? id => CraftRecipes.IsWhole(Held(kind, id)) ? Core.Overview.RowStatus.Owned : null : null, // R-1364, R-1430
                Lines = kind switch { CollectibleKind.Weapon => catalog.Weapons.Lines, CollectibleKind.Tool => catalog.Tools.Lines, CollectibleKind.Armour => catalog.Armours.Lines, _ => [] }, // R-505
                Counted = kind switch
                {
                    CollectibleKind.Quest => collectibles.QuestCounted, // R-564
                    CollectibleKind.Emote => id => !baseEmotes.Contains(id), // R-1358
                    CollectibleKind.Dungeon => id => catalog.Dungeons.Details.GetValueOrDefault(id) is not { } duty || Core.Collectibles.Duties.Counted(duty), // R-571
                    _ => null,
                },
                QuestLine = id => spoilers.HidesQuest(id) ? null : catalog.Quests.LineOf(id), // R-612, R-934
                PlaceOf = id => ShownPlace((kind == CollectibleKind.TripleTriadCard ? cardPlaces.GetAwaiter().GetResult().GetValueOrDefault(id) : null) ?? catalog.Places.GetValueOrDefault((kind, id)) ?? sources.For(id).Select(s => s.Place).FirstOrDefault(p => p is not null)), // R-699, R-706, R-935
                SourcePlaces = kind == CollectibleKind.Quest ? catalog.Quests.SourcePlaces : null, // R-600
                Listed = kind == CollectibleKind.Quest ? collectibles.QuestPossible : null, // R-582
                TypeOf = kind switch { CollectibleKind.Armour => catalog.Armours.Types.GetValueOrDefault, CollectibleKind.Craft => catalog.Crafts.Jobs.GetValueOrDefault, _ => catalog.Misc.GetValueOrDefault(kind) is { } items ? items.Types.GetValueOrDefault : null }, // R-641, R-654, R-721
                TypeColumn = kind == CollectibleKind.Craft ? Core.Overview.FacetBuilder.JobFacet : Core.Overview.FacetBuilder.TypeFacet,
                Tracked = kind switch { CollectibleKind.Craft => Crafting.IsTracked, CollectibleKind.Fish => Core.Collectibles.Fishing.IsLogged, _ => Core.Collectibles.Fates.HasState(kind) ? null : _ => false }, // R-652, R-697, R-721
                Sets = kind == CollectibleKind.Armour ? catalog.Armours.Sets : new Dictionary<uint, uint>(), // R-644
                InTotal = kind == CollectibleKind.HuntingLog ? id => catalog.HuntingLogs.Details.GetValueOrDefault(id) is not { Company: true } /* R-1415 */ : kind is CollectibleKind.Quest or CollectibleKind.Armour ? _ => false : kind is CollectibleKind.Weapon or CollectibleKind.Tool ? relicStages.Contains : _ => true, // R-507
                NameOf = nameOf ?? (c => c.Name),
            };
        }

        QuestPlace? ShownPlace(QuestPlace? place) => spoilers.Hides(place) ? null : place;

        Func<uint, uint> UnlockItemsOf(CollectibleKind kind)
        {
            var items = new Dictionary<uint, uint>();
            foreach (var item in catalog.Collectibles[kind])
            {
                if (item.Variants.Select(v => catalog.UnlockItems.GetValueOrDefault((kind, v))).FirstOrDefault(i => i != 0) is var found and not 0)
                {
                    items[item.Id] = found;
                }
            }

            return id => items.GetValueOrDefault(id);
        }

        var zones = new ZoneNames(data);
        CollectibleTab Embedded(CollectibleKind kind, string file, IReadOnlyList<Core.Overview.Facet>? facets = null)
            => Tab(kind, zones.Locate(EmbeddedSources.Load(log, file, L.Suffix)), EmbeddedSources.PatchesOf(patches, file), null, facets); // R-706
        var facewearSources = EmbeddedSources.Load(log, EmbeddedSources.Facewear, L.Suffix).Remap(StyleOf); // R-174
        var facewearPatches = Core.Overview.PatchTable.Remap(EmbeddedSources.PatchesOf(patches, EmbeddedSources.Facewear), StyleOf); // R-201

        var outfitView = new OutfitView(catalog, metadata, EmbeddedSources.PatchesOf(patches, EmbeddedSources.Outfits), tracker, ui) { Global = rules };
        notifier.Counts = outfitView.Counts; // R-1121
        CollectibleTab[] tabs =
        [
            Embedded(CollectibleKind.Minion, EmbeddedSources.Minions, SheetFacets.Minions(data)),
            Embedded(CollectibleKind.Mount, EmbeddedSources.Mounts, SheetFacets.Mounts(data)),
            Embedded(CollectibleKind.TripleTriadCard, EmbeddedSources.Cards, [Cards.Types(cards.Values, L.T(Core.Localization.Text.CardNormal)), .. Cards.Values(cards.Values)]),
            Tab(CollectibleKind.Emote, Emotes.WithBase(zones.Locate(EmbeddedSources.Load(log, EmbeddedSources.Emotes, L.Suffix)), baseEmotes), EmbeddedSources.PatchesOf(patches, EmbeddedSources.Emotes)), // R-1358
            Embedded(CollectibleKind.Hairstyle, EmbeddedSources.Hairstyles),
            Embedded(CollectibleKind.Orchestrion, EmbeddedSources.Orchestrion),
            Tab(CollectibleKind.PortraitFrame, catalog.FrameSources, new Dictionary<uint, string>()),
            Embedded(CollectibleKind.FashionAccessory, EmbeddedSources.FashionAccessories),
            Tab(CollectibleKind.Facewear, facewearSources, facewearPatches),
            Embedded(CollectibleKind.BlueMagic, EmbeddedSources.BlueMagic),
            Embedded(CollectibleKind.Beast, EmbeddedSources.Beasts, SheetFacets.Beasts(data)),
            Tab(CollectibleKind.Achievement, catalog.AchievementSources, EmbeddedSources.PatchesOf(patches, EmbeddedSources.Achievements)),
            Tab(CollectibleKind.Title, catalog.Titles.Sources, Core.Collectibles.Titles.Patches(catalog.Titles, EmbeddedSources.PatchesOf(patches, EmbeddedSources.Achievements)),
                c => Core.Collectibles.Titles.NameFor(catalog.Titles, c.Id, tracker.Character) ?? c.Name), // F29, R-295
            Tab(CollectibleKind.Fish, catalog.Fish.Sources, catalog.Fish.Patches, null, catalog.Fish.Facets), // F43
            Tab(CollectibleKind.Vista, catalog.Vistas.Sources, catalog.Vistas.Patches, null, catalog.Vistas.Facets),
            Tab(CollectibleKind.HuntingLog, catalog.HuntingLogs.Sources, catalog.HuntingLogs.Patches, null, catalog.HuntingLogs.Facets), // F149
            Tab(CollectibleKind.AetherCurrent, catalog.Currents.Sources, catalog.Currents.Patches, null, catalog.Currents.Facets), // F147
            Embedded(CollectibleKind.Barding, EmbeddedSources.Bardings, SheetFacets.Bardings(data)), // F44
            Tab(CollectibleKind.Leve, catalog.Leves.Sources, catalog.Leves.Patches, null, catalog.Leves.Facets),
            Tab(CollectibleKind.Dungeon, catalog.Dungeons.Sources, catalog.Dungeons.Patches, null, catalog.Dungeons.Facets), // F45
            Tab(CollectibleKind.Trial, catalog.Trials.Sources, catalog.Trials.Patches, null, catalog.Trials.Facets), // F50
            Tab(CollectibleKind.Raid, catalog.Raids.Sources, catalog.Raids.Patches, null, catalog.Raids.Facets),
            Tab(CollectibleKind.Quest, catalog.Quests.Sources, catalog.Quests.Patches, null, [.. catalog.Quests.Facets, QuestFactsReader.Rewards(data, catalog)]), // F52
            Tab(CollectibleKind.Weapon, catalog.Weapons.Sources, catalog.Weapons.Patches, null, catalog.Weapons.Facets), // F47
            Tab(CollectibleKind.Tool, catalog.Tools.Sources, catalog.Tools.Patches, null, catalog.Tools.Facets),
            Tab(CollectibleKind.Armour, catalog.Armours.Sources, catalog.Armours.Patches, null, catalog.Armours.Facets), // F59
            Tab(CollectibleKind.Craft, catalog.Crafts.Sources, catalog.Crafts.Patches, null, catalog.Crafts.Facets), // F60
            Tab(CollectibleKind.Voyage, catalog.Voyages.Sources, new Dictionary<uint, string>(), null, catalog.Voyages.Facets), // F130
            Tab(CollectibleKind.Event, catalog.Events.Sources, new Dictionary<uint, string>(), null, catalog.Events.Facets), // F131
            Tab(CollectibleKind.Fate, catalog.Fates.Sources, catalog.Fates.Patches, null, catalog.Fates.Facets), // F65
            Tab(CollectibleKind.Monster, catalog.Monsters.Sources, catalog.Monsters.Patches, null, catalog.Monsters.Facets), // F74
            Tab(CollectibleKind.Npc, catalog.Npcs.Sources, catalog.Npcs.Patches, null, catalog.Npcs.Facets), // F108
            Tab(CollectibleKind.Memento, Core.Sources.SourceMetadata.Empty, new Dictionary<uint, string>()), // F148
            .. Areas.Kinds.Select(k => Tab(k, catalog.Areas[k].Sources, catalog.Areas[k].Patches, null, catalog.Areas[k].Facets)), // F116
            .. MiscItems.Kinds.Select(k => Tab(k, catalog.Misc[k].Sources, new Dictionary<uint, string>(), null, k == CollectibleKind.Gardening ? [.. catalog.Misc[k].Facets, Harvest()] : catalog.Misc[k].Facets)), // F68, R-1363
        ];
        Core.Overview.Facet Harvest() => Gardens.Harvest(
            catalog.Collectibles[CollectibleKind.Gardening].Select(c => c.Id), catalog.Origins.Supplement.Garden, i => items.TryGetRow(i, out var item) ? (item.Name.ExtractText(), item.Icon) : null);
        var defaultOrder = Core.Overview.Sections.DefaultOrder.ToList(); // R-530
        mainWindow = new MainWindow(ui, outfitView, [.. tabs.OrderBy(t => defaultOrder.IndexOf(t.Section))]);
        configWindow = new ConfigWindow(config, Save);
        unlockNotifier = new UnlockNotifier(framework, mainWindow.Tabs, alerts, player); // R-424
        questCards = new QuestCards(data, catalog, mainWindow.Tabs, collectibles) { Outfits = outfitView, LeavesOut = LeavesOut }; // F58
        var questMap = new QuestMap(gameGui); // R-626
        var craftState = new CraftState(player, unlocks); // F67
        var details = new DetailCards(data, catalog, questCards, craftState) { Say = text => evaluator.Evaluate(text).ExtractText(), Packs = packs, OwnedCards = OwnedCards, OwnedCurrents = OwnedCurrents, DoneLogs = DoneLogs, LogProgress = () => collectibles.HuntingLogs, HidesQuest = spoilers.HidesQuest, Outfits = outfitView, Notice = () => config.ScheduleNotice, HiddenVersion = () => spoilers.Version, CompactHeads = () => config.CompactHeads, Told = spoilers.Page, StateVersion = StateVersion }; // R-693
        sheets = details;
        nativeUi = new NativeUi(new NativeSources(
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
            Spoilers = spoilers, // F92
            Epic = epic, // F93
            Chain = id => spoilers.Chain(Core.Collectibles.Quests.Chain(
                catalog.Quests.Graph, id, OfQuests(collectibles.UnlockTest(CollectibleKind.Quest)), OfQuests(collectibles.AvailableTest(CollectibleKind.Quest)), L.Language, collectibles.QuestPossible)), // R-565
            QuestCard = id => spoilers.Card(id, questCards.For(id)) is { } sheet ? sheet with { Rows = QuestTints.Apply(sheet.Rows, !config.QuestStateText) } : null, // R-1172
            Details = page => QuestTints.Apply(page.Kind == InfoKind.Sources ? Core.Overview.Spoilers.WithoutSomeMasked(spoilers.Page(details.For(page))) /* R-1337 */ : details.OmitsHidden(page) ? Core.Overview.Spoilers.WithoutMasked(spoilers.Page(details.For(page))) : spoilers.Page(details.For(page)), !config.QuestStateText), // R-1297
            PageOf = details.PageOf, // R-736
            ButtonsOf = details.ButtonsOf, // R-740, R-751
            OriginsOf = details.OriginsOf, // R-990
            OutfitSources = entry => spoilers.Page(details.OutfitRows(entry.Set, entry.Sources, id => spoilers.Ways(details.OriginsOf(id)))), // R-1382
            TabOf = questCards.TabOf, // R-725, R-770
            ShowsIds = () => keys[VirtualKey.CONTROL] || keys[VirtualKey.MENU] || keys[VirtualKey.SHIFT], // R-1381
            HidesDescriptions = () => config.HideDescriptions, // R-1344
            Title = details.Title, // R-770
            RollOf = details.RollOf, // R-1435
            TextOf = page => details.TextOf(page) is { } told && spoilers.Page([told with { Inside = page }])[0] is var shown && shown.Value != Core.Overview.Spoilers.Mask ? shown : null, // R-1339
            CardOf = image => cards.GetValueOrDefault(image - Ui.Native.PreviewAddon.FirstCard), // R-800
            RecipeFor = details.RecipeFor, // R-792
            Fixed = page => QuestTints.Apply(spoilers.Page(details.Fixed(page)), !config.QuestStateText && page.Kind != InfoKind.Event), // R-774, R-1370: « En cours » stays in words
            StockVersion = () => craftState.Version, // R-711
            HoursOf = details.HoursOf, // R-1137
            ShowOnMap = questMap.Show,
            MapImage = MapPlaces.Images(data, textures), // R-1191
            UnlockVersion = StateVersion,
        }); // F28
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
        commands.AddHandler(CommandAlias, new CommandInfo(OnCommand) { ShowInHelp = false });
    }

    /// <summary>F28: KamiToolKit is initialized here, as its documentation requires.</summary>
    public Task LoadAsync(CancellationToken cancellationToken) => nativeUi.InitializeAsync(pluginInterface);

    public async ValueTask DisposeAsync()
    {
        commands.RemoveHandler(CommandAlias);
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
        names.Dispose();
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

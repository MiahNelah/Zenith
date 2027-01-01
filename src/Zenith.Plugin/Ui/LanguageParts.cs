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

namespace Zenith.Ui;

/// <summary>Everything that is told in one language: the tabs, what is hidden from them, and the sheets. Made once for the client's.</summary>
internal sealed class LanguageParts
{
    private readonly Func<NativeSources, NativeSources> fill;
    private readonly Func<uint, AreaLines?> linesOf; // R-1449
    private readonly DetailCards details;
    private readonly Task<Dictionary<uint, QuestPlace>> cardPlaces; // R-1483: the same in every language

    public LanguageParts(
        IDataManager data, GameDataCatalog catalog, Core.Sources.SourceMetadata metadata, IReadOnlyDictionary<string, IReadOnlyDictionary<uint, string>> patches,
        Configuration config, UiContext ui, OwnershipTracker tracker, CollectibleTracker collectibles, EpicProgress epic, CraftState craftState, ISeStringEvaluator evaluator, IPluginLog log, LanguageParts? client = null, Lazy<Core.Localization.Phrases>? phrases = null)
    {
        var suffix = L.SuffixOf(L.Of(data.Language)); // R-1491: the texts in this language, the labels in the client's
        var items = data.GetExcelSheet<Lumina.Excel.Sheets.Item>();
        string ItemName(uint id) => items.TryGetRow(id, out var item) ? item.Name.ExtractText() : $"#{id}";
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
        var cardSources = EmbeddedSources.Load(log, EmbeddedSources.Cards, suffix);
        cardPlaces = client?.cardPlaces ?? Task.Run(() => CardPlaces.Load(data, catalog.UnlockItems, cardSources)); // R-757: ready before the first page
        var cards = CardReader.Load(data); // F78
        var cardOfItem = catalog.UnlockItems.Where(u => u.Key.Kind == CollectibleKind.TripleTriadCard && u.Value != 0).GroupBy(u => u.Value, u => u.Key.Id).ToDictionary(g => g.Key, g => g.First());
        var packs = Cards.Packs(catalog.Origins.Supplement.Containers, cardOfItem.GetValueOrDefault); // R-826
        Func<uint, bool>? DoneLogs() => ui.Follows(Core.Overview.Sections.Of(CollectibleKind.HuntingLog)) ? collectibles.UnlockTest(CollectibleKind.HuntingLog) : null; // R-1417
        Func<uint, bool>? OwnedCurrents() => ui.Follows(Core.Overview.Sections.Of(CollectibleKind.AetherCurrent)) ? collectibles.UnlockTest(CollectibleKind.AetherCurrent) : null; // R-1407
        Func<uint, bool>? OwnedCards() => ui.Follows(Core.Overview.Sections.Of(CollectibleKind.TripleTriadCard)) ? collectibles.UnlockTest(CollectibleKind.TripleTriadCard) : null; // R-922
        Func<uint, bool>? OfQuests(Func<uint, bool>? test) => ui.Follows(Core.Overview.Sections.Of(CollectibleKind.Quest)) ? test : null;
        IReadOnlyList<CollectibleTab> ordered = []; // made below
        var spoilers = new SpoilerGuard(data, catalog, collectibles, ui, epic, () => ordered); // F92
        var rules = new GlobalRules(catalog, metadata, collectibles, epic, ui); // F109, F110
        QuestCards? questCards = null; // made after the tabs, which ask it for the coffers
        DetailCards? sheets = null; // so are the sheets, asked for the maps and the zones
        var baseEmotes = data.GetExcelSheet<Lumina.Excel.Sheets.Emote>().Where(GameDataCatalog.IsBase).Select(e => e.RowId).ToHashSet(); // R-1358
        int StateVersion() => HashCode.Combine(collectibles.Version, tracker.Version, ui.TrackingVersion, spoilers.Version, config.QuestStateText, config.CompactHeads, config.HideDescriptions, HashCode.Combine(config.OppositeGender, tracker.Character, ui.Exclusion /* R-1894 */, collectibles.AchievementListLoaded /* R-1891 */));
        var wornBy = catalog.Sets.ToDictionary(s => s.SetId, s => s.Pieces.Select(p => p.Restriction).ToList());
        bool LeavesOut(uint item) => config.OppositeGender == Core.Outfits.OppositeGenderPolicy.Exclude
            && Core.Outfits.GenderRules.IsForOther(wornBy.GetValueOrDefault(item) ?? [catalog.Properties.GetValueOrDefault(item).Restriction], tracker.Character); // R-1425
        (int Owned, int Total)? Held(CollectibleKind kind, uint id) // R-1201, R-826, R-1364
            => Cards.Count(packs.GetValueOrDefault(id), OwnedCards()) ?? (kind == CollectibleKind.TreasureMap ? sheets?.HuntCount(id) : questCards?.OpenedOf(id));
        string? NoteOf(CollectibleKind kind, uint id)
            => kind == CollectibleKind.Job ? sheets?.JobNote(id) // R-1561
                : Standings.IsRanked(kind) ? sheets?.StandingNote(kind, id) // R-1540
                : kind == CollectibleKind.AetherCurrent ? sheets?.CurrentCount(id) is { } currents ? $"{currents.Owned} / {currents.Total}" : null // R-1405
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
                    CollectibleKind.Instance => catalog.AllDuties.Details,
                    CollectibleKind.Dungeon => catalog.Dungeons.Details,
                    CollectibleKind.VariantDungeon => catalog.VariantDungeons.Details, // F188
                    CollectibleKind.DeepDungeon => catalog.DeepDungeons.Details,
                    CollectibleKind.TreasureDungeon => catalog.TreasureDungeons.Details, // F232
                    CollectibleKind.Raid => catalog.Raids.Details,
                    CollectibleKind.AllianceRaid => catalog.AllianceRaids.Details, // F184
                    CollectibleKind.Trial => catalog.Trials.Details,
                    _ when Areas.Kinds.Contains(kind) => catalog.Areas[kind].Duties, // R-1181
                    _ => new Dictionary<uint, Core.Collectibles.DutyRow>(),
                }, // F53
                FacetList = client is not null ? [] /* only the lists have filters */ : [.. facets ?? [], .. Core.Overview.ItemFilters.Build(catalog.Collectibles[kind].Select(c => c.Id), itemOf, catalog.Properties, catalog.Waters, L.Language, Core.Overview.ColumnChoices.Gear(kind))], // R-474, R-884
                Note = Standings.IsRanked(kind) || kind == CollectibleKind.AetherCurrent || MiscItems.Kinds.Contains(kind) || Areas.Kinds.Contains(kind) ? id => NoteOf(kind, id) : null,
                NoteVersion = kind == CollectibleKind.PortraitKit ? () => HashCode.Combine(StateVersion(), craftState.Version) /* R-1634 */ : Standings.IsRanked(kind) || kind is CollectibleKind.AetherCurrent or CollectibleKind.Event || MiscItems.Kinds.Contains(kind) || Areas.Kinds.Contains(kind) ? StateVersion : null,
                Holds = kind == CollectibleKind.Event ? id => sheets?.EventState(id) : kind == CollectibleKind.PortraitKit ? id => questCards?.KitState(id) /* R-1634 */ : MiscItems.Kinds.Contains(kind) ? id => CraftRecipes.IsWhole(Held(kind, id)) ? Core.Overview.RowStatus.Owned : null : null, // R-1364, R-1430
                Lines = kind switch { CollectibleKind.Weapon => catalog.Weapons.Lines, CollectibleKind.Tool => catalog.Tools.Lines, CollectibleKind.Armour => catalog.Armours.Lines, _ => [] }, // R-505
                Counted = kind switch
                {
                    CollectibleKind.Quest => collectibles.QuestCounted, // R-564
                    CollectibleKind.Emote => id => !baseEmotes.Contains(id), // R-1358
                    CollectibleKind.Job => collectibles.CountsJob, // R-1563
                    CollectibleKind.Instance or CollectibleKind.Dungeon or CollectibleKind.DeepDungeon or CollectibleKind.TreasureDungeon => id => catalog.AllDuties.Details.GetValueOrDefault(id) is not { } duty || Core.Collectibles.Duties.Counted(duty), // R-571
                    _ => null,
                },
                QuestLine = id => spoilers.HidesQuest(id) ? null : catalog.Quests.LineOf(id), // R-612, R-934
                PlaceOf = id => ShownPlace((kind == CollectibleKind.TripleTriadCard ? cardPlaces.GetAwaiter().GetResult().GetValueOrDefault(id) : null) ?? catalog.Places.GetValueOrDefault((kind, id)) ?? sources.For(id).Select(s => s.Place).FirstOrDefault(p => p is not null)), // R-699, R-706, R-935
                SourcePlaces = kind == CollectibleKind.Quest ? catalog.Quests.SourcePlaces : null, // R-600
                Listed = kind == CollectibleKind.Quest ? collectibles.QuestPossible : null, // R-582
                Gone = kind == CollectibleKind.Quest ? collectibles.QuestGone : null, // R-1451
                TypeOf = kind switch { CollectibleKind.Armour => catalog.Armours.Types.GetValueOrDefault, CollectibleKind.Craft => catalog.Crafts.Jobs.GetValueOrDefault, _ => catalog.Misc.GetValueOrDefault(kind) is { } items ? items.Types.GetValueOrDefault : null }, // R-641, R-654, R-721
                TypeColumn = kind == CollectibleKind.Craft ? Core.Overview.FacetBuilder.JobFacet : Core.Overview.FacetBuilder.TypeFacet,
                Tracked = kind switch { CollectibleKind.Craft => Crafting.IsTracked, CollectibleKind.Fish => Core.Collectibles.Fishing.IsLogged, _ => Core.Collectibles.Fates.HasState(kind) ? null : _ => false }, // R-652, R-697, R-721
                Sets = kind == CollectibleKind.Armour ? catalog.Armours.Sets : new Dictionary<uint, uint>(), // R-644
                InTotal = kind == CollectibleKind.HuntingLog ? id => catalog.HuntingLogs.Details.GetValueOrDefault(id) is not { Company: true } /* R-1415 */ : kind is CollectibleKind.Quest or CollectibleKind.Armour || Core.Collectibles.Duties.Repeats(kind) /* R-1571 */ ? _ => false : kind is CollectibleKind.Weapon or CollectibleKind.Tool ? relicStages.Contains : _ => true, // R-507
                NameOf = nameOf ?? (c => phrases?.Value.Line(kind, c.Id, c.Name) ?? c.Name),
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
        IReadOnlyList<Core.Overview.Facet> Filters(Func<IDataManager, IReadOnlyList<Core.Overview.Facet>> read) => client is null ? read(data) : [];
        CollectibleTab Embedded(CollectibleKind kind, string file, IReadOnlyList<Core.Overview.Facet>? facets = null)
            => Tab(kind, zones.Locate(EmbeddedSources.Load(log, file, suffix)), EmbeddedSources.PatchesOf(patches, file), null, facets); // R-706
        var facewearSources = EmbeddedSources.Load(log, EmbeddedSources.Facewear, suffix).Remap(StyleOf); // R-174
        var facewearPatches = Core.Overview.PatchTable.Remap(EmbeddedSources.PatchesOf(patches, EmbeddedSources.Facewear), StyleOf); // R-201

        var outfitView = new OutfitView(catalog, metadata, EmbeddedSources.PatchesOf(patches, EmbeddedSources.Outfits), tracker, ui) { Global = rules };
        CollectibleTab[] tabs =
        [
            Embedded(CollectibleKind.Minion, EmbeddedSources.Minions, Filters(SheetFacets.Minions)),
            Embedded(CollectibleKind.Mount, EmbeddedSources.Mounts, Filters(SheetFacets.Mounts)),
            Embedded(CollectibleKind.TripleTriadCard, EmbeddedSources.Cards, [Cards.Types(cards.Values, L.T(Core.Localization.Text.CardNormal)), .. Cards.Values(cards.Values)]),
            Tab(CollectibleKind.Emote, Emotes.WithBase(zones.Locate(EmbeddedSources.Load(log, EmbeddedSources.Emotes, suffix)), baseEmotes), EmbeddedSources.PatchesOf(patches, EmbeddedSources.Emotes)), // R-1358
            Embedded(CollectibleKind.Hairstyle, EmbeddedSources.Hairstyles),
            Embedded(CollectibleKind.Orchestrion, EmbeddedSources.Orchestrion),
            Tab(CollectibleKind.PortraitFrame, catalog.FrameSources, new Dictionary<uint, string>()),
            Embedded(CollectibleKind.FashionAccessory, EmbeddedSources.FashionAccessories),
            Tab(CollectibleKind.Facewear, facewearSources, facewearPatches),
            Embedded(CollectibleKind.BlueMagic, EmbeddedSources.BlueMagic),
            Embedded(CollectibleKind.Beast, EmbeddedSources.Beasts, Filters(SheetFacets.Beasts)),
            Tab(CollectibleKind.Achievement, catalog.AchievementSources, EmbeddedSources.PatchesOf(patches, EmbeddedSources.Achievements)),
            Tab(CollectibleKind.Title, catalog.Titles.Sources, Core.Collectibles.Titles.Patches(catalog.Titles, EmbeddedSources.PatchesOf(patches, EmbeddedSources.Achievements)),
                c => Core.Collectibles.Titles.NameFor(catalog.Titles, c.Id, tracker.Character) ?? c.Name), // F29, R-295
            Tab(CollectibleKind.Fish, catalog.Fish.Sources, catalog.Fish.Patches, null, catalog.Fish.Facets), // F43
            Tab(CollectibleKind.Vista, catalog.Vistas.Sources, catalog.Vistas.Patches, null, catalog.Vistas.Facets),
            Tab(CollectibleKind.HuntingLog, catalog.HuntingLogs.Sources, catalog.HuntingLogs.Patches, null, catalog.HuntingLogs.Facets), // F149
            .. catalog.Standings.Select(s => Tab(s.Key, s.Value.Sources, s.Value.Patches, null, s.Value.Facets)), // F164
            Tab(CollectibleKind.Job, catalog.Jobs.Sources, new Dictionary<uint, string>(), null, catalog.Jobs.Facets), // F166
            Tab(CollectibleKind.AetherCurrent, catalog.Currents.Sources, catalog.Currents.Patches, null, catalog.Currents.Facets), // F147
            Embedded(CollectibleKind.Barding, EmbeddedSources.Bardings, Filters(SheetFacets.Bardings)), // F44
            Tab(CollectibleKind.Leve, catalog.Leves.Sources, catalog.Leves.Patches, null, catalog.Leves.Facets),
            Tab(CollectibleKind.Instance, catalog.AllDuties.Sources, catalog.AllDuties.Patches, null, catalog.AllDuties.Facets), // F167
            Tab(CollectibleKind.Dungeon, catalog.Dungeons.Sources, catalog.Dungeons.Patches, null, catalog.Dungeons.Facets), // F45
            Tab(CollectibleKind.VariantDungeon, catalog.VariantDungeons.Sources, catalog.VariantDungeons.Patches, null, catalog.VariantDungeons.Facets), // F188
            Tab(CollectibleKind.DeepDungeon, catalog.DeepDungeons.Sources, catalog.DeepDungeons.Patches, null, catalog.DeepDungeons.Facets),
            Tab(CollectibleKind.TreasureDungeon, catalog.TreasureDungeons.Sources, catalog.TreasureDungeons.Patches, null, catalog.TreasureDungeons.Facets), // F232
            Tab(CollectibleKind.Trial, catalog.Trials.Sources, catalog.Trials.Patches, null, catalog.Trials.Facets), // F50
            Tab(CollectibleKind.Raid, catalog.Raids.Sources, catalog.Raids.Patches, null, catalog.Raids.Facets),
            Tab(CollectibleKind.AllianceRaid, catalog.AllianceRaids.Sources, catalog.AllianceRaids.Patches, null, catalog.AllianceRaids.Facets), // F184
            Tab(CollectibleKind.Quest, catalog.Quests.Sources, catalog.Quests.Patches, null, [.. catalog.Quests.Facets, .. Filters(d => [QuestFactsReader.Rewards(d, catalog)])]), // F52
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
            .. MiscItems.Kinds.Select(k => Tab(k, catalog.Misc[k].Sources, new Dictionary<uint, string>(), null, k == CollectibleKind.Gardening ? [.. catalog.Misc[k].Facets, .. Filters(_ => [Harvest()])] : catalog.Misc[k].Facets)), // F68, R-1363
        ];
        Core.Overview.Facet Harvest() => Gardens.Harvest(
            catalog.Collectibles[CollectibleKind.Gardening].Select(c => c.Id), catalog.Origins.Supplement.Garden, i => items.TryGetRow(i, out var item) ? (item.Name.ExtractText(), item.Icon) : null);
        var defaultOrder = Core.Overview.Sections.DefaultOrder.ToList(); // R-530
        ordered = [.. tabs.OrderBy(t => defaultOrder.IndexOf(t.Section))];
        questCards = new QuestCards(data, catalog, ordered, collectibles) { Outfits = outfitView, LeavesOut = LeavesOut, Used = craftState.HasUsed }; // F58
        var details = new DetailCards(data, catalog, questCards, craftState, client?.details) { Shown = spoilers.Ways, Wished = () => ui.CurrentWishlist is null ? null : id => ui.IsWished(Core.Overview.Sections.OutfitPiece, id), KnownLines = client is null ? null : client.linesOf, Say = text => evaluator.Evaluate(text, language: data.Language).ExtractText(), Packs = packs, OwnedCards = OwnedCards, OwnedCurrents = OwnedCurrents, Followed = test => ui.Follows(Core.Overview.Sections.Of(CollectibleKind.VariantDungeon)) ? test(collectibles) : null /* R-1900 */, DoneLogs = DoneLogs, LogProgress = () => collectibles.HuntingLogs, StandingOf = (kind, row) => ui.Follows(Core.Overview.Sections.Of(kind)) ? collectibles.StandingOf(kind, row) : null, JobLevels = () => ui.Follows(Core.Overview.Sections.Of(CollectibleKind.Job)) ? collectibles.JobLevels : null, HidesQuest = spoilers.HidesQuest, Outfits = outfitView, Notice = () => config.ScheduleNotice, HiddenVersion = () => spoilers.Version, CompactHeads = () => config.CompactHeads, Told = spoilers.Page, StateVersion = StateVersion, Seen = ui.Seen, VistaGate = collectibles.GateOf }; // R-693
        sheets = details;
        ChainView? Chained(ChainView? view) => phrases is null ? view : phrases.Value.Chain(view);
        IReadOnlyList<QuestInfoRow> Said(InfoTarget page, IReadOnlyList<QuestInfoRow> rows) => phrases?.Value.Rows(rows, page) ?? rows; // R-1473: before what is hidden
        linesOf = details.AreaLinesOf;
        var contents = new SideCards(data, catalog, craftState, spoilers, details, questCards, () => ordered, ui); // F174
        Raids = new RaidOverview(data, catalog, spoilers, details, questCards, () => ordered, ui.ExpansionName, collectibles.DutySteps); // F182
        Loots = new LootOverview(catalog, spoilers, details, Raids, outfitView) { Starred = ui.Starred }; // F203
        Peoples = new StandingOverview(catalog, spoilers, details, craftState, () => ordered); // F183
        Events = new EventOverview(catalog, spoilers, details, () => ordered); // F192
        Jobs = new JobOverview(catalog, spoilers, details, collectibles, () => ordered); // F193
        Logs = new LogOverview(data, catalog, details, craftState, Jobs); // F196
        Currents = new CurrentOverview(catalog, spoilers, details, () => ordered); // F197
        Vistas = new VistaOverview(catalog, spoilers, collectibles, () => ordered) { Seen = ui.Seen, Awaits = details.VistaLock }; // F198
        Logbook = new LogbookOverview(data, catalog, spoilers, collectibles, details, Loots, () => ordered); // F219
        Missing = new MissingFinder(data, catalog, spoilers, details, LeavesOut, outfitView, () => ordered); // F189
        this.details = details;
        (Outfits, Tabs, Spoilers) = (outfitView, ordered, spoilers);
        fill = sources => sources with
        {
            Outfits = outfitView,
            Tabs = ordered,
            Spoilers = spoilers, // F92
            Raids = Raids, // F182
            Loots = Loots, // F203
            Offers = item => catalog.Origins.KnowsSellers ? catalog.Origins.OffersOf(item) : null, // R-2301
            Standings = Peoples, // F183
            Missing = Missing, // F189
            Logbook = Logbook, // F219
            Events = Events, // F192
            Jobs = Jobs, // F193
            Logs = Logs, // F196
            Currents = Currents, // F197
            Vistas = Vistas, // F198
            Chain = id => spoilers.Chain(Chained(Core.Collectibles.Quests.Chain(
                catalog.Quests.Graph, id, OfQuests(collectibles.UnlockTest(CollectibleKind.Quest)), OfQuests(collectibles.AvailableTest(CollectibleKind.Quest)), L.Language, collectibles.QuestPossible, collectibles.QuestGone))), // R-565
            QuestCard = id => spoilers.Card(id, phrases is null ? questCards.For(id) : phrases.Value.Card(questCards.For(id))) is { } sheet ? sheet with { Rows = QuestTints.Apply(sheet.Rows, !config.QuestStateText) } : null, // R-1172
            Details = page => page is { Kind: InfoKind.Outfit, Part: not (int)Core.Overview.OutfitPart.Sources } ? Said(page, details.For(page)) /* R-934: an outfit that is shown shows its pieces */ : QuestTints.Apply(page.Kind == InfoKind.Sources ? Core.Overview.Spoilers.WithoutSomeMasked(spoilers.Page(Said(page, details.For(page)))) /* R-1337 */ : details.OmitsHidden(page) ? Core.Overview.Spoilers.WithoutMasked(spoilers.Page(Said(page, details.For(page)))) : spoilers.Page(Said(page, details.For(page))), !config.QuestStateText), // R-1297
            PageOf = details.PageOf, // R-736
            ButtonsOf = page => phrases is null ? details.ButtonsOf(page) : [.. details.ButtonsOf(page).Select(b => b with { Label = phrases.Value.Of(b.Label) })], // R-740, R-751
            TabOf = questCards.TabOf, // R-725, R-770
            Title = page => details.Title(page) is { } title ? phrases is null ? title : title with { Name = phrases.Value.Title(page, title.Name) } : null, // R-770
            SideContents = contents.All, // F174
            SideVersion = () => HashCode.Combine(StateVersion(), contents.Version),
            RollOf = details.RollOf, // R-1435
            LayersOf = details.LayersOf, // R-1622
            TextOf = page => details.TextOf(page) is { } told && spoilers.Page(Said(page, [told with { Inside = page }]))[0] is var shown && shown.Value != Core.Overview.Spoilers.Mask ? shown : null, // R-1339
            CardOf = image => cards.GetValueOrDefault(image - Ui.Native.PreviewAddon.FirstCard), // R-800
            RecipeFor = details.RecipeFor, // R-792
            Fixed = page => QuestTints.Apply(spoilers.Page(Said(page, details.Fixed(page))), !config.QuestStateText && page.Kind != InfoKind.Event), // R-774, R-1370: « En cours » stays in words
            HoursOf = details.HoursOf, // R-1137
            UnlockVersion = StateVersion,
        };
    }

    /// <summary>F219.</summary>
    public LogbookOverview Logbook { get; }

    /// <summary>F189.</summary>
    public MissingFinder Missing { get; }

    /// <summary>F192.</summary>
    public EventOverview Events { get; }

    /// <summary>F193.</summary>
    public JobOverview Jobs { get; }

    /// <summary>F196.</summary>
    public LogOverview Logs { get; }

    /// <summary>F198.</summary>
    public VistaOverview Vistas { get; }

    /// <summary>F197.</summary>
    public CurrentOverview Currents { get; }

    public OutfitView Outfits { get; }

    /// <summary>R-530: in their order.</summary>
    public IReadOnlyList<CollectibleTab> Tabs { get; }

    public SpoilerGuard Spoilers { get; }

    public RaidOverview Raids { get; }

    /// <summary>F203.</summary>
    public LootOverview Loots { get; }

    public StandingOverview Peoples { get; }

    /// <summary>R-693.</summary>
    public DetailCards Details => details;

    /// <summary>R-1472: waits until the first page has all it needs. Not on the game's thread.</summary>
    public void Prepare() => details.Prepare();

    /// <summary>What the windows show, in this language.</summary>
    public NativeSources Fill(NativeSources sources) => fill(sources);
}

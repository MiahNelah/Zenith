using Zenith.Core.Collectibles;
using Zenith.Core.Outfits;
using Zenith.Core.Ownership;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.InstanceContent;
using FFXIVClientStructs.FFXIV.Client.Game.MJI;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.System.Input;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace Zenith.Game;

/// <summary>
/// The only gateway to game memory (spec R-94). Strictly read-only (R-95): no indirect stores, no out/ref
/// parameters, no lambdas, no writes to game structures. Both rules are enforced by Zenith.Plugin.Tests.
/// Must be called on the framework thread.
/// </summary>
internal static unsafe class GameStateReader
{
    private static readonly InventoryType[] BagContainers =
    [
        InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4,
    ];

    /// <summary>R-711: what a recipe can use.</summary>
    private static readonly InventoryType[] MaterialContainers = [.. BagContainers, InventoryType.Crystals];

    private static readonly InventoryType[] EquippedContainers = [InventoryType.EquippedItems];

    /// <summary>R-407: read apart from the bags; the outfits see their union.</summary>
    private static readonly InventoryType[] ArmoryContainers =
    [
        InventoryType.ArmoryMainHand, InventoryType.ArmoryOffHand, InventoryType.ArmoryHead, InventoryType.ArmoryBody,
        InventoryType.ArmoryHands, InventoryType.ArmoryLegs, InventoryType.ArmoryFeets, InventoryType.ArmoryEar,
        InventoryType.ArmoryNeck, InventoryType.ArmoryWrist, InventoryType.ArmoryRings,
    ];

    private static readonly InventoryType[] SaddlebagContainers = [InventoryType.SaddleBag1, InventoryType.SaddleBag2];

    private static readonly InventoryType[] PremiumSaddlebagContainers = [InventoryType.PremiumSaddleBag1, InventoryType.PremiumSaddleBag2];

    private static readonly InventoryType[] RetainerContainers =
    [
        InventoryType.RetainerPage1, InventoryType.RetainerPage2, InventoryType.RetainerPage3, InventoryType.RetainerPage4,
        InventoryType.RetainerPage5, InventoryType.RetainerPage6, InventoryType.RetainerPage7,
        InventoryType.RetainerMarket,
    ];

    /// <summary>R-409: read apart from the retainer inventory; the outfits see their union.</summary>
    private static readonly InventoryType[] RetainerGearContainers = [InventoryType.RetainerEquippedItems];

    /// <summary>Reads every source the game currently has loaded. Absent keys mean "unavailable" (spec F9).</summary>
    public static Dictionary<string, LiveReading> Read(IReadOnlySet<uint> setIds, IReadOnlyList<CabinetEntry> cabinet)
    {
        var live = new Dictionary<string, LiveReading>();
        var inventory = InventoryManager.Instance();
        if (inventory != null)
        {
            AddIfLoaded(live, SourceKeys.Inventory, ReadContainers(inventory, BagContainers, null));
            AddIfLoaded(live, SourceKeys.Armory, ReadContainers(inventory, ArmoryContainers, null)); // R-407
            AddIfLoaded(live, SourceKeys.Equipped, ReadContainers(inventory, EquippedContainers, null));
            AddIfLoaded(live, SourceKeys.Saddlebag, ReadContainers(inventory, SaddlebagContainers, PremiumSaddlebagContainers));

            var retainers = RetainerManager.Instance();
            if (retainers != null && retainers->LastSelectedRetainerId != 0)
            {
                var active = retainers->GetActiveRetainer(); // R-414: its name, kept with its items
                var name = active != null ? active->NameString : null;
                var stock = ReadContainers(inventory, RetainerContainers, null);
                AddIfLoaded(live, SourceKeys.Retainer(retainers->LastSelectedRetainerId), stock is null ? null : stock with { Label = string.IsNullOrWhiteSpace(name) ? null : name });
                AddIfLoaded(live, SourceKeys.RetainerGear(retainers->LastSelectedRetainerId), ReadContainers(inventory, RetainerGearContainers, null)); // R-409
            }
        }

        AddIfLoaded(live, SourceKeys.Gearsets, ReadGearsets()); // R-408
        AddIfLoaded(live, SourceKeys.Dresser, ReadDresser(setIds));
        AddIfLoaded(live, SourceKeys.Armoire, ReadArmoire(cabinet));
        return live;
    }

    /// <summary>
    /// R-464: the caught fish among <paramref name="ids"/> (rod: FishParameter rows, spear: SpearfishingItem rows), each
    /// read only when it fits the game's bit array; null while the player state is not loaded.
    /// </summary>
    public static HashSet<uint>? ReadCaughtFish(IReadOnlyList<uint> ids)
    {
        var state = PlayerState.Instance();
        if (state == null || !state->IsLoaded)
        {
            return null;
        }

        var rodBits = (uint)state->CaughtFish.Length * 8;
        var spearBits = (uint)state->CaughtSpearfish.Length * 8;
        var caught = new HashSet<uint>();
        foreach (var id in ids)
        {
            var found = Fishing.IsSpearfish(id)
                ? id - Fishing.SpearfishBase < spearBits && state->IsSpearfishCaught(id)
                : id < rodBits && state->IsFishCaught(id);
            if (found)
            {
                caught.Add(id);
            }
        }

        return caught;
    }

    /// <summary>R-1418: the rank of each hunting log and what was slain at this rank, by the number of the log; null while the player state is not loaded.</summary>
    public static Dictionary<int, LogProgress>? ReadHuntingLogs()
    {
        var state = PlayerState.Instance();
        var manager = MonsterNoteManager.Instance();
        if (state == null || !state->IsLoaded || manager == null)
        {
            return null;
        }

        var logs = new Dictionary<int, LogProgress>();
        var all = manager->RankData;
        for (var log = 0; log < all.Length; log++)
        {
            var pages = all[log].RankData;
            var slain = new List<IReadOnlyList<int>>();
            for (var page = 0; page < pages.Length; page++)
            {
                var counts = pages[page].Counts;
                var read = new int[counts.Length];
                for (var target = 0; target < counts.Length; target++)
                {
                    read[target] = counts[target];
                }

                slain.Add(read);
            }

            logs[log] = new LogProgress(all[log].Rank, slain);
        }

        return logs;
    }

    /// <summary>R-2490: which part of the sightseeing log of A Realm Reborn is open (see <see cref="Vistas.SecondPart"/>); -1 while the player state is not loaded.</summary>
    public static int ReadVistaPart()
    {
        var state = PlayerState.Instance();
        return state == null || !state->IsLoaded ? -1 : state->SightseeingLogUnlockState;
    }

    /// <summary>R-2111: when the retainers and the squadron come back and when a map can be gathered again, in Unix seconds, 0 for what is not known; null while the player state is not loaded.</summary>
    public static RemindersSeen? ReadReminders()
    {
        var state = PlayerState.Instance();
        var ui = UIState.Instance();
        var manager = RetainerManager.Instance();
        if (state == null || !state->IsLoaded || ui == null || manager == null)
        {
            return null;
        }

        var retainers = new List<Venture>();
        if (manager->IsReady)
        {
            var all = manager->Retainers;
            for (var at = 0; at < all.Length; at++)
            {
                if (all[at].RetainerId != 0 && all[at].Available && all[at].ClassJob != 0) // without a job, it cannot be sent out
                {
                    retainers.Add(new Venture(all[at].NameString, all[at].VentureComplete) { Job = all[at].ClassJob, Task = all[at].VentureId });
                }
            }
        }

        return new RemindersSeen(retainers, state->ActiveGcArmyExpedition == 0 ? 0L : (long)state->SquadronMissionCompletionTimestamp, ui->NextMapAllowanceTimestamp);
    }

    /// <summary>R-2131: the weather the game shows where the character is, 0 when unknown.</summary>
    public static uint ReadWeather()
    {
        var manager = WeatherManager.Instance();
        return manager == null ? 0u : manager->GetCurrentWeather();
    }

    /// <summary>R-2181: a text field of the game has the keyboard.</summary>
    public static bool IsWriting()
    {
        var module = RaptureAtkModule.Instance();
        return module != null && module->IsTextInputActive();
    }

    /// <summary>R-2182: the keys of the game's own shortcuts, two at most for each one.</summary>
    public static IReadOnlyList<(string Label, int Key, bool Shift, bool Ctrl, bool Alt)> ReadShortcuts()
    {
        var found = new List<(string, int, bool, bool, bool)>();
        var data = UIInputData.Instance();
        if (data == null)
        {
            return found;
        }

        var all = data->GetKeybindSpan();
        for (var i = 0; i < all.Length; i++)
        {
            var settings = all[i].KeySettings;
            for (var n = 0; n < settings.Length; n++)
            {
                var (key, with) = ((int)settings[n].Key, (int)settings[n].KeyModifier);
                if (key != 0)
                {
                    found.Add((((InputId)i).ToString(), key, (with & 1) != 0, (with & 2) != 0, (with & 4) != 0));
                }
            }
        }

        return found;
    }

    /// <summary>R-1545: the custom deliveries, by their place in the sheet from 0; null while nothing is loaded.</summary>
    public static Dictionary<int, Standing>? ReadDeliveries()
    {
        var state = PlayerState.Instance();
        var manager = SatisfactionSupplyManager.Instance();
        if (state == null || !state->IsLoaded || manager == null)
        {
            return null;
        }

        var ranks = manager->SatisfactionRanks;
        var points = manager->Satisfaction;
        var used = manager->UsedAllowances;
        var read = new Dictionary<int, Standing>();
        for (var at = 0; at < ranks.Length && at < points.Length && at < used.Length; at++)
        {
            read[at] = new Standing(ranks[at], points[at], used[at]);
        }

        return read;
    }

    /// <summary>R-1553: the allied societies, by their place in the sheet from 0; null while the player state is not loaded.</summary>
    public static Dictionary<int, Standing>? ReadTribes()
    {
        const int RankBits = 0x7F; // the last bit is a mark of the game
        var state = PlayerState.Instance();
        var manager = QuestManager.Instance();
        if (state == null || !state->IsLoaded || manager == null)
        {
            return null;
        }

        var tribes = manager->BeastReputation;
        var read = new Dictionary<int, Standing>();
        for (var at = 0; at < tribes.Length; at++)
        {
            read[at] = new Standing(tribes[at].Rank & RankBits, tribes[at].Value);
        }

        return read;
    }

    /// <summary>R-651: the recipes made at least once among <paramref name="recipes"/>; null while the player state is not loaded.</summary>
    public static HashSet<uint>? ReadCompletedRecipes(IReadOnlyCollection<uint> recipes)
    {
        var state = PlayerState.Instance();
        if (state == null || !state->IsLoaded)
        {
            return null;
        }

        var completed = new HashSet<uint>();
        foreach (var recipe in recipes)
        {
            if (QuestManager.IsRecipeComplete(recipe))
            {
                completed.Add(recipe);
            }
        }

        return completed;
    }

    /// <summary>R-1600: how many of an item the character has, a currency included; -1 while the inventory is not loaded.</summary>
    public static int CountOf(uint item)
    {
        var inventory = InventoryManager.Instance();
        return inventory == null || Count(inventory, BagContainers) is null ? -1 : inventory->GetInventoryItemCount(item);
    }

    /// <summary>R-711: how many of each item the character carries; null while the inventory is not loaded.</summary>
    public static Stock? ReadStock()
    {
        var inventory = InventoryManager.Instance();
        if (inventory == null || Count(inventory, MaterialContainers) is not { } bags || Count(inventory, [.. ArmoryContainers, .. EquippedContainers]) is not { } gear)
        {
            return null;
        }

        return new Stock(bags, gear);
    }

    private static Dictionary<uint, int>? Count(InventoryManager* inventory, InventoryType[] types)
    {
        var counts = new Dictionary<uint, int>();
        foreach (var type in types)
        {
            var container = inventory->GetInventoryContainer(type);
            if (container == null || !container->IsLoaded)
            {
                return null;
            }

            var size = container->Size;
            for (var i = 0; i < size; i++)
            {
                var slot = container->GetInventorySlot(i);
                if (slot != null && slot->ItemId != 0)
                {
                    var item = ItemIds.Normalize(slot->ItemId);
                    counts[item] = counts.GetValueOrDefault(item) + slot->Quantity;
                }
            }
        }

        return counts;
    }

    /// <summary>R-482: the completed instances among <paramref name="instances"/> (InstanceContent rows); null when not readable.</summary>
    public static HashSet<uint>? ReadCompletedInstances(IReadOnlyCollection<uint> instances)
    {
        if (UIState.Instance() == null)
        {
            return null;
        }

        var completed = new HashSet<uint>();
        foreach (var instance in instances)
        {
            if (UIState.IsInstanceContentCompleted(instance))
            {
                completed.Add(instance);
            }
        }

        return completed;
    }

    /// <summary>R-571: the completed contents among <paramref name="contents"/> (PublicContent rows); null when not readable.</summary>
    public static HashSet<uint>? ReadCompletedPublicContents(IReadOnlyCollection<uint> contents)
    {
        if (UIState.Instance() == null)
        {
            return null;
        }

        var completed = new HashSet<uint>();
        foreach (var content in contents)
        {
            if (UIState.IsPublicContentCompleted(content))
            {
                completed.Add(content);
            }
        }

        return completed;
    }

    /// <summary>R-930: the attuned aetherytes among <paramref name="aetherytes"/>; null when not readable.</summary>
    public static HashSet<uint>? ReadAetherytes(IReadOnlyCollection<uint> aetherytes)
    {
        var state = UIState.Instance();
        if (state == null)
        {
            return null;
        }

        var attuned = new HashSet<uint>();
        foreach (var aetheryte in aetherytes)
        {
            if (state->IsAetheryteUnlocked(aetheryte))
            {
                attuned.Add(aetheryte);
            }
        }

        return attuned;
    }

    /// <summary>R-573: the routes found among <paramref name="routes"/> (VVDNotebookContents rows, bit = row - 1); null while the player state is not loaded.</summary>
    public static HashSet<uint>? ReadRoutes(IReadOnlyCollection<uint> routes)
    {
        var state = PlayerState.Instance();
        if (state == null || !state->IsLoaded)
        {
            return null;
        }

        var bits = state->CompletedVVDNotebookContents;
        var found = new HashSet<uint>();
        foreach (var route in routes)
        {
            if (route != 0 && route <= bits.Length * 8 && (bits[(int)((route - 1) / 8)] & (1 << (int)((route - 1) % 8))) != 0)
            {
                found.Add(route);
            }
        }

        return found;
    }

    private static void AddIfLoaded(Dictionary<string, LiveReading> live, string key, LiveReading? reading)
    {
        if (reading is not null)
        {
            live[key] = reading;
        }
    }

    /// <summary>Null unless every required container is loaded; optional containers are read when loaded.</summary>
    private static LiveReading? ReadContainers(InventoryManager* inventory, InventoryType[] required, InventoryType[]? optional)
    {
        var items = new List<uint>();
        foreach (var type in required)
        {
            var container = inventory->GetInventoryContainer(type);
            if (container == null || !container->IsLoaded)
            {
                return null;
            }

            AppendItems(container, items);
        }

        foreach (var type in optional ?? [])
        {
            var container = inventory->GetInventoryContainer(type);
            if (container != null && container->IsLoaded)
            {
                AppendItems(container, items);
            }
        }

        return new LiveReading(items);
    }

    /// <summary>R-408: the items of every saved gearset (all classes), or null when the module is not there.</summary>
    private static LiveReading? ReadGearsets()
    {
        var module = RaptureGearsetModule.Instance();
        if (module == null)
        {
            return null;
        }

        var items = new List<uint>();
        for (var index = 0; index < GearsetCount; index++)
        {
            if (!module->IsValidGearset(index))
            {
                continue;
            }

            var gearset = module->GetGearset(index);
            if (gearset == null)
            {
                continue;
            }

            var slots = gearset->Items;
            for (var slot = 0; slot < slots.Length; slot++)
            {
                var itemId = slots[slot].ItemId;
                if (itemId != 0)
                {
                    items.Add(itemId);
                }
            }
        }

        return new LiveReading(items);
    }

    private const int GearsetCount = 100;

    private static void AppendItems(InventoryContainer* container, List<uint> items)
    {
        var size = container->Size;
        for (var i = 0; i < size; i++)
        {
            var slot = container->GetInventorySlot(i);
            if (slot != null && slot->ItemId != 0)
            {
                items.Add(slot->ItemId);
            }
        }
    }

    private static LiveReading? ReadDresser(IReadOnlySet<uint> setIds)
    {
        var mirage = MirageManager.Instance();
        if (mirage == null || !mirage->PrismBoxLoaded)
        {
            return null;
        }

        var items = new List<uint>();
        var setSlots = new Dictionary<uint, SlotMask>();
        var ids = mirage->PrismBoxItemIds;
        for (var index = 0; index < ids.Length; index++)
        {
            var raw = ids[index];
            if (raw == 0)
            {
                continue;
            }

            items.Add(raw);
            var itemId = ItemIds.Normalize(raw);
            if (!setIds.Contains(itemId))
            {
                continue;
            }

            var mask = SlotMask.None;
            for (var slot = 0; slot < EquipSlots.Count; slot++)
            {
                if (mirage->IsSetSlotUnlocked((uint)index, slot))
                {
                    mask = mask.With((EquipSlot)slot);
                }
            }

            setSlots[itemId] = mask;
        }

        return new LiveReading(items, setSlots);
    }

    /// <summary>R-1650: a value of the content the player is in; 0 when the game has none, -1 without character.</summary>
    public static int ContentValue(uint key)
    {
        var state = PlayerState.Instance();
        return state == null || !state->IsLoaded ? -1 : (int)state->GetContentValue(key);
    }

    /// <summary>R-1650: -1 away from the island.</summary>
    public static int SanctuaryRank()
    {
        var island = MJIManager.Instance();
        return island == null || !island->IsPlayerInSanctuary ? -1 : island->IslandState.CurrentRank;
    }

    /// <summary>R-1650: the level of each support job, by row; empty out of the Occult Crescent.</summary>
    public static byte[] SupportJobLevels()
    {
        var state = PublicContentOccultCrescent.GetState();
        return state == null ? [] : state->SupportJobLevels.ToArray();
    }

    private static LiveReading? ReadArmoire(IReadOnlyList<CabinetEntry> cabinet)
    {
        var ui = UIState.Instance();
        if (ui == null)
        {
            return null;
        }

        var armoire = &ui->Cabinet;
        if (!armoire->IsCabinetLoaded())
        {
            return null;
        }

        var items = new List<uint>();
        for (var i = 0; i < cabinet.Count; i++)
        {
            var entry = cabinet[i];
            if (armoire->IsItemInCabinet(entry.CabinetId))
            {
                items.Add(entry.ItemId);
            }
        }

        return new LiveReading(items);
    }

    /// <summary>R-1701. A number rather than a nullable, which this class may not make (R-95).</summary>
    public const uint Unsaid = uint.MaxValue;

    /// <summary>R-2480: the fashion accessory that a player has out, 0 for none. Dalamud does not tell it.</summary>
    /// <param name="character">The address that Dalamud gives for a player, read at once.</param>
    public static uint Accessory(nint character)
    {
        var shown = (FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)character;
        return shown is null ? 0u : shown->OrnamentData.OrnamentId;
    }

    /// <summary>R-1701: the item of the menu that a window of the game opens; 0 for no item, <see cref="Unsaid"/> when this window does not say.</summary>
    public static uint MenuItem(string? window)
    {
        const uint ItemMenu = 3; // the chat has other menus, for a player or a quest
        const int KindAfterItem = 2; // the kind of the chat's menu is two numbers after its item
        switch (window)
        {
            case "ChatLog":
                var chat = AgentChatLog.Instance();
                return chat is null || (&chat->ContextItemId)[KindAfterItem] != ItemMenu ? 0 : chat->ContextItemId;
            case "RecipeNote":
                var recipes = AgentRecipeNote.Instance();
                return recipes is null || recipes->ContextMenuResultItemId == 0 ? Unsaid : recipes->ContextMenuResultItemId;
            case "RecipeTree" or "RecipeMaterialList" or "RecipeProductList":
                var parts = AgentRecipeItemContext.Instance();
                return parts is null || parts->ResultItemId == 0 ? Unsaid : parts->ResultItemId;
            case "GatheringNote":
                var log = AgentGatheringNote.Instance();
                return log is null || log->ContextMenuItemId == 0 ? Unsaid : log->ContextMenuItemId;
            default:
                return Unsaid;
        }
    }
}

/// <summary>A row of the Cabinet sheet: armoire slot id and the item it stores.</summary>
internal readonly record struct CabinetEntry(uint CabinetId, uint ItemId);

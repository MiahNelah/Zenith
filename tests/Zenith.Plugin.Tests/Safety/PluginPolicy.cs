namespace Zenith.Plugin.Tests.Safety;

/// <summary>
/// The reviewed allowlist of the real plugin (spec R-90). Every entry is a pure read: a singleton accessor,
/// a field read, a getter or a query function. Adding an entry is a deliberate, reviewable act.
/// </summary>
public static class PluginPolicy
{
    public const string Gateway = "Zenith.Game.GameStateReader";

    private const string Game = "FFXIVClientStructs.FFXIV.Client.Game";

    public static ReadOnlyPolicy Instance { get; } = new(Gateway,
    [
        // Inventory, armoury, equipped items, saddlebags, retainers: container lookup and slot reads.
        new($"{Game}.InventoryManager", "Instance", $"{Game}.InventoryManager*()"),
        new($"{Game}.InventoryManager", "GetInventoryContainer", $"{Game}.InventoryContainer*({Game}.InventoryType)"),
        new($"{Game}.InventoryContainer", "IsLoaded", "boolean"),
        new($"{Game}.InventoryContainer", "Size", "int32"),
        new($"{Game}.InventoryContainer", "GetInventorySlot", $"{Game}.InventoryItem*(int32)"),
        new($"{Game}.InventoryItem", "ItemId", "uint32"),
        new($"{Game}.InventoryItem", "Quantity", "int32"), // R-713: pure read, for the user's request of 2026-12-22
        // R-1600: how many of an item, a currency included (pure count, for the user's request to see the currency of a tribe, 2026-12-27).
        new($"{Game}.InventoryManager", "GetInventoryItemCount", "int32(uint32,boolean,boolean,boolean,int16)"),
        new($"{Game}.RetainerManager", "Instance", $"{Game}.RetainerManager*()"),
        new($"{Game}.RetainerManager", "LastSelectedRetainerId", "uint64"),
        new($"{Game}.RetainerManager", "GetActiveRetainer", $"{Game}.RetainerManager+Retainer*()"), // R-414: the open retainer's name
        new($"{Game}.RetainerManager+Retainer", "get_NameString", "string()"),

        // R-2111: the reminders: the dates of the retainers, of the squadron and of the next map (pure reads, for the user's request of 2026-12-29).
        // Never RequestVenturesTimers, which asks the server.
        new($"{Game}.RetainerManager", "IsReady", "boolean"),
        new($"{Game}.RetainerManager", "get_Retainers", $"System.Span`1<{Game}.RetainerManager+Retainer>()"),
        new($"{Game}.RetainerManager+Retainer", "RetainerId", "uint64"),
        new($"{Game}.RetainerManager+Retainer", "Available", "boolean"),
        new($"{Game}.RetainerManager+Retainer", "ClassJob", "byte"),
        new($"{Game}.RetainerManager+Retainer", "VentureComplete", "uint32"),
        new($"{Game}.RetainerManager+Retainer", "VentureId", "uint16"), // R-2113: how long it lasts
        new($"{Game}.UI.PlayerState", "ActiveGcArmyExpedition", "uint16"),
        new($"{Game}.UI.PlayerState", "SquadronMissionCompletionTimestamp", "int32"),
        new($"{Game}.UI.UIState", "NextMapAllowanceTimestamp", "int64"),

        // R-2490: which part of the sightseeing log is open (pure read, for the user's request of 2027-01-01).
        new($"{Game}.UI.PlayerState", "SightseeingLogUnlockState", "byte"),

        // R-2480: the fashion accessory of the player under the mouse (pure read, for the user's request of 2027-01-01).
        new($"{Game}.Character.Character", "OrnamentData", $"{Game}.Character.OrnamentContainer", AddressAllowed: true),
        new($"{Game}.Character.OrnamentContainer", "OrnamentId", "uint16"),

        // R-2131: the weather shown (a pure query, for the user's report of a wrong weather, 2026-12-29).
        new($"{Game}.WeatherManager", "Instance", $"{Game}.WeatherManager*()"),
        new($"{Game}.WeatherManager", "GetCurrentWeather", "byte()"),

        // R-2181, R-2182: whether the player writes, and the keys of the game's own shortcuts (pure reads, for the user's request of a shortcut, 2026-12-29). Never SetKeybind.
        new("FFXIVClientStructs.FFXIV.Client.UI.RaptureAtkModule", "Instance", "FFXIVClientStructs.FFXIV.Client.UI.RaptureAtkModule*()"),
        new("FFXIVClientStructs.FFXIV.Client.UI.RaptureAtkModule", "IsTextInputActive", "boolean()"),
        new("FFXIVClientStructs.FFXIV.Client.UI.UIInputData", "Instance", "FFXIVClientStructs.FFXIV.Client.UI.UIInputData*()"),
        new("FFXIVClientStructs.FFXIV.Client.UI.UIInputData", "GetKeybindSpan", "System.Span`1<FFXIVClientStructs.FFXIV.Client.System.Input.Keybind>()"),
        new("FFXIVClientStructs.FFXIV.Client.System.Input.Keybind", "get_KeySettings", "System.Span`1<FFXIVClientStructs.FFXIV.Client.System.Input.KeySetting>()"),
        new("FFXIVClientStructs.FFXIV.Client.System.Input.KeySetting", "Key", "FFXIVClientStructs.FFXIV.Client.System.Input.SeVirtualKey"),
        new("FFXIVClientStructs.FFXIV.Client.System.Input.KeySetting", "KeyModifier", "FFXIVClientStructs.FFXIV.Client.System.Input.KeyModifierFlag"),

        // Glamour dresser: loaded flag, stored item ids, and the query telling which slots of a stored outfit are filled.
        new($"{Game}.MirageManager", "Instance", $"{Game}.MirageManager*()"),
        new($"{Game}.MirageManager", "PrismBoxLoaded", "boolean"),
        new($"{Game}.MirageManager", "get_PrismBoxItemIds", "System.Span`1<uint32>()"),
        new($"{Game}.MirageManager", "IsSetSlotUnlocked", "boolean(uint32,int32)"),

        // Armoire: address of the embedded Cabinet struct (needed to call its instance methods) and two queries.
        new($"{Game}.UI.UIState", "Instance", $"{Game}.UI.UIState*()"),
        new($"{Game}.UI.UIState", "Cabinet", $"{Game}.UI.Cabinet", AddressAllowed: true),
        new($"{Game}.UI.Cabinet", "IsCabinetLoaded", "boolean()"),
        new($"{Game}.UI.Cabinet", "IsItemInCabinet", "boolean(uint32)"),

        // R-482: whether an instance was completed (approved by the user on 2026-12-22).
        new($"{Game}.UI.UIState", "IsInstanceContentCompleted", "boolean(uint32)"),

        // R-930: whether an aetheryte is attuned (pure read, for the user's request of 2026-12-22).
        new($"{Game}.UI.UIState", "IsAetheryteUnlocked", "boolean(uint32)"),

        // R-651: whether a recipe was made (pure read, approved by the user on 2026-12-22).
        new($"{Game}.QuestManager", "IsRecipeComplete", "boolean(uint32)"),

        // R-576: whether a field raid was completed, and the routes found in the variant dungeons (pure reads, for the user's request of 2026-12-22).
        new($"{Game}.UI.UIState", "IsPublicContentCompleted", "boolean(uint32)"),
        new($"{Game}.UI.PlayerState", "get_CompletedVVDNotebookContents", "System.Span`1<byte>()"),

        // R-1418: the hunting logs: the rank of each one and what was slain at this rank (pure reads, for the user's request to follow them, 2026-12-23).
        new($"{Game}.MonsterNoteManager", "Instance", $"{Game}.MonsterNoteManager*()"),
        new($"{Game}.MonsterNoteManager", "get_RankData", $"System.Span`1<{Game}.MonsterNoteRankInfo>()"),
        new($"{Game}.MonsterNoteRankInfo", "get_RankData", $"System.Span`1<{Game}.RankData>()"),
        new($"{Game}.MonsterNoteRankInfo", "Rank", "int32"),
        new($"{Game}.RankData", "get_Counts", "System.Span`1<byte>()"),

        // R-1545: the custom deliveries: rank, points and deliveries of the week (pure reads, for the user's request to follow them, 2026-12-24).
        new($"{Game}.SatisfactionSupplyManager", "Instance", $"{Game}.SatisfactionSupplyManager*()"),
        new($"{Game}.SatisfactionSupplyManager", "get_SatisfactionRanks", "System.Span`1<byte>()"),
        new($"{Game}.SatisfactionSupplyManager", "get_Satisfaction", "System.Span`1<uint16>()"),
        new($"{Game}.SatisfactionSupplyManager", "get_UsedAllowances", "System.Span`1<byte>()"),

        // R-1553: the reputation with each allied society (pure reads, for the user's request to follow them, 2026-12-24).
        new($"{Game}.QuestManager", "Instance", $"{Game}.QuestManager*()"),
        new($"{Game}.QuestManager", "get_BeastReputation", $"System.Span`1<{Reputation}>()"),
        new(Reputation, "Rank", "byte"),
        new(Reputation, "Value", "uint16"),

        // R-1650: the levels of the side contents: a value of the current content, the rank of the island, the support jobs (pure reads, agreed with the user on 2026-12-27).
        new($"{Game}.UI.PlayerState", "GetContentValue", "uint32(uint32)"),
        new($"{Game}.MJI.MJIManager", "Instance", $"{Game}.MJI.MJIManager*()"),
        new($"{Game}.MJI.MJIManager", "IsPlayerInSanctuary", "boolean"),
        new($"{Game}.MJI.MJIManager", "IslandState", $"{Game}.MJI.IslandState", AddressAllowed: true),
        new($"{Game}.MJI.IslandState", "CurrentRank", "byte"),
        new($"{Game}.InstanceContent.PublicContentOccultCrescent", "GetState", $"{Game}.InstanceContent.OccultCrescentState*()"),
        new($"{Game}.InstanceContent.OccultCrescentState", "get_SupportJobLevels", "System.Span`1<byte>()"),

        // R-408: the items of the saved gearsets (read only, to leave them out of the recommendations).
        new(Gearsets, "Instance", $"{Gearsets}*()"),
        new(Gearsets, "IsValidGearset", "boolean(int32)"),
        new(Gearsets, "GetGearset", $"{Gearsets}+GearsetEntry*(int32)"),
        new($"{Gearsets}+GearsetEntry", "get_Items", $"System.Span`1<{Gearsets}+GearsetItem>()"),
        new($"{Gearsets}+GearsetItem", "ItemId", "uint32"),

        // R-464, R-468: caught fish (fishing log and spearfishing log), with the sizes of their bit arrays.
        new($"{Game}.UI.PlayerState", "Instance", $"{Game}.UI.PlayerState*()"),
        new($"{Game}.UI.PlayerState", "IsLoaded", "boolean"),
        new($"{Game}.UI.PlayerState", "get_CaughtFish", "System.Span`1<byte>()"),
        new($"{Game}.UI.PlayerState", "get_CaughtSpearfish", "System.Span`1<byte>()"),
        new($"{Game}.UI.PlayerState", "IsFishCaught", "boolean(uint32)"),
        new($"{Game}.UI.PlayerState", "IsSpearfishCaught", "boolean(uint32)"),

        // R-1701: the item of a menu of the game, for the user's request of 2026-12-27. The address of the first one gives the kind of the chat's menu, next to it.
        new($"{Agent}.AgentChatLog", "Instance", $"{Agent}.AgentChatLog*()"),
        new($"{Agent}.AgentChatLog", "ContextItemId", "uint32", AddressAllowed: true),
        new($"{Agent}.AgentRecipeNote", "Instance", $"{Agent}.AgentRecipeNote*()"),
        new($"{Agent}.AgentRecipeNote", "ContextMenuResultItemId", "uint32"),
        new($"{Agent}.AgentRecipeItemContext", "Instance", $"{Agent}.AgentRecipeItemContext*()"),
        new($"{Agent}.AgentRecipeItemContext", "ResultItemId", "uint32"),
        new($"{Agent}.AgentGatheringNote", "Instance", $"{Agent}.AgentGatheringNote*()"),
        new($"{Agent}.AgentGatheringNote", "ContextMenuItemId", "uint32"),
    ]);

    private const string Reputation = "FFXIVClientStructs.FFXIV.Application.Network.WorkDefinitions.BeastReputationWork";

    private const string Gearsets = "FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule";

    /// <summary>R-98: the item menu, the only other class that may use game members, and only these.</summary>
    public const string MenuGateway = "Zenith.Ui.Native.ItemMenu";

    private const string Agent = "FFXIVClientStructs.FFXIV.Client.UI.Agent";

    private static readonly AllowedMember KeepsPieces = new($"{Agent}.AgentTryon", "SaveDeleteOutfit", "boolean");

    public static ReadOnlyPolicy Menu { get; } = new(MenuGateway,
    [
        new(ReadOnlyPolicy.EventDelegate, ".ctor", "void(object,intptr)"),
        // R-1711: whether the fitting window keeps the pieces, a mark in the memory of the game (asked for by the user on 2026-12-29).
        new($"{Agent}.AgentTryon", "Instance", $"{Agent}.AgentTryon*()"),
        KeepsPieces,
        new($"{Agent}.AgentTryon", "TryOn", "boolean(uint32,uint32,byte,byte,uint32,boolean)"),
        new($"{Agent}.AgentRecipeNote", "Instance", $"{Agent}.AgentRecipeNote*()"),
        new($"{Agent}.AgentRecipeNote", "SearchRecipeByItemId", "void(uint32,uint32)"),

        // R-630: compare a piece of gear (window only; asked for by the user on 2026-12-22).
        new($"{Agent}.AgentItemComp", "Instance", $"{Agent}.AgentItemComp*()"),
        new($"{Agent}.AgentItemComp", "CompareItem", "void(uint16,uint32,byte,byte)"),

        // R-1070: the entries of the game's own item menu (windows, and a link in the player's input line; asked for by the user on 2026-12-23).
        new($"{Agent}.AgentRecipeProductList", "Instance", $"{Agent}.AgentRecipeProductList*()"),
        new($"{Agent}.AgentRecipeProductList", "SearchForRecipesUsingItem", "void(uint32)"),
        new($"{Agent}.AgentRecipeMaterialList", "Instance", $"{Agent}.AgentRecipeMaterialList*()"),
        new($"{Agent}.AgentRecipeMaterialList", "OpenByRecipeId", "void(uint16,uint32)"),
        new($"{Agent}.AgentGatheringNote", "Instance", $"{Agent}.AgentGatheringNote*()"),
        new($"{Agent}.AgentGatheringNote", "OpenGatherableByItemId", "void(uint16)"),
        new($"{Agent}.AgentFishGuide", "Instance", $"{Agent}.AgentFishGuide*()"),
        new($"{Agent}.AgentFishGuide", "OpenForItemId", "void(uint32,boolean)"),
        new($"{Agent}.AgentChatLog", "Instance", $"{Agent}.AgentChatLog*()"),
        new($"{Agent}.AgentChatLog", "LinkItem", "void(uint32)"),

        // R-2330: share a place of a map: the player's own flag, and "<flag>" in the player's input line (asked for by the user on 2026-12-30).
        new($"{Agent}.AgentMap", "Instance", $"{Agent}.AgentMap*()"),
        new($"{Agent}.AgentMap", "SetFlagMapMarker", "void(uint32,uint32,System.Numerics.Vector3,uint32)"),
        new($"{Agent}.AgentChatLog", "InsertTextCommandParam", "boolean(uint32,boolean)"),
        new("FFXIVClientStructs.FFXIV.Client.UI.Misc.ItemFinderModule", "Instance", "FFXIVClientStructs.FFXIV.Client.UI.Misc.ItemFinderModule*()"),
        new("FFXIVClientStructs.FFXIV.Client.UI.Misc.ItemFinderModule", "SearchForItem", "void(uint32,boolean)"),

        // R-337: equip an owned fashion accessory, as the game does when the player uses it.
        new($"{GameNs}.ActionManager", "Instance", $"{GameNs}.ActionManager*()"),
        new($"{GameNs}.ActionManager", "UseAction",
            $"boolean({GameNs}.ActionType,uint32,uint64,uint32,{GameNs}.ActionManager+UseActionMode,uint32,boolean*)"),

        // R-2453: the game's window about another player, after a press of the shortcut over them (asked for by the user on 2026-12-30). REACHES THE SERVER.
        new($"{Agent}.AgentInspect", "Instance", $"{Agent}.AgentInspect*()"),
        new($"{Agent}.AgentInspect", "ExamineCharacter", "void(uint32,boolean)"),

        // R-2341: teleport after a click on an aetheryte of a map (asked for by the user on 2026-12-30). REACHES THE SERVER, and costs gil.
        new($"{GameNs}.ActionManager", "GetActionStatus", $"uint32({GameNs}.ActionType,uint32,uint64,boolean,boolean,uint32*)"),
        new($"{GameNs}.UI.Telepo", "Instance", $"{GameNs}.UI.Telepo*()"),
        new($"{GameNs}.UI.Telepo", "Teleport", "boolean(uint32,byte)"),

        // R-2120: perform the emote of a vista after a click on its icon, as the game's window of emotes does (asked for by the user on 2026-12-29).
        new($"{Agent}.AgentEmote", "Instance", $"{Agent}.AgentEmote*()"),
        new($"{Agent}.AgentEmote", "CanUseEmote", "boolean(uint16)"),
        new($"{Agent}.AgentEmote", "ExecuteEmote", $"void(uint16,{GameNs}.Control.EmoteController+PlayEmoteOption*,boolean,boolean)"),

        // R-361: summon a minion or a mount with the same UseAction; open the game's achievements window.
        new($"{Agent}.AgentAchievement", "Instance", $"{Agent}.AgentAchievement*()"),
        new($"{Agent}.AgentAchievement", "Show", "void()"),

        // R-552: open the duty finder on a duty (window only; asked for by the user on 2026-12-22).
        new($"{Agent}.AgentContentsFinder", "Instance", $"{Agent}.AgentContentsFinder*()"),
        new($"{Agent}.AgentContentsFinder", "OpenRegularDuty", "void(uint32,boolean)"),

        // R-393: the game windows that load a tab's data, opened by the button under its warning.
        new($"{Agent}.AgentModule", "Instance", $"{Agent}.AgentModule*()"),
        new($"{Agent}.AgentModule", "GetAgentByInternalId", $"{Agent}.AgentInterface*({Agent}.AgentId)"),
        new($"{Agent}.AgentInterface", "Show", "void()"),
        new($"{Agent}.AgentBannerEditor", "Instance", $"{Agent}.AgentBannerEditor*()"),
        new($"{Agent}.AgentBannerEditor", "OpenForGearset", "void(int32)"),
        new("FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule", "Instance", "FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule*()"),
        new("FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule", "CurrentGearsetIndex", "int32"),
    ], allowEventDelegate: true, writable: [KeepsPieces]);

    private const string GameNs = "FFXIVClientStructs.FFXIV.Client.Game";

    public const string NotifyGateway = "Zenith.Services.Notifier";

    /// <summary>R-427: the notifications may play the game's chat sounds, nothing else.</summary>
    public static ReadOnlyPolicy Notify { get; } = new(NotifyGateway,
    [
        new("FFXIVClientStructs.FFXIV.Client.UI.UIGlobals", "PlayChatSoundEffect", "void(uint32)"),
    ]);

    public const string SampleGateway = "Zenith.Ui.Native.RollPlayer";

    /// <summary>
    /// R-1437: the sample of an orchestrion roll, on the player's own machine, after a click (asked for by the user on 2026-12-24).
    /// Never PlayTrack, which may write to the server.
    /// </summary>
    public static ReadOnlyPolicy Sample { get; } = new(SampleGateway,
    [
        new($"{GameNs}.OrchestrionManager", "PlaySample", "void(uint16)"),
        new($"{GameNs}.OrchestrionManager", "StopSample", "void()"),
    ]);

    public const string ShopGateway = "Zenith.Game.ShopTint";

    private const string Nodes = "FFXIVClientStructs.FFXIV.Component.GUI";

    /// <summary>R-1962, R-1991: the symbols before the names of the shops, on the player's own screen (asked for by the user on 2026-12-28). It writes nothing else.</summary>
    public static ReadOnlyPolicy Shops { get; } = new(ShopGateway,
    [
        new($"{Nodes}.AtkUnitBase", "UldManager", $"{Nodes}.AtkUldManager", AddressAllowed: true),
        new($"{Nodes}.AtkComponentBase", "UldManager", $"{Nodes}.AtkUldManager", AddressAllowed: true),
        new($"{Nodes}.AtkUldManager", "NodeList", $"{Nodes}.AtkResNode**"),
        new($"{Nodes}.AtkUldManager", "NodeListCount", "uint16"),
        new($"{Nodes}.AtkResNode", "Type", $"{Nodes}.NodeType"),
        new($"{Nodes}.AtkResNode", "IsVisible", "boolean()"),
        new($"{Nodes}.AtkComponentNode", "Component", $"{Nodes}.AtkComponentBase*"),
        new($"{Nodes}.AtkTextNode", "NodeText", "FFXIVClientStructs.FFXIV.Client.System.String.Utf8String", AddressAllowed: true),
        new("FFXIVClientStructs.FFXIV.Client.System.String.Utf8String", "AsSpan", "System.ReadOnlySpan`1<byte>()"),
        new($"{Nodes}.AtkTextNode", "SetText", "void(System.ReadOnlySpan`1<byte>)"), // R-1991: the same name after a symbol
    ]);

    public const string TooltipGateway = "Zenith.Ui.Native.ItemTooltip";

    /// <summary>R-2071, R-2072, R-2080: the star before a name and the count before the description of a container, on the player's own screen (asked for by the user on 2026-12-29), and where this text is, only read. It writes nothing else.</summary>
    public static ReadOnlyPolicy Tooltip { get; } = new(TooltipGateway,
    [
        new($"{Nodes}.StringArrayData", "Size", "int32"),
        new($"{Nodes}.StringArrayData", "StringArray", "InteropGenerator.Runtime.CStringPointer*"),
        new($"{Nodes}.StringArrayData", "SetValue", "void(int32,System.ReadOnlySpan`1<byte>,boolean,boolean,boolean)"),
        new("FFXIVClientStructs.FFXIV.Client.UI.AddonItemDetail", "DescriptionText", $"{Nodes}.AtkTextNode*"),
        new("FFXIVClientStructs.FFXIV.Client.UI.AddonItemDetail", "GlamourItemName", "FFXIVClientStructs.FFXIV.Client.System.String.Utf8String", AddressAllowed: true), // R-2470: only read
        new($"{Nodes}.AtkTextNode", "X", "single"),
        new($"{Nodes}.AtkTextNode", "Y", "single"),
        new($"{Nodes}.AtkTextNode", "Width", "uint16"),
        new($"{Nodes}.AtkTextNode", "NodeText", "FFXIVClientStructs.FFXIV.Client.System.String.Utf8String", AddressAllowed: true),
        new("FFXIVClientStructs.FFXIV.Client.System.String.Utf8String", "AsSpan", "System.ReadOnlySpan`1<byte>()"),
    ]);

    /// <summary>The read-only policy everywhere but in the item menu and the notifier, their own policy there (R-94, R-98, R-427).</summary>
    public static IReadOnlyList<string> Violations(IEnumerable<IlInstruction> instructions)
    {
        var all = instructions.ToList();
        static bool In(IlInstruction i, string gateway) => i.CallerType == gateway || i.CallerType.StartsWith(gateway + "+", StringComparison.Ordinal);
        return
        [
            .. Instance.Violations(all.Where(i => !In(i, MenuGateway) && !In(i, NotifyGateway) && !In(i, SampleGateway) && !In(i, ShopGateway) && !In(i, TooltipGateway))),
            .. Menu.Violations(all.Where(i => In(i, MenuGateway))),
            .. Notify.Violations(all.Where(i => In(i, NotifyGateway))),
            .. Sample.Violations(all.Where(i => In(i, SampleGateway))),
            .. Shops.Violations(all.Where(i => In(i, ShopGateway))),
            .. Tooltip.Violations(all.Where(i => In(i, TooltipGateway))),
        ];
    }
}

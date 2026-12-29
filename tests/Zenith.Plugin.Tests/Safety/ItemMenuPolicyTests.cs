namespace Zenith.Plugin.Tests.Safety;

/// <summary>Spec R-98: the item menu may use exactly its four game members, and nobody else may.</summary>
[Trait("Feature", "F32")]
public sealed class ItemMenuPolicyTests
{
    private const string Agent = "FFXIVClientStructs.FFXIV.Client.UI.Agent";

    private static readonly MemberTarget TryOn = PolicyTestData.Game($"{Agent}.AgentTryon", "TryOn", "boolean(uint32,uint32,byte,byte,uint32,boolean)");

    private static readonly MemberTarget EventDelegate = PolicyTestData.Game(ReadOnlyPolicy.EventDelegate, ".ctor", "void(object,intptr)");

    private static IlInstruction InMenu(string opCode, MemberTarget target, string caller = PluginPolicy.MenuGateway) => new(caller, "Run", opCode, target);

    [Fact]
    [Trait("Spec", "R-98")]
    public void Menu_members_pass_in_the_menu_and_its_closures()
    {
        Assert.Empty(PluginPolicy.Violations([InMenu("call", TryOn), InMenu("newobj", EventDelegate, PluginPolicy.MenuGateway + "+<>c__DisplayClass1_0")]));
    }
}

[Trait("Feature", "F32")]
[Trait("Category", "Adversarial")]
public sealed class ItemMenuPolicyAdversarialTests
{
    private const string Agent = "FFXIVClientStructs.FFXIV.Client.UI.Agent";

    private static IlInstruction At(string caller, string opCode, MemberTarget target) => new(caller, "Run", opCode, target);

    [Fact]
    [Trait("Spec", "R-98")]
    public void Try_on_outside_the_menu_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At("Zenith.Ui.Native.SectionPage", "call",
            PolicyTestData.Game($"{Agent}.AgentTryon", "TryOn", "boolean(uint32,uint32,byte,byte,uint32,boolean)"))]));

    [Fact]
    [Trait("Spec", "R-98")]
    public void Other_game_members_in_the_menu_are_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.MenuGateway, "call",
            PolicyTestData.Game($"{Agent}.AgentInventoryContext", "Instance", $"{Agent}.AgentInventoryContext*()"))]));

    [Fact]
    [Trait("Spec", "R-98")]
    public void The_menu_cannot_write_game_fields()
        => Assert.Contains(PluginPolicy.Violations([At(PluginPolicy.MenuGateway, "stfld",
            PolicyTestData.Game($"{Agent}.AgentRecipeNote", "Instance", $"{Agent}.AgentRecipeNote*()", TargetKind.Field))]), v => v.StartsWith("R-95", StringComparison.Ordinal));

    [Theory]
    [Trait("Spec", "R-1711")]
    [InlineData(PluginPolicy.MenuGateway, "SaveDeleteOutfit", true)]
    [InlineData(PluginPolicy.MenuGateway, "DisplayGear", false)]
    [InlineData(PluginPolicy.Gateway, "SaveDeleteOutfit", false)]
    [InlineData(PluginPolicy.ShopGateway, "SaveDeleteOutfit", false)]
    public void Only_the_option_of_the_fitting_window_is_written(string caller, string field, bool passes)
        => Assert.Equal(passes, PluginPolicy.Violations([At(caller, "stfld", PolicyTestData.Game($"{Agent}.AgentTryon", field, "boolean", TargetKind.Field))]).Count == 0);

    [Fact]
    [Trait("Spec", "R-98")]
    public void The_gateway_still_cannot_build_event_delegates()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.Gateway, "newobj",
            PolicyTestData.Game(ReadOnlyPolicy.EventDelegate, ".ctor", "void(object,intptr)"))]));

    [Fact]
    [Trait("Spec", "R-98")]
    public void Other_delegates_stay_forbidden_in_the_menu()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.MenuGateway, "newobj",
            PolicyTestData.Game("FFXIVClientStructs.FFXIV.Component.GUI.AtkUnitBase+Delegates+Draw", ".ctor", "void(object,intptr)"))]));

    [Theory]
    [Trait("Spec", "R-630")]
    [InlineData(PluginPolicy.MenuGateway, 0)]
    [InlineData("Zenith.Ui.Native.QuestInfoRowNode", 1)]
    public void Compare_passes_only_in_the_menu(string caller, int violations)
        => Assert.Equal(violations, PluginPolicy.Violations([At(caller, "call", PolicyTestData.Game($"{Agent}.AgentItemComp", "CompareItem", "void(uint16,uint32,byte,byte)"))]).Count);

    [Fact]
    [Trait("Spec", "R-98")]
    public void A_look_alike_menu_class_gets_no_exception()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.MenuGateway + "Evil", "call",
            PolicyTestData.Game($"{Agent}.AgentTryon", "TryOn", "boolean(uint32,uint32,byte,byte,uint32,boolean)"))]));

    private const string Game = "FFXIVClientStructs.FFXIV.Client.Game";

    private static readonly MemberTarget UseAction = PolicyTestData.Game($"{Game}.ActionManager", "UseAction",
        $"boolean({Game}.ActionType,uint32,uint64,uint32,{Game}.ActionManager+UseActionMode,uint32,boolean*)");

    [Fact]
    [Trait("Spec", "R-337")]
    public void Use_action_outside_the_menu_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At("Zenith.Ui.Native.SectionPage", "call", UseAction)]));

    [Fact]
    [Trait("Spec", "R-337")]
    public void Use_action_in_the_menu_passes_but_not_its_other_overloads()
    {
        Assert.Empty(PluginPolicy.Violations([At(PluginPolicy.MenuGateway, "call", UseAction)]));
        Assert.Single(PluginPolicy.Violations([At(PluginPolicy.MenuGateway, "call",
            PolicyTestData.Game($"{Game}.ActionManager", "UseActionLocation", $"boolean({Game}.ActionType,uint32,uint64,System.Numerics.Vector3*,uint32,uint8)"))]));
    }

    [Fact]
    [Trait("Spec", "R-2120")]
    public void An_emote_is_performed_by_the_menu_only()
    {
        var execute = PolicyTestData.Game("FFXIVClientStructs.FFXIV.Client.UI.Agent.AgentEmote", "ExecuteEmote", $"void(uint16,{Game}.Control.EmoteController+PlayEmoteOption*,boolean,boolean)");
        Assert.Empty(PluginPolicy.Violations([At(PluginPolicy.MenuGateway, "call", execute)]));
        Assert.Single(PluginPolicy.Violations([At("Zenith.Ui.Native.LogbookAddon", "call", execute)]));
    }

    [Fact]
    [Trait("Spec", "R-98")]
    public void The_delegate_invoke_is_not_allowed()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.MenuGateway, "callvirt",
            PolicyTestData.Game(ReadOnlyPolicy.EventDelegate, "Invoke", "void()"))]));
}

/// <summary>Spec R-361: the achievements window may be opened from the item menu only, and only shown.</summary>
[Trait("Feature", "F36")]
public sealed class AchievementMenuPolicyTests
{
    private const string Agent = "FFXIVClientStructs.FFXIV.Client.UI.Agent";

    private static readonly MemberTarget Instance = PolicyTestData.Game($"{Agent}.AgentAchievement", "Instance", $"{Agent}.AgentAchievement*()");
    private static readonly MemberTarget Show = PolicyTestData.Game($"{Agent}.AgentAchievement", "Show", "void()");

    private static IlInstruction At(string caller, MemberTarget target) => new(caller, "Run", "call", target);

    [Fact]
    [Trait("Spec", "R-361")]
    public void Showing_achievements_passes_in_the_menu()
        => Assert.Empty(PluginPolicy.Violations([At(PluginPolicy.MenuGateway, Instance), At(PluginPolicy.MenuGateway, Show)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-361")]
    public void Showing_achievements_elsewhere_is_rejected()
        => Assert.Equal(2, PluginPolicy.Violations([At("Zenith.Ui.Native.SectionPage", Instance), At(PluginPolicy.Gateway, Show)]).Count);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-361")]
    public void Other_achievement_agent_members_are_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.MenuGateway,
            PolicyTestData.Game($"{Agent}.AgentAchievement", "ReceiveEvent", $"FFXIVClientStructs.FFXIV.Component.GUI.AtkValue*(FFXIVClientStructs.FFXIV.Component.GUI.AtkValue*,FFXIVClientStructs.FFXIV.Component.GUI.AtkValue*,uint32,uint64)"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-361")]
    public void Show_with_another_signature_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.MenuGateway, PolicyTestData.Game($"{Agent}.AgentAchievement", "Show", "void(int32)"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-361")]
    public void Hiding_other_agents_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.MenuGateway, PolicyTestData.Game($"{Agent}.AgentEmote", "Show", "void()"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-361")]
    public void Closures_of_the_menu_may_show_achievements()
        => Assert.Empty(PluginPolicy.Violations([At(PluginPolicy.MenuGateway + "+<>c", Show)]));
}

/// <summary>Spec R-393: the game windows opened under a tab's warning, from the item menu's nested class only.</summary>
[Trait("Feature", "F38")]
public sealed class GameWindowsPolicyTests
{
    private const string Agent = "FFXIVClientStructs.FFXIV.Client.UI.Agent";
    private const string Windows = PluginPolicy.MenuGateway + "+GameWindows";

    private static readonly MemberTarget OpenForGearset = PolicyTestData.Game($"{Agent}.AgentBannerEditor", "OpenForGearset", "void(int32)");
    private static readonly MemberTarget Show = PolicyTestData.Game($"{Agent}.AgentInterface", "Show", "void()");

    private static IlInstruction At(string caller, string opCode, MemberTarget target) => new(caller, "Run", opCode, target);

    [Fact]
    [Trait("Spec", "R-393")]
    public void Opening_windows_passes_in_the_nested_class()
        => Assert.Empty(PluginPolicy.Violations([At(Windows, "call", OpenForGearset), At(Windows, "call", Show)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-393")]
    public void Opening_windows_from_a_page_is_rejected()
        => Assert.Equal(2, PluginPolicy.Violations([At("Zenith.Ui.Native.SectionPage", "call", OpenForGearset), At("Zenith.Ui.Native.WarningPanel", "call", Show)]).Count);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-393")]
    public void Hiding_an_agent_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(Windows, "call", PolicyTestData.Game($"{Agent}.AgentInterface", "Hide", "void()"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-393")]
    public void Writing_the_gearset_index_is_rejected()
        => Assert.NotEmpty(PluginPolicy.Violations([At(Windows, "stfld",
            PolicyTestData.Game("FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule", "CurrentGearsetIndex", "int32", TargetKind.Field))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-393")]
    public void Equipping_a_gearset_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(Windows, "call",
            PolicyTestData.Game("FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule", "EquipGearset", "int32(int32,byte)"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-393")]
    public void Other_banner_editor_members_are_rejected()
        => Assert.Single(PluginPolicy.Violations([At(Windows, "call", PolicyTestData.Game($"{Agent}.AgentBannerEditor", "Hide", "void()"))]));
}

/// <summary>Spec R-408: the gearsets are only read, from the game state reader.</summary>
[Trait("Feature", "F39")]
public sealed class GearsetReadPolicyTests
{
    private const string Gearsets = "FFXIVClientStructs.FFXIV.Client.UI.Misc.RaptureGearsetModule";

    private static readonly MemberTarget GetGearset = PolicyTestData.Game(Gearsets, "GetGearset", $"{Gearsets}+GearsetEntry*(int32)");
    private static readonly MemberTarget ItemId = PolicyTestData.Game($"{Gearsets}+GearsetItem", "ItemId", "uint32", TargetKind.Field);

    private static IlInstruction At(string caller, string opCode, MemberTarget target) => new(caller, "ReadGearsets", opCode, target);

    [Fact]
    [Trait("Spec", "R-408")]
    public void Reading_gearsets_passes_in_the_reader()
        => Assert.Empty(PluginPolicy.Violations([At(PluginPolicy.Gateway, "call", GetGearset), At(PluginPolicy.Gateway, "ldfld", ItemId)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-408")]
    public void Writing_a_gearset_item_is_rejected()
        => Assert.NotEmpty(PluginPolicy.Violations([At(PluginPolicy.Gateway, "stfld", ItemId)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-408")]
    public void Equipping_a_gearset_from_the_reader_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.Gateway, "call", PolicyTestData.Game(Gearsets, "EquipGearset", "int32(int32,byte)"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-408")]
    public void Deleting_a_gearset_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.Gateway, "call", PolicyTestData.Game(Gearsets, "DeleteGearset", "void(int32)"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-408")]
    public void Reading_gearsets_outside_the_reader_is_rejected()
        => Assert.Equal(2, PluginPolicy.Violations([At("Zenith.Ui.AdviceView", "call", GetGearset), At("Zenith.Ui.Native.AdvicePage", "ldfld", ItemId)]).Count);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-408")]
    public void Taking_a_gearset_item_address_is_rejected()
        => Assert.NotEmpty(PluginPolicy.Violations([At(PluginPolicy.Gateway, "ldflda", ItemId)]));
}

/// <summary>Spec R-427: the chat sounds, from the notifier only.</summary>
[Trait("Feature", "F40")]
public sealed class NotifierPolicyTests
{
    private const string Globals = "FFXIVClientStructs.FFXIV.Client.UI.UIGlobals";
    private const string Sound = PluginPolicy.NotifyGateway + "+Sound";

    private static readonly MemberTarget Play = PolicyTestData.Game(Globals, "PlayChatSoundEffect", "void(uint32)");

    private static IlInstruction At(string caller, string opCode, MemberTarget target) => new(caller, "Play", opCode, target);

    [Fact]
    [Trait("Spec", "R-427")]
    public void Playing_a_chat_sound_passes_in_the_notifier()
        => Assert.Empty(PluginPolicy.Violations([At(Sound, "call", Play), At(PluginPolicy.NotifyGateway, "call", Play)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-427")]
    public void Playing_a_sound_elsewhere_is_rejected()
        => Assert.Equal(2, PluginPolicy.Violations([At("Zenith.Ui.Native.SettingsPage", "call", Play), At(PluginPolicy.MenuGateway, "call", Play)]).Count);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-427")]
    public void Other_ui_globals_are_rejected_in_the_notifier()
        => Assert.Single(PluginPolicy.Violations([At(Sound, "call", PolicyTestData.Game(Globals, "PlaySoundEffect", "void(uint32,int64,int64,byte)"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-427")]
    public void Reading_game_state_from_the_notifier_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.NotifyGateway, "call",
            PolicyTestData.Game("FFXIVClientStructs.FFXIV.Client.Game.InventoryManager", "Instance", "FFXIVClientStructs.FFXIV.Client.Game.InventoryManager*()"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-427")]
    public void Item_menu_actions_are_rejected_in_the_notifier()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.NotifyGateway, "call",
            PolicyTestData.Game("FFXIVClientStructs.FFXIV.Client.UI.Agent.AgentTryon", "TryOn", "boolean(uint32,uint32,byte,uint32,uint32,byte)"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-427")]
    public void A_look_alike_type_name_is_not_the_notifier()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.NotifyGateway + "Fake", "call", Play)]));
}

/// <summary>Spec R-414: the open retainer's name is only read, from the game state reader.</summary>
[Trait("Feature", "F39")]
public sealed class RetainerNamePolicyTests
{
    private const string Manager = "FFXIVClientStructs.FFXIV.Client.Game.RetainerManager";

    private static readonly MemberTarget Active = PolicyTestData.Game(Manager, "GetActiveRetainer", $"{Manager}+Retainer*()");
    private static readonly MemberTarget Name = PolicyTestData.Game($"{Manager}+Retainer", "get_NameString", "string()");

    private static IlInstruction At(string caller, string opCode, MemberTarget target) => new(caller, "Read", opCode, target);

    [Fact]
    [Trait("Spec", "R-414")]
    public void Reading_the_name_passes_in_the_reader()
        => Assert.Empty(PluginPolicy.Violations([At(PluginPolicy.Gateway, "call", Active), At(PluginPolicy.Gateway, "call", Name)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-414")]
    public void Reading_the_name_elsewhere_is_rejected()
        => Assert.Equal(2, PluginPolicy.Violations([At("Zenith.Ui.AdviceView", "call", Active), At("Zenith.Ui.Native.AdvicePage", "call", Name)]).Count);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-414")]
    public void Setting_the_name_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.Gateway, "call", PolicyTestData.Game($"{Manager}+Retainer", "set_NameString", "void(string)"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-414")]
    public void Writing_the_raw_name_is_rejected()
        => Assert.NotEmpty(PluginPolicy.Violations([At(PluginPolicy.Gateway, "stfld", PolicyTestData.Game($"{Manager}+Retainer", "Name", "uint8", TargetKind.Field))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-414")]
    public void Requesting_venture_timers_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.Gateway, "call", PolicyTestData.Game(Manager, "RequestVenturesTimers", "void(native int)"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-414")]
    public void Reading_the_name_from_the_notifier_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.NotifyGateway, "call", Name)]));
}

[Trait("Feature", "F43")]
public sealed class FishReadPolicyTests
{
    private const string State = "FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState";

    private static readonly MemberTarget IsFishCaught = PolicyTestData.Game(State, "IsFishCaught", "boolean(uint32)");
    private static readonly MemberTarget IsSpearfishCaught = PolicyTestData.Game(State, "IsSpearfishCaught", "boolean(uint32)");
    private static readonly MemberTarget IsLoaded = PolicyTestData.Game(State, "IsLoaded", "boolean", TargetKind.Field);

    private static IlInstruction At(string caller, string opCode, MemberTarget target) => new(caller, "ReadCaughtFish", opCode, target);

    [Fact]
    [Trait("Spec", "R-464")]
    public void Reading_caught_fish_passes_in_the_reader()
        => Assert.Empty(PluginPolicy.Violations([At(PluginPolicy.Gateway, "call", IsFishCaught), At(PluginPolicy.Gateway, "call", IsSpearfishCaught), At(PluginPolicy.Gateway, "ldfld", IsLoaded)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-468")]
    public void Writing_the_loaded_flag_is_rejected()
        => Assert.NotEmpty(PluginPolicy.Violations([At(PluginPolicy.Gateway, "stfld", IsLoaded)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-468")]
    public void Taking_the_address_of_the_loaded_flag_is_rejected()
        => Assert.NotEmpty(PluginPolicy.Violations([At(PluginPolicy.Gateway, "ldflda", IsLoaded)]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-468")]
    public void Reading_fish_outside_the_reader_is_rejected()
        => Assert.Equal(2, PluginPolicy.Violations([At("Zenith.Services.CollectibleTracker", "call", IsFishCaught), At("Zenith.Ui.CollectibleTab", "call", IsSpearfishCaught)]).Count);

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-468")]
    public void Another_player_state_query_is_rejected()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.Gateway, "call", PolicyTestData.Game(State, "IsMcGuffinUnlocked", "boolean(uint32)"))]));

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-466")]
    public void The_game_adventure_query_is_not_allowed()
        => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.Gateway, "call", PolicyTestData.Game(State, "IsAdventureComplete", "boolean(uint32)"))]));
}

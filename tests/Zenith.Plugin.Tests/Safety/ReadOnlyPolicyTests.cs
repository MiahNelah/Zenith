namespace Zenith.Plugin.Tests.Safety;

internal static class PolicyTestData
{
    public const string Gateway = "Zenith.Game.GameStateReader";
    public const string Mirage = "FFXIVClientStructs.FFXIV.Client.Game.MirageManager";
    public const string UiState = "FFXIVClientStructs.FFXIV.Client.Game.UI.UIState";

    public static readonly ReadOnlyPolicy Policy = new(Gateway,
    [
        new AllowedMember(Mirage, "Instance", $"{Mirage}*()"),
        new AllowedMember(Mirage, "PrismBoxLoaded", "boolean"),
        new AllowedMember(Mirage, "IsSetSlotUnlocked", "boolean(uint32,int32)"),
        new AllowedMember(UiState, "Cabinet", "FFXIVClientStructs.FFXIV.Client.Game.UI.Cabinet", AddressAllowed: true),
    ]);

    public static MemberTarget Game(string type, string name, string signature, TargetKind kind = TargetKind.Method)
        => new(ReadOnlyPolicy.GameAssembly, type, name, signature, kind);

    public static IlInstruction At(string opCode, MemberTarget? target = null, string caller = Gateway)
        => new(caller, "Read", opCode, target);

    public static IReadOnlyList<string> Check(params IlInstruction[] instructions) => Policy.Violations(instructions);
}

[Trait("Feature", "F10")]
public sealed class ReadOnlyPolicyTests
{
    [Fact]
    [Trait("Spec", "R-90")]
    public void Allowlisted_calls_and_field_reads_from_the_gateway_pass()
        => Assert.Empty(PolicyTestData.Check(
            PolicyTestData.At("call", PolicyTestData.Game(PolicyTestData.Mirage, "Instance", $"{PolicyTestData.Mirage}*()")),
            PolicyTestData.At("ldfld", PolicyTestData.Game(PolicyTestData.Mirage, "PrismBoxLoaded", "boolean", TargetKind.Field)),
            PolicyTestData.At("call", PolicyTestData.Game(PolicyTestData.Mirage, "IsSetSlotUnlocked", "boolean(uint32,int32)")),
            PolicyTestData.At("ldflda", PolicyTestData.Game(PolicyTestData.UiState, "Cabinet", "FFXIVClientStructs.FFXIV.Client.Game.UI.Cabinet", TargetKind.Field)),
            PolicyTestData.At("stloc.0"),
            PolicyTestData.At("call", new MemberTarget("System.Runtime", "System.Span`1<uint32>", "get_Item", "!0&(int32)", TargetKind.Method))));

    [Fact]
    [Trait("Spec", "R-90")]
    public void Unlisted_game_member_is_a_violation()
    {
        var violation = Assert.Single(PolicyTestData.Check(
            PolicyTestData.At("call", PolicyTestData.Game(PolicyTestData.Mirage, "RestorePrismBoxItem", "boolean(uint32)"))));
        Assert.Contains("RestorePrismBoxItem", violation, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Spec", "R-2451")]
    [Trait("Category", "Adversarial")]
    [InlineData("Zenith.Services.WorldHover", "get_MouseOverTarget", 0)]
    [InlineData("Zenith.Services.WorldHover", "set_MouseOverTarget", 1)]
    [InlineData("Zenith.Services.WorldHover", "get_Target", 1)]
    [InlineData("Zenith.Services.WorldHover", "set_Target", 1)]
    [InlineData("Zenith.Services.WorldHover", "set_FocusTarget", 1)]
    [InlineData("Zenith.Plugin", "get_MouseOverTarget", 1)]
    public void Of_the_targets_only_the_one_under_the_mouse_is_read_and_from_one_class(string caller, string member, int refused)
        => Assert.Equal(refused, PolicyTestData.Check(
            PolicyTestData.At("callvirt", new MemberTarget("Dalamud", "Dalamud.Plugin.Services.ITargetManager", member, "x()", TargetKind.Method), caller)).Count);

    [Fact]
    [Trait("Spec", "R-92")]
    public void Hooks_signatures_and_command_execution_are_violations()
    {
        var violations = PolicyTestData.Check(
            PolicyTestData.At("callvirt", new MemberTarget("Dalamud", "Dalamud.Plugin.Services.IGameInteropProvider", "HookFromAddress", "x()", TargetKind.Method), "Zenith.Plugin"),
            PolicyTestData.At("callvirt", new MemberTarget("Dalamud", "Dalamud.Plugin.Services.ISigScanner", "ScanText", "x()", TargetKind.Method), "Zenith.Plugin"),
            PolicyTestData.At("callvirt", new MemberTarget("Dalamud", "Dalamud.Plugin.Services.ICommandManager", "ProcessCommand", "boolean(string)", TargetKind.Method), "Zenith.Plugin"),
            PolicyTestData.At("callvirt", new MemberTarget("Dalamud", "Dalamud.Plugin.Services.ICommandManager", "AddHandler", "boolean(string,x)", TargetKind.Method), "Zenith.Plugin"));

        Assert.Equal(3, violations.Count);
    }
}

[Trait("Feature", "F10")]
[Trait("Category", "Adversarial")]
public sealed class ReadOnlyPolicyAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-93")]
    public void Overload_of_an_allowed_member_with_another_signature_is_rejected()
        => Assert.Single(PolicyTestData.Check(
            PolicyTestData.At("call", PolicyTestData.Game(PolicyTestData.Mirage, "IsSetSlotUnlocked", "boolean(uint32,int32,boolean)"))));

    [Fact]
    [Trait("Spec", "R-91")]
    public void Setter_is_rejected_even_if_someone_allowlists_it()
    {
        var policy = new ReadOnlyPolicy(PolicyTestData.Gateway, [new AllowedMember(PolicyTestData.Mirage, "set_Flag", "void(boolean)")]);
        Assert.Single(policy.Violations([PolicyTestData.At("call", PolicyTestData.Game(PolicyTestData.Mirage, "set_Flag", "void(boolean)"))]));
    }

    [Theory]
    [Trait("Spec", "R-91")]
    [InlineData("MemberFunctionPointers")]
    [InlineData("Addresses")]
    [InlineData("Delegates")]
    [InlineData("StaticAddressPointers")]
    public void Raw_function_pointer_tables_are_rejected_even_if_allowlisted(string nested)
    {
        var type = $"{PolicyTestData.Mirage}+{nested}";
        var policy = new ReadOnlyPolicy(PolicyTestData.Gateway, [new AllowedMember(type, "RestorePrismBoxItem", "x")]);
        Assert.Single(policy.Violations([PolicyTestData.At("ldsfld", PolicyTestData.Game(type, "RestorePrismBoxItem", "x", TargetKind.Field))]));
    }

    [Fact]
    [Trait("Spec", "R-94")]
    public void Allowed_member_used_outside_the_gateway_is_rejected()
    {
        var instance = PolicyTestData.Game(PolicyTestData.Mirage, "Instance", $"{PolicyTestData.Mirage}*()");

        Assert.Single(PolicyTestData.Check(PolicyTestData.At("call", instance, "Zenith.Ui.MainWindow")));
        Assert.Single(PolicyTestData.Check(PolicyTestData.At("call", instance, "Zenith.Game.GameStateReaderX")));
        Assert.Empty(PolicyTestData.Check(PolicyTestData.At("call", instance, PolicyTestData.Gateway + "+<>c")));
    }

    [Theory]
    [Trait("Spec", "R-95")]
    [InlineData("stind.i4")]
    [InlineData("stind.ref")]
    [InlineData("stobj")]
    [InlineData("initobj")]
    [InlineData("cpobj")]
    [InlineData("cpblk")]
    [InlineData("initblk")]
    [InlineData("calli")]
    public void Indirect_writes_and_raw_calls_inside_the_gateway_are_rejected(string opCode)
    {
        Assert.Single(PolicyTestData.Check(PolicyTestData.At(opCode)));
        Assert.Single(PolicyTestData.Check(PolicyTestData.At(opCode, caller: PolicyTestData.Gateway + "+<>c__DisplayClass0_0")));
        Assert.Empty(PolicyTestData.Check(PolicyTestData.At(opCode, caller: "Zenith.Ui.MainWindow")));
    }

    [Theory]
    [Trait("Spec", "R-95")]
    [InlineData("stfld")]
    [InlineData("stsfld")]
    [InlineData("ldflda")]
    [InlineData("ldsflda")]
    public void Writes_or_address_of_allowed_game_fields_are_rejected(string opCode)
        => Assert.Single(PolicyTestData.Check(PolicyTestData.At(opCode, PolicyTestData.Game(PolicyTestData.Mirage, "PrismBoxLoaded", "boolean", TargetKind.Field))));

    [Fact]
    [Trait("Spec", "R-95")]
    public void Address_of_an_address_allowed_field_is_accepted_but_writing_it_is_not()
    {
        var cabinet = PolicyTestData.Game(PolicyTestData.UiState, "Cabinet", "FFXIVClientStructs.FFXIV.Client.Game.UI.Cabinet", TargetKind.Field);

        Assert.Empty(PolicyTestData.Check(PolicyTestData.At("ldflda", cabinet)));
        Assert.Single(PolicyTestData.Check(PolicyTestData.At("stfld", cabinet)));
    }

    [Fact]
    public void Type_tokens_and_lookalike_assemblies_are_judged_correctly()
    {
        // ldtoken/sizeof on a game type is harmless; a type whose assembly merely contains the name is not the game.
        Assert.Empty(PolicyTestData.Check(PolicyTestData.At("sizeof", PolicyTestData.Game(PolicyTestData.Mirage, "", "", TargetKind.Type))));
        Assert.Empty(PolicyTestData.Check(PolicyTestData.At("call", new MemberTarget("FFXIVClientStructs.Fake", PolicyTestData.Mirage, "Restore", "x", TargetKind.Method), "Zenith.Ui.MainWindow")));
        Assert.Single(PolicyTestData.Check(PolicyTestData.At("call", new MemberTarget("ffxivclientstructs", PolicyTestData.Mirage, "Restore", "x", TargetKind.Method))));
    }
}

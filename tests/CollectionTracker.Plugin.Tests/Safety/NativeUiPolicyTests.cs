using System.Reflection;

namespace CollectionTracker.Plugin.Tests.Safety;

internal static class NativeIl
{
    public static IlInstruction Call(string caller, string assembly = NativeUiPolicy.ToolkitAssembly, TargetKind kind = TargetKind.Method)
        => new(caller, "Build", kind == TargetKind.Type ? "ldtoken" : "call",
            new MemberTarget(assembly, "KamiToolKit.UI.Nodes.TextNode", kind == TargetKind.Type ? string.Empty : "set_String", "void(Lumina.Text.ReadOnly.ReadOnlySeString)", kind));
}

[Trait("Feature", "F10")]
public sealed class NativeUiPolicyTests
{
    private static string PluginPath => typeof(NativeUiPolicyTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "PluginAssemblyPath").Value!;

    [Fact]
    [Trait("Spec", "R-97")]
    public void The_real_plugin_confines_the_toolkit_to_the_native_namespace()
    {
        var il = IlScanner.Scan(PluginPath);
        Assert.Contains(il, i => i.Target is { } t && string.Equals(t.Assembly, NativeUiPolicy.ToolkitAssembly, StringComparison.OrdinalIgnoreCase)); // not vacuous
        var violations = NativeUiPolicy.Violations(il);
        Assert.True(violations.Count == 0, "R-97 violations:\n" + string.Join("\n", violations));
    }

    [Fact]
    [Trait("Spec", "R-469")]
    public void The_wish_star_shows_the_clickable_cursor()
        => Assert.Contains(IlScanner.Scan(PluginPath), i =>
            i.CallerType == $"{NativeUiPolicy.Namespace}.WishStarNode" && i.CallerMethod == ".ctor" && i.Target?.Name == "set_ShowClickableCursor");

    [Fact]
    [Trait("Spec", "R-97")]
    public void Calls_from_the_native_namespace_are_allowed()
        => Assert.Empty(NativeUiPolicy.Violations([NativeIl.Call($"{NativeUiPolicy.Namespace}.NativeWindow"), NativeIl.Call($"{NativeUiPolicy.Namespace}.Rows.EmoteRow")]));
}

[Trait("Feature", "F10")]
[Trait("Category", "Adversarial")]
public sealed class NativeUiPolicyAdversarialTests
{
    [Theory]
    [InlineData("CollectionTracker.Plugin")]
    [InlineData("CollectionTracker.Ui.MainWindow")]
    [InlineData("CollectionTracker.Ui.NativeEvil.Window")] // look-alike namespace
    [InlineData("CollectionTracker.Ui.Native")] // a type named like the namespace is not inside it
    [InlineData("CollectionTracker.Game.GameStateReader")]
    [InlineData("Other.CollectionTracker.Ui.Native.Window")]
    [Trait("Spec", "R-97")]
    public void Toolkit_use_outside_the_namespace_is_a_violation(string caller)
        => Assert.Single(NativeUiPolicy.Violations([NativeIl.Call(caller)]), v => v.Contains("R-97", StringComparison.Ordinal) && v.Contains(caller, StringComparison.Ordinal));

    [Fact]
    [Trait("Spec", "R-97")]
    public void Compiler_generated_closures_of_native_types_are_inside()
        => Assert.Empty(NativeUiPolicy.Violations([NativeIl.Call($"{NativeUiPolicy.Namespace}.NativeWindow+<>c__DisplayClass4_0")]));

    [Fact]
    [Trait("Spec", "R-97")]
    public void Assembly_name_is_compared_without_case()
        => Assert.NotEmpty(NativeUiPolicy.Violations([NativeIl.Call("CollectionTracker.Plugin", "kamitoolkit")]));

    [Fact]
    [Trait("Spec", "R-97")]
    public void Type_tokens_count_as_references()
        => Assert.NotEmpty(NativeUiPolicy.Violations([NativeIl.Call("CollectionTracker.Plugin", kind: TargetKind.Type)]));

    [Fact]
    [Trait("Spec", "R-97")]
    public void Look_alike_assembly_is_not_the_toolkit()
        => Assert.Empty(NativeUiPolicy.Violations([NativeIl.Call("CollectionTracker.Plugin", "KamiToolKit.Extras")]));

    [Fact]
    [Trait("Spec", "R-97")]
    public void Native_namespace_still_may_not_touch_game_structs_directly()
    {
        // R-94 keeps applying: the native UI goes through the toolkit, never through FFXIVClientStructs itself.
        var direct = new IlInstruction($"{NativeUiPolicy.Namespace}.NativeWindow", "OnSetup", "call",
            new MemberTarget(ReadOnlyPolicy.GameAssembly, "FFXIVClientStructs.FFXIV.Component.GUI.AtkUnitBase", "SetPosition", "void(int16,int16)", TargetKind.Method));
        Assert.Contains(PluginPolicy.Instance.Violations([direct]), v => v.Contains("R-94", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "R-97")]
    public void Instructions_without_target_are_ignored()
        => Assert.Empty(NativeUiPolicy.Violations([new IlInstruction("CollectionTracker.Plugin", "Run", "stind.i4", null)]));
}

namespace Zenith.Plugin.Tests.Safety;

[Trait("Feature", "F206")]
[Trait("Category", "Adversarial")]
public sealed class ShopPolicyTests
{
    private const string Text = "FFXIVClientStructs.FFXIV.Component.GUI.AtkTextNode";
    private const string Node = "FFXIVClientStructs.FFXIV.Component.GUI.AtkResNode";
    private const string Colour = "FFXIVClientStructs.FFXIV.Client.Graphics.ByteColor";

    private static IReadOnlyList<string> Write(string caller, string type, string field, string signature, string code = "stfld")
        => PluginPolicy.Violations([new IlInstruction(caller, "Paint", code, new MemberTarget(ReadOnlyPolicy.GameAssembly, type, field, signature, TargetKind.Field))]);

    [Fact]
    [Trait("Spec", "R-1962")]
    public void Only_the_colour_of_a_text_is_written_and_only_there()
    {
        Assert.Empty(Write(PluginPolicy.ShopGateway, Text, "TextColor", Colour));
        Assert.NotEmpty(Write(PluginPolicy.ShopGateway, Node, "AddRed", "int16"));
        Assert.NotEmpty(Write(PluginPolicy.ShopGateway, Node, "ScreenX", "single"));
        Assert.NotEmpty(Write(PluginPolicy.ShopGateway, Node, "Width", "uint16"));
        Assert.NotEmpty(Write(PluginPolicy.ShopGateway, Text, "FontSize", "byte"));
        Assert.NotEmpty(Write(PluginPolicy.ShopGateway, "FFXIVClientStructs.FFXIV.Component.GUI.AtkUldManager", "NodeListCount", "uint16"));
        Assert.NotEmpty(Write(PluginPolicy.ShopGateway, Text, "TextColor", Colour, "ldflda"));
        Assert.NotEmpty(Write(PluginPolicy.Gateway, Text, "TextColor", Colour));
        Assert.NotEmpty(Write(PluginPolicy.MenuGateway, Text, "TextColor", Colour));
        Assert.NotEmpty(Write("Zenith.Ui.Native.LootAddon", Text, "TextColor", Colour));
    }

    [Fact]
    [Trait("Spec", "R-1991")]
    public void Only_the_shops_have_their_texts_written()
    {
        static IReadOnlyList<string> Set(string caller) => PluginPolicy.Violations(
            [new IlInstruction(caller, "Paint", "call", new MemberTarget(ReadOnlyPolicy.GameAssembly, Text, "SetText", "void(System.ReadOnlySpan`1<byte>)", TargetKind.Method))]);
        Assert.Empty(Set(PluginPolicy.ShopGateway));
        Assert.NotEmpty(Set(PluginPolicy.Gateway));
        Assert.NotEmpty(Set(PluginPolicy.MenuGateway));
    }
}

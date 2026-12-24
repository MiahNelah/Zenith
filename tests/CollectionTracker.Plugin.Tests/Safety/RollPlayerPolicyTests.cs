namespace CollectionTracker.Plugin.Tests.Safety;

/// <summary>Spec R-1437: the sample of a roll, from its own class only.</summary>
[Trait("Feature", "F152")]
[Trait("Spec", "R-1437")]
public sealed class RollPlayerPolicyTests
{
    private const string Manager = "FFXIVClientStructs.FFXIV.Client.Game.OrchestrionManager";

    private static readonly MemberTarget Play = PolicyTestData.Game(Manager, "PlaySample", "void(uint16)");
    private static readonly MemberTarget Stop = PolicyTestData.Game(Manager, "StopSample", "void()");

    private static IlInstruction At(string caller, MemberTarget target) => new(caller, "Run", "call", target);

    [Fact]
    public void The_sample_passes_in_its_class() => Assert.Empty(PluginPolicy.Violations([At(PluginPolicy.SampleGateway, Play), At(PluginPolicy.SampleGateway, Stop)]));

    [Theory]
    [Trait("Category", "Adversarial")]
    [InlineData(PluginPolicy.Gateway)]
    [InlineData(PluginPolicy.MenuGateway)]
    [InlineData(PluginPolicy.NotifyGateway)]
    [InlineData(PluginPolicy.SampleGateway + "Fake")]
    public void It_is_rejected_elsewhere(string caller) => Assert.Equal(2, PluginPolicy.Violations([At(caller, Play), At(caller, Stop)]).Count);

    [Theory]
    [Trait("Category", "Adversarial")]
    [InlineData("PlayTrack", "void(uint16)")]
    [InlineData("StopCurrentTrack", "void()")]
    [InlineData("PlaySample", "void(uint32)")]
    public void Nothing_else_of_the_orchestrion_passes(string name, string signature) => Assert.Single(PluginPolicy.Violations([At(PluginPolicy.SampleGateway, PolicyTestData.Game(Manager, name, signature))]));
}

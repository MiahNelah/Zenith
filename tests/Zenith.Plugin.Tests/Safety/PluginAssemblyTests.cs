using System.Reflection;

namespace Zenith.Plugin.Tests.Safety;

[Trait("Feature", "F10")]
public sealed class PluginAssemblyTests
{
    private static string PluginPath => typeof(PluginAssemblyTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "PluginAssemblyPath").Value!;

    private static readonly Lazy<IReadOnlyList<IlInstruction>> Plugin = new(() => IlScanner.Scan(PluginPath));

    [Fact]
    [Trait("Spec", "P-0")]
    public void The_real_plugin_satisfies_the_read_only_policy()
    {
        Assert.True(File.Exists(PluginPath), $"Plugin assembly not found at {PluginPath}");
        var violations = PluginPolicy.Violations(Plugin.Value);
        Assert.True(violations.Count == 0, "Read-only violations:\n" + string.Join("\n", violations));
    }

    [Fact]
    [Trait("Spec", "R-90")]
    public void Every_allowlist_entry_is_actually_used()
    {
        // Guards against vacuous success (scanner finding nothing) and against stale, unreviewed entries.
        var used = Plugin.Value
            .Where(i => i.Target is { Assembly: ReadOnlyPolicy.GameAssembly })
            .Select(i => (i.Target!.Type, i.Target.Name, i.Target.Signature))
            .ToHashSet();

        var unused = PluginPolicy.Instance.Allowlist.Concat(PluginPolicy.Menu.Allowlist).Concat(PluginPolicy.Notify.Allowlist).Concat(PluginPolicy.Sample.Allowlist).Where(a => !used.Contains((a.Type, a.Name, a.Signature))).ToList();
        Assert.True(unused.Count == 0, "Unused allowlist entries:\n" + string.Join("\n", unused));
        Assert.NotEmpty(used);
    }

    [Fact]
    [Trait("Spec", "R-96")]
    public void Chat_is_only_used_to_print_locally_from_the_notifier()
    {
        const string chatGui = "Dalamud.Plugin.Services.IChatGui";
        const string notifier = PluginPolicy.NotifyGateway; // R-427: was CompletionNotifier, which now goes through the notifier
        var uses = Plugin.Value.Where(i => i.Target is { } t && t.Type == chatGui && t.Kind != TargetKind.Type).ToList();
        Assert.NotEmpty(uses); // the feature exists: the rule is not checked vacuously
        Assert.All(uses, i =>
        {
            Assert.True(i.CallerType == notifier || i.CallerType.StartsWith(notifier + "+", StringComparison.Ordinal), $"{i.CallerType}::{i.CallerMethod} uses {i.Target}");
            Assert.Equal("Print", i.Target!.Name);
            Assert.Contains("Dalamud.Game.Text.XivChatEntry", i.Target.Signature, StringComparison.Ordinal);
        });
    }
}

/// <summary>Spec R-626: the game's map is opened from one class, by one call.</summary>
[Trait("Feature", "F58")]
public sealed class MapAssemblyTests
{
    private static string PluginPath => typeof(MapAssemblyTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "PluginAssemblyPath").Value!;

    [Fact]
    [Trait("Spec", "R-626")]
    [Trait("Spec", "R-1685")]
    public void The_game_s_interface_service_has_only_these_uses()
    {
        var uses = IlScanner.Scan(PluginPath).Where(i => i.Target is { } t && t.Type == "Dalamud.Plugin.Services.IGameGui" && t.Kind != TargetKind.Type).ToList();
        Assert.Equal(
        [
            ("Zenith.Services.GameItemMenu", "get_HoveredItem"), // R-1701
            ("Zenith.Services.NoticePlace", "GetAddonByName"), // R-1685: where the player put the notices, only read
            ("Zenith.Services.QuestMap", "OpenMapWithMapLink"),
            ("Zenith.Ui.Native.ItemTooltip", "get_HoveredAction"), // R-2443: only read
            ("Zenith.Ui.Native.ItemTooltip", "get_HoveredItem"), // R-2071
        ], uses.Select(i => (i.CallerType, i.Target!.Name)).Order());
    }
}

/// <summary>Spec R-1700: the menus of the game get one entry, from one class.</summary>
[Trait("Feature", "F180")]
public sealed class GameMenuAssemblyTests
{
    [Fact]
    [Trait("Spec", "R-1700")]
    [Trait("Category", "Adversarial")]
    public void Only_one_class_uses_the_menus_of_the_game()
    {
        var path = typeof(GameMenuAssemblyTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "PluginAssemblyPath").Value!;
        var uses = IlScanner.Scan(path).Where(i => i.Target is { } t && t.Kind != TargetKind.Type && t.Type is "Dalamud.Plugin.Services.IContextMenu" or "Dalamud.Game.Gui.ContextMenu.IMenuOpenedArgs").ToList();
        Assert.Contains(uses, i => i.Target!.Name == "AddMenuItem");
        Assert.All(uses, i => Assert.StartsWith("Zenith.Services.GameItemMenu", i.CallerType, StringComparison.Ordinal));
        Assert.All(uses, i => Assert.Contains(i.Target!.Name, new[] { "add_OnMenuOpened", "remove_OnMenuOpened", "AddMenuItem" }));
    }
}

/// <summary>Spec R-427: toasts and Dalamud notifications only from the notifier.</summary>
[Trait("Feature", "F40")]
public sealed class NotificationAssemblyTests
{
    private static string PluginPath => typeof(NotificationAssemblyTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "PluginAssemblyPath").Value!;

    private static readonly Lazy<IReadOnlyList<IlInstruction>> Plugin = new(() => IlScanner.Scan(PluginPath));

    [Theory]
    [Trait("Spec", "R-427")]
    [InlineData("Dalamud.Plugin.Services.IToastGui", "ShowQuest")]
    [InlineData("Dalamud.Plugin.Services.INotificationManager", "AddNotification")]
    public void Only_the_notifier_shows_notifications(string service, string member)
    {
        var uses = Plugin.Value.Where(i => i.Target is { } t && t.Type == service && t.Kind != TargetKind.Type).ToList();
        Assert.NotEmpty(uses);
        Assert.All(uses, i =>
        {
            Assert.Equal(PluginPolicy.NotifyGateway, i.CallerType);
            Assert.Equal(member, i.Target!.Name);
        });
    }
}

/// <summary>Mutation tests: the policy must catch the faults planted in <c>Fixtures/FaultyGateway.cs</c>.</summary>
[Trait("Feature", "F10")]
[Trait("Category", "Adversarial")]
public sealed class PolicyMutationTests
{
    private static readonly Lazy<IReadOnlyList<string>> Violations = new(() =>
        PluginPolicy.Instance.Violations(IlScanner.Scan(typeof(PolicyMutationTests).Assembly.Location)));

    [Theory]
    [InlineData("WriteThroughSpan", "stind")]
    [InlineData("WriteField", "stfld")]
    [InlineData("Restore", "RestorePrismBoxItem")]
    [InlineData("Peek", "outside")]
    public void Planted_fault_is_detected(string method, string evidence)
        => Assert.Contains(Violations.Value, v => v.Contains("::" + method, StringComparison.Ordinal) && v.Contains(evidence, StringComparison.Ordinal));
}

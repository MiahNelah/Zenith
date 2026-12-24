using CollectionTracker.Core.Localization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace CollectionTracker.Ui;

/// <summary>Settings window, opened from the plugin installer (UiBuilder.OpenConfigUi).</summary>
internal sealed class ConfigWindow : Window
{
    private readonly Configuration config;
    private readonly Action saveConfig;

    public ConfigWindow(Configuration config, Action saveConfig)
        : base($"Collection Tracker — {L.T(Text.ConfigTitle)}###CollectionTrackerConfig", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.config = config;
        this.saveConfig = saveConfig;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(420, 0), MaximumSize = new Vector2(float.MaxValue) };
    }

    public override void Draw()
    {
        if (OptionsUi.Draw(config))
        {
            saveConfig();
        }

        ImGui.Spacing();
        ImGui.TextColored(Labels.Grey, L.F(Text.OpenCommandHint, Plugin.CommandName, Plugin.CommandAlias));
    }
}

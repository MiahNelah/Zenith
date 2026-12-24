using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using Dalamud.Bindings.ImGui;

namespace CollectionTracker.Ui;

/// <summary>Settings, shared by the main window's popups and the configuration window.</summary>
internal static class OptionsUi
{
    /// <summary>Draws every setting; returns true when one of them changed.</summary>
    public static bool Draw(Configuration config)
    {
        var changed = DrawGeneral(config);
        ImGui.Spacing();
        Widgets.Heading(L.T(Text.OutfitSettings));
        var exclude = config.Armoire == ArmoirePolicy.Exclude;
        if (ImGui.Checkbox($"{L.T(Text.OptionExcludeArmoire)}##excludeArmoire", ref exclude))
        {
            config.Armoire = exclude ? ArmoirePolicy.Exclude : ArmoirePolicy.CountAsAcquired;
            changed = true;
        }

        // R-426: the old box writes the outfit notification of F40 (chat, system messages, or none).
        var outfit = Core.Overview.Sections.Outfit;
        var current = Core.Notifications.NotifyChoices.Resolve(config.Notifications, outfit, config.NotifySetCompletion, outfit);
        var notify = current.Mode != Core.Notifications.NotifyMode.None;
        if (ImGui.Checkbox($"{L.T(Text.OptionNotifySetCompletion)}##notifyCompletion", ref notify))
        {
            config.NotifySetCompletion = notify;
            config.Notifications[outfit] = current with { Mode = notify ? Core.Notifications.NotifyMode.Chat : Core.Notifications.NotifyMode.None, Channel = Core.Notifications.ChatChannel.SystemMessage };
            changed = true;
        }

        return changed;
    }

    /// <summary>Spec F24: settings applying to every section.</summary>
    public static bool DrawGeneral(Configuration config)
    {
        var changed = false;
        Widgets.Heading(L.T(Text.GeneralSettings));

        var legacy = config.ExcludeLegacy;
        if (ImGui.Checkbox($"{L.T(Text.ExcludeLegacy)}##excludeLegacy", ref legacy))
        {
            config.ExcludeLegacy = legacy;
            changed = true;
        }

        var opposite = config.OppositeGender == OppositeGenderPolicy.Exclude;
        if (ImGui.Checkbox($"{L.T(Text.ExcludeOppositeGender)}##excludeOpposite", ref opposite))
        {
            config.OppositeGender = opposite ? OppositeGenderPolicy.Exclude : OppositeGenderPolicy.Include;
            changed = true;
        }

        var group = config.GroupAllByExpansion;
        if (ImGui.Checkbox($"{L.T(Text.OptionGroupAllByExpansion)}##groupAll", ref group))
        {
            config.GroupAllByExpansion = group;
            changed = true;
        }

        return changed;
    }
}

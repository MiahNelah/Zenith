using Zenith.Core.Notifications;
using Zenith.Ui;
using Dalamud.Game.Gui.Toast;
using Dalamud.Game.Text;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace Zenith.Services;

/// <summary>
/// Spec F40, R-427: shows a notification the way the player chose for its type. The only type allowed to reference
/// <see cref="IChatGui"/> (local messages only, R-96), the toasts, the Dalamud notifications and the chat sounds.
/// </summary>
internal sealed class Notifier(Configuration config, IChatGui chat, IToastGui toasts, INotificationManager notifications)
{
    private const string Prefix = "[Zenith] ";

    /// <summary>R-1680: shows a card like those of the atmas; set once the native window is ready.</summary>
    public Action<Announcement>? Card { get; set; }

    /// <summary>R-421, R-426: the setting of a type (a section key).</summary>
    public NotifySetting SettingOf(string type)
        => NotifyChoices.Resolve(config.Notifications, type, config.NotifySetCompletion, Core.Overview.Sections.Outfit);

    public void Send(string type, Announcement notice)
    {
        var (message, icon) = (notice.Message, notice.Icon);
        var setting = SettingOf(type);
        switch (setting.Mode)
        {
            case NotifyMode.Chat:
                chat.Print(new XivChatEntry { Type = ChatType(setting.Channel), Message = Prefix + message });
                break;
            case NotifyMode.Toast:
                toasts.ShowQuest(message, new QuestToastOptions { IconId = icon, PlaySound = false, DisplayCheckmark = icon == 0 });
                break;
            case NotifyMode.Card:
                Card?.Invoke(notice with { Sound = setting.Sound });
                return; // R-1684: the card plays it
            case NotifyMode.Dalamud:
                notifications.AddNotification(new Notification { Title = "Zenith", Content = message, Type = NotificationType.Success });
                break;
            default:
                return; // R-423: no sound without a notification
        }

        if (setting.Sound is >= 1 and <= NotifyChoices.SoundCount)
        {
            Sound.Play(setting.Sound);
        }
    }

    /// <summary>R-1691: an answer to the player, in their own chat window only.</summary>
    public void Tell(string message) => chat.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = Prefix + message });

    /// <summary>R-428: plays a chat sound alone, to hear it before choosing it; nothing for 0 or out of range.</summary>
    public static void Preview(byte sound)
    {
        if (sound is >= 1 and <= NotifyChoices.SoundCount)
        {
            Sound.Play(sound);
        }
    }

    private static XivChatType ChatType(ChatChannel channel) => channel switch
    {
        ChatChannel.Echo => XivChatType.Echo,
        ChatChannel.Notice => XivChatType.Notice,
        ChatChannel.Urgent => XivChatType.Urgent,
        ChatChannel.Say => XivChatType.Say,
        ChatChannel.Shout => XivChatType.Shout,
        ChatChannel.Yell => XivChatType.Yell,
        ChatChannel.Party => XivChatType.Party,
        ChatChannel.Alliance => XivChatType.Alliance,
        ChatChannel.FreeCompany => XivChatType.FreeCompany,
        ChatChannel.NoviceNetwork => XivChatType.NoviceNetwork,
        ChatChannel.Linkshell1 => XivChatType.Ls1,
        ChatChannel.Linkshell2 => XivChatType.Ls2,
        ChatChannel.Linkshell3 => XivChatType.Ls3,
        ChatChannel.Linkshell4 => XivChatType.Ls4,
        ChatChannel.Linkshell5 => XivChatType.Ls5,
        ChatChannel.Linkshell6 => XivChatType.Ls6,
        ChatChannel.Linkshell7 => XivChatType.Ls7,
        ChatChannel.Linkshell8 => XivChatType.Ls8,
        ChatChannel.CrossLinkshell1 => XivChatType.CrossLinkShell1,
        ChatChannel.CrossLinkshell2 => XivChatType.CrossLinkShell2,
        ChatChannel.CrossLinkshell3 => XivChatType.CrossLinkShell3,
        ChatChannel.CrossLinkshell4 => XivChatType.CrossLinkShell4,
        ChatChannel.CrossLinkshell5 => XivChatType.CrossLinkShell5,
        ChatChannel.CrossLinkshell6 => XivChatType.CrossLinkShell6,
        ChatChannel.CrossLinkshell7 => XivChatType.CrossLinkShell7,
        ChatChannel.CrossLinkshell8 => XivChatType.CrossLinkShell8,
        _ => XivChatType.SystemMessage,
    };

    /// <summary>R-423, R-427: the game's chat sound effects &lt;se.1&gt; to &lt;se.16&gt;, the only game function used here.</summary>
    private static class Sound
    {
        public static void Play(byte number) => UIGlobals.PlayChatSoundEffect(number);
    }
}

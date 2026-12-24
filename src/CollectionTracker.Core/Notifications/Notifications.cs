using System.Globalization;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Notifications;

/// <summary>R-422: how a notification is shown. Saved by number: append only.</summary>
public enum NotifyMode : byte
{
    None,
    Chat,
    Toast,
    Dalamud,
    Card, // R-429
}

/// <summary>R-422: the chat channels a local message can be shown in. Saved by number: append only.</summary>
public enum ChatChannel : byte
{
    SystemMessage,
    Echo,
    Notice,
    Urgent,
    Say,
    Shout,
    Yell,
    Party,
    Alliance,
    FreeCompany,
    NoviceNetwork,
    Linkshell1,
    Linkshell2,
    Linkshell3,
    Linkshell4,
    Linkshell5,
    Linkshell6,
    Linkshell7,
    Linkshell8,
    CrossLinkshell1,
    CrossLinkshell2,
    CrossLinkshell3,
    CrossLinkshell4,
    CrossLinkshell5,
    CrossLinkshell6,
    CrossLinkshell7,
    CrossLinkshell8,
}

/// <summary>R-421 to R-423: the notification of one type. <see cref="Sound"/>: 0 for none, 1 to 16 for &lt;se.n&gt;.</summary>
public sealed record NotifySetting(NotifyMode Mode = NotifyMode.None, ChatChannel Channel = ChatChannel.SystemMessage, byte Sound = 0)
{
    public static NotifySetting Off { get; } = new();
}

/// <summary>R-422, R-423: the entries of the two drop-downs.</summary>
public static class NotifyChoices
{
    public const int SoundCount = 16;

    /// <summary>R-430: the item card of R-429 is kept but not offered for now.</summary>
    public static bool CardEnabled { get; } // false: off for now

    /// <summary>R-422: None, one chat entry per channel, toast, Dalamud.</summary>
    public static IReadOnlyList<(NotifyMode Mode, ChatChannel Channel)> Modes { get; } =
    [
        (NotifyMode.None, ChatChannel.SystemMessage),
        .. Enum.GetValues<ChatChannel>().Select(c => (NotifyMode.Chat, c)),
        (NotifyMode.Toast, ChatChannel.SystemMessage),
        .. CardEnabled ? [(NotifyMode.Card, ChatChannel.SystemMessage)] : Array.Empty<(NotifyMode, ChatChannel)>(), // R-429, R-430
        (NotifyMode.Dalamud, ChatChannel.SystemMessage),
    ];

    /// <summary>The entry of a setting; the channel only matters in chat mode. Unknown values map to "None".</summary>
    public static int IndexOf(NotifySetting setting)
    {
        ArgumentNullException.ThrowIfNull(setting);
        for (var i = 0; i < Modes.Count; i++)
        {
            var (mode, channel) = Modes[i];
            if (mode == setting.Mode && (mode != NotifyMode.Chat || channel == setting.Channel))
            {
                return i;
            }
        }

        return 0;
    }

    public static NotifySetting WithMode(NotifySetting setting, int index)
    {
        ArgumentNullException.ThrowIfNull(setting);
        var (mode, channel) = Modes[Math.Clamp(index, 0, Modes.Count - 1)];
        return setting with { Mode = mode, Channel = channel };
    }

    public static NotifySetting WithSound(NotifySetting setting, int index)
    {
        ArgumentNullException.ThrowIfNull(setting);
        return setting with { Sound = (byte)Math.Clamp(index, 0, SoundCount) };
    }

    public static string ModeLabel(NotifyMode mode, ChatChannel channel, Language language) => mode switch
    {
        NotifyMode.Chat => Loc.Format(language, Text.NotifyChat, ChannelLabel(channel, language)),
        NotifyMode.Toast => Loc.Get(language, Text.NotifyToast),
        NotifyMode.Card => Loc.Get(language, Text.NotifyCard),
        NotifyMode.Dalamud => Loc.Get(language, Text.NotifyDalamud),
        _ => Loc.Get(language, Text.NotifyNone),
    };

    public static string ChannelLabel(ChatChannel channel, Language language) => channel switch
    {
        >= ChatChannel.Linkshell1 and <= ChatChannel.Linkshell8
            => Loc.Format(language, Text.ChannelLinkshell, (channel - ChatChannel.Linkshell1 + 1).ToString(CultureInfo.InvariantCulture)),
        >= ChatChannel.CrossLinkshell1 and <= ChatChannel.CrossLinkshell8
            => Loc.Format(language, Text.ChannelCrossLinkshell, (channel - ChatChannel.CrossLinkshell1 + 1).ToString(CultureInfo.InvariantCulture)),
        _ => Loc.Get(language, channel switch
        {
            ChatChannel.Echo => Text.ChannelEcho,
            ChatChannel.Notice => Text.ChannelNotice,
            ChatChannel.Urgent => Text.ChannelUrgent,
            ChatChannel.Say => Text.ChannelSay,
            ChatChannel.Shout => Text.ChannelShout,
            ChatChannel.Yell => Text.ChannelYell,
            ChatChannel.Party => Text.ChannelParty,
            ChatChannel.Alliance => Text.ChannelAlliance,
            ChatChannel.FreeCompany => Text.ChannelFreeCompany,
            ChatChannel.NoviceNetwork => Text.ChannelNovice,
            _ => Text.ChannelSystem,
        }),
    };

    /// <summary>R-423: "None", then "Sound 1" to "Sound 16".</summary>
    public static IReadOnlyList<string> Sounds(Language language)
        => [Loc.Get(language, Text.SoundNone), .. Enumerable.Range(1, SoundCount).Select(n => Loc.Format(language, Text.SoundNumber, n.ToString(CultureInfo.InvariantCulture)))];

    /// <summary>R-426: the saved setting of a type, the old outfit option when there is none.</summary>
    public static NotifySetting Resolve(IReadOnlyDictionary<string, NotifySetting>? saved, string type, bool legacyOutfit, string outfitType)
        => saved is not null && saved.TryGetValue(type, out var setting) && setting is not null
            ? (setting.Mode == NotifyMode.Card && !CardEnabled ? setting with { Mode = NotifyMode.None } : setting) // R-430
            : legacyOutfit && type == outfitType ? new NotifySetting(NotifyMode.Chat)
            : NotifySetting.Off;

    /// <summary>R-424: the text of a new collectible.</summary>
    public static string Unlocked(string tab, string name, Language language) => Loc.Format(language, Text.NotifyUnlocked, tab, name);
}

/// <summary>R-424: detects collectibles newly owned since the last readable observation of the same character.</summary>
public sealed class UnlockWatcher
{
    private (ulong Character, HashSet<uint> Owned)? reference;

    public IReadOnlyList<uint> Observe(ulong character, bool known, IReadOnlySet<uint> owned)
    {
        ArgumentNullException.ThrowIfNull(owned);
        if (character == 0 || !known)
        {
            return [];
        }

        var now = owned.ToHashSet(); // own copy (the caller may change its set)
        if (reference is not { } r || r.Character != character)
        {
            reference = (character, now);
            return [];
        }

        var added = now.Where(id => !r.Owned.Contains(id)).Order().ToList();
        reference = (character, now);
        return added;
    }
}

/// <summary>R-420: the page opened with the window.</summary>
public static class StartPages
{
    public static string Resolve(string? saved, IReadOnlyCollection<string> available, string fallback)
    {
        ArgumentNullException.ThrowIfNull(available);
        return !string.IsNullOrEmpty(saved) && available.Contains(saved) ? saved : fallback;
    }
}

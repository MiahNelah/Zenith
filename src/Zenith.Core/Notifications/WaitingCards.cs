using System.Globalization;
using Zenith.Core.Localization;

namespace Zenith.Core.Notifications;

/// <summary>What a notification tells: a sentence for the chat and the banners, a title and a name for the card (R-1680).</summary>
public sealed record Announcement(string Message, string Title, string Name, uint Icon)
{
    /// <summary>R-424, R-1681: something new in a tab.</summary>
    public static Announcement Unlocked(string tab, string name, uint icon, Language language)
        => new(NotifyChoices.Unlocked(tab, name, language), Loc.Format(language, Text.CardUnlocked, tab), name, icon);

    /// <summary>R-264, R-1681.</summary>
    public static Announcement Completed(string outfit, uint icon, Language language)
        => new(Loc.Format(language, Text.SetCompletedMessage, outfit), Loc.Get(language, Text.CardCompleted), outfit, icon);
}

/// <summary>Spec R-1683: the cards are shown one after the other, as the game does; many at once end with their number.</summary>
public sealed class WaitingCards
{
    public const int Most = 5;

    private readonly Queue<Announcement> waiting = new();
    private Announcement? last;
    private int more;

    public void Add(Announcement notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        if (more == 0 && waiting.Count < Most)
        {
            waiting.Enqueue(notice);
            return;
        }

        more++;
        last = notice;
    }

    /// <summary>Null when there is nothing left.</summary>
    public Announcement? Next(Language language)
    {
        if (waiting.TryDequeue(out var next))
        {
            return next;
        }

        var (count, only) = (more, last);
        (more, last) = (0, null);
        return count <= 1 ? only : only! with { Title = "Zenith", Name = Loc.Format(language, Text.CardMore, count.ToString(CultureInfo.InvariantCulture)), Icon = 0 };
    }

    public void Clear()
    {
        waiting.Clear();
        (more, last) = (0, null);
    }
}

using Zenith.Core.Localization;

namespace Zenith.Core.Collectibles;

/// <summary>F174: a card of the side contents.</summary>
public enum SideContent
{
    Eureka,
    Bozja,
    Ishgard,
    Island,
    Occult,
    Cosmic,
}

/// <summary>Quests of a content that follow each other.</summary>
/// <param name="Genre">JournalGenre row.</param>
/// <param name="First">The first order in the journal, then the last one.</param>
/// <param name="Within">0, or the number of orders of a chapter: the bounds are then those of each chapter.</param>
public sealed record SideChain(Text Label, uint Genre, int First = 0, int Last = int.MaxValue, int Within = 0)
{
    /// <param name="order">Quest.SortKey.</param>
    public bool Has(uint genre, int order) => genre == Genre && (Within > 0 ? order % Within : order) is var at && at >= First && at <= Last;
}

/// <summary>What a card is made of. <see cref="Groups"/>: those of <see cref="AreaRow.Group"/>, their zones in this order.</summary>
/// <param name="Story">Null for a content whose progress is that of its zones.</param>
public sealed record SideSource(SideContent Id, IReadOnlyList<string> Groups, SideChain? Story, IReadOnlyList<SideChain> Others);

public sealed record SideQuest(uint Id, string Name, int Order);

public sealed record SideCount(string Label, int Owned, int Total)
{
    public bool Done => Total > 0 && Owned >= Total;

    public float Ratio => Total <= 0 ? 0f : Math.Clamp((float)Owned / Total, 0f, 1f);
}

/// <summary>A zone of a card. <see cref="Open"/>: null without character.</summary>
public sealed record SideZone(AreaRow Area, CollectibleKind Tab, bool? Open, bool Masked = false)
{
    public string Name => Masked ? Overview.Spoilers.Mask : Area.Name?.Trim() ?? string.Empty;

    public uint Image => Masked ? 0 : Area.Image;
}

/// <summary>The next quest of the main progress; 0 when it is not to be named.</summary>
public sealed record SideNext(uint Quest, string Name);

/// <summary>R-1640.</summary>
/// <param name="Known">False without character: no progress is told.</param>
/// <param name="Shown">The zone that gives its picture and its page.</param>
public sealed record SideCard(SideContent Id, string Title, bool Known, SideCount Main, SideCount? Rewards, IReadOnlyList<SideCount> Others, SideNext? Next, IReadOnlyList<SideZone> Zones, SideZone Shown)
{
    /// <summary>R-1651: not counted in <see cref="Done"/>, they may never have been seen.</summary>
    public IReadOnlyList<SideRank> Ranks { get; init; } = [];

    public int Level { get; init; }

    public int? Expansion { get; init; }

    /// <summary>R-1645: everything the card counts.</summary>
    public bool Done => Known && Main.Done && Rewards?.Done != false && Others.All(o => o.Done);
}

/// <summary>Spec F174.</summary>
public static class SideContents
{
    /// <summary>Of the pictures of the duties and of the quests.</summary>
    public const float PictureRatio = 1128f / 360f;

    /// <summary>R-2160: the part of a picture that fills a card without stretching it, in the middle.</summary>
    /// <param name="picture">Its size.</param>
    /// <param name="room">That of the card.</param>
    public static (float X, float Y, float Width, float Height) Crop((float Width, float Height) picture, (float Width, float Height) room)
    {
        if (picture.Width <= 0f || picture.Height <= 0f || room.Width <= 0f || room.Height <= 0f)
        {
            return default;
        }

        var scale = Math.Min(picture.Width / room.Width, picture.Height / room.Height);
        var (width, height) = (MathF.Floor(room.Width * scale), MathF.Floor(room.Height * scale)); // the game counts in whole pixels
        return (MathF.Floor((picture.Width - width) / 2f), MathF.Floor((picture.Height - height) / 2f), width, height);
    }

    private const int Chapter = 100;
    private const int Weapons = 50; // in a chapter of the Bozjan quests

    public static IReadOnlyList<SideSource> All { get; } =
    [
        new(SideContent.Eureka, [Areas.Eureka], null, []),
        new(SideContent.Bozja, [Areas.Bozja], new(Text.SideStory, 91, 1, 11, Chapter), [new(Text.TabWeapons, 91, Weapons, Chapter, Chapter)]),
        new(SideContent.Ishgard, [Areas.Diadem, Areas.Firmament], new(Text.SideStory, 100), [new(Text.SideQuests, 101, 0, 9999), new(Text.TabTools, 101, 10000)]),
        new(SideContent.Island, [Areas.Island], new(Text.SideStory, 107), []),
        new(SideContent.Occult, [Areas.Occult], new(Text.SideStory, 111), [new(Text.TabWeapons, 92)]),
        new(SideContent.Cosmic, [Areas.Cosmic], new(Text.SideStory, 109), [new(Text.SideQuests, 110)]),
    ];

    /// <summary>The zones of the card that has the most.</summary>
    public static int MostZones { get; } = All.Max(s => Areas.All.Count(a => s.Groups.Contains(a.Group)));

    /// <summary>R-1646: whether a tab is replaced by the cards.</summary>
    public static bool Replaced(string? section) => Areas.Kinds.Any(k => k != CollectibleKind.SideContent && k.ToString() == section);

    /// <summary>R-2286: what the settings call a card: the tab it replaces, else a name of its own.</summary>
    public static string IdOf(SideContent content)
        => Areas.All.First(a => All.Single(s => s.Id == content).Groups.Contains(a.Group)).Tab is var tab && tab != CollectibleKind.SideContent ? tab.ToString() : $"Side{content}";

    /// <summary>R-2286: the cards that are not hidden; all of them when none is left, the page is then only reached by a link.</summary>
    public static IReadOnlyList<SideContent> Listed(IReadOnlySet<string> hidden)
    {
        ArgumentNullException.ThrowIfNull(hidden);
        var all = All.Select(s => s.Id).ToList();
        List<SideContent> left = [.. all.Where(c => !hidden.Contains(IdOf(c)))];
        return left.Count > 0 ? left : all;
    }

    /// <param name="zones">In the order they are opened.</param>
    /// <param name="chain">The quests of a chain.</param>
    /// <param name="done">Null without character.</param>
    /// <param name="hides">The quests that are not to be named.</param>
    /// <param name="rewards">Null when nothing is followed.</param>
    /// <param name="more">Other counts.</param>
    public static SideCard? Card(
        SideSource source, string title, IReadOnlyList<SideZone> zones, Func<SideChain, IReadOnlyList<SideQuest>> chain, Func<uint, bool>? done, Func<uint, bool> hides,
        (int Owned, int Total)? rewards, IReadOnlyList<SideCount> more, Language language)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(chain);
        ArgumentNullException.ThrowIfNull(hides);
        ArgumentNullException.ThrowIfNull(more);
        if (zones.Count == 0)
        {
            return null;
        }

        SideCount Count(Text label, IReadOnlyList<SideQuest> quests) => new(Loc.Get(language, label), done is null ? 0 : quests.Count(q => done(q.Id)), quests.Count);
        IReadOnlyList<SideQuest> story = source.Story is { } told ? [.. chain(told).OrderBy(q => q.Order)] : [.. zones.Where(z => z.Area.Quest != 0).Select((z, i) => new SideQuest(z.Area.Quest, z.Area.QuestName?.Trim() ?? string.Empty, i))];
        var next = done is null ? null : story.FirstOrDefault(q => !done(q.Id));
        var shown = zones.LastOrDefault(z => z is { Open: true, Masked: false }) ?? zones[0];
        return new SideCard(
            source.Id,
            zones.All(z => z.Masked) ? Overview.Spoilers.Mask : title,
            done is not null,
            Count(source.Story?.Label ?? Text.SideZones, story),
            rewards is { Total: > 0 } r ? new SideCount(Loc.Get(language, Text.InfoRewards), r.Owned, r.Total) : null,
            [.. source.Others.Select(o => Count(o.Label, chain(o))).Concat(more).Where(c => c.Total > 0)],
            next is null ? null : hides(next.Id) ? new SideNext(0, Overview.Spoilers.Mask) : new SideNext(next.Id, next.Name),
            zones,
            shown)
        {
            Level = zones.Where(z => z.Area.Level > 0).Select(z => z.Area.Level).DefaultIfEmpty(0).Min(),
            Expansion = zones.Min(z => z.Area.Expansion),
        };
    }

    /// <summary>R-1642, R-1943: the pictures of the zones, on two lines.</summary>
    public static (int Columns, float Width, float Height) Tile(int zones, float width, float room, float gap)
    {
        const int Lines = 2; // no larger for a single zone
        var columns = Math.Max(1, (zones + Lines - 1) / Lines);
        var (one, height) = RaidCards.Tile(Lines, columns, width, room, gap, 0f);
        return (columns, one, height);
    }

    /// <summary>R-1643: a step of a movement that slows down as it ends; exactly there at the end.</summary>
    public static float Ease(float now, float target, float seconds, float speed)
    {
        const float Near = 0.002f;
        var left = target - now;
        var next = now + (left * Math.Clamp(Math.Max(0f, seconds) * speed, 0f, 1f));
        return Math.Abs(target - next) <= Near ? target : next;
    }
}

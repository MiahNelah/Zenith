using Zenith.Core.Localization;

namespace Zenith.Core.Collectibles;

/// <summary>R-2091: something left to do in a zone. <see cref="Hours"/>: null when it does not depend on the time.</summary>
public sealed record LogbookSpot(string Name, uint Icon, QuestPlace? Place)
{
    public CollectibleKind Kind { get; init; }

    public uint Id { get; init; }

    public InfoTarget? Page { get; init; }

    public uint Quest { get; init; }

    /// <summary>R-2120: what a vista asks for.</summary>
    public RowEmote? Emote { get; init; }

    public HoursState? Hours { get; init; }

    /// <summary>After the name: the hours, or who sells it.</summary>
    public string? Note { get; init; }

    /// <summary>R-2132: in the place of <see cref="Note"/>, what it still needs; null for nothing.</summary>
    public string? Awaited { get; init; }
}

/// <summary>R-2091: the sections, in their order; R-2095: a set of them is saved.</summary>
[Flags]
public enum LogbookSections
{
    None = 0,
    Currents = 1,
    Vistas = 2,
    Quests = 4,
    Fish = 8,
    Wishes = 16,

    /// <summary>R-2096: every quest but the side ones.</summary>
    KeyQuests = 32,
}

/// <summary>R-2091: a section. <see cref="Count"/>: null when only what is left is known.</summary>
public sealed record LogbookGroup(LogbookSections Section, (int Owned, int Total)? Count, IReadOnlyList<LogbookSpot> Left)
{
    /// <summary>Something is not obtained, even if it cannot be done yet.</summary>
    public bool Unfinished => Left.Count > 0 || (Count is { } count && count.Owned < count.Total);
}

/// <summary>Spec F219: what is left to do where the character is.</summary>
public static class LogbookInfo
{
    public static IReadOnlyList<LogbookSections> All { get; } = [LogbookSections.Currents, LogbookSections.Vistas, LogbookSections.KeyQuests, LogbookSections.Quests, LogbookSections.Fish, LogbookSections.Wishes];

    public static Text Label(LogbookSections section) => section switch
    {
        LogbookSections.Currents => Text.TabCurrents,
        LogbookSections.Vistas => Text.TabVistas,
        LogbookSections.KeyQuests => Text.LogbookKeyQuests,
        LogbookSections.Quests => Text.QuestSide,
        LogbookSections.Fish => Text.TabFish,
        _ => Text.LogbookWishes,
    };

    /// <summary>R-2094: a title that opens and closes its section; the marks are in every font of the game.</summary>
    internal static QuestInfoRow Title(string name, string? count, string key, bool folded)
        => new($"{(folded ? "+" : "-")} {name}{(count is null ? string.Empty : $" ({count})")}") { IsHeader = true, Fold = key, Tooltip = name.Length > LongName ? name : null };

    private const int LongName = 34;

    /// <summary>R-2094: of the sections that are counted, null without any.</summary>
    public static QuestInfoRow? Overall(IReadOnlyList<LootSection> loot, IReadOnlyList<LogbookGroup> groups, Language language)
    {
        ArgumentNullException.ThrowIfNull(loot);
        ArgumentNullException.ThrowIfNull(groups);
        var counts = loot.Select(s => (s.Owned, Total: s.Known)).Concat(groups.Select(g => g.Count).OfType<(int Owned, int Total)>()).ToList();
        return counts.Sum(c => c.Total) is var total and > 0 ? QuestInfo.Held(Loc.Get(language, Text.LogbookOverall), counts.Sum(c => c.Owned), total) : null;
    }

    /// <summary>R-2100: the loot first, then the zone.</summary>
    public static IReadOnlyList<QuestInfoRow> Page(IReadOnlyList<QuestInfoRow> loot, IReadOnlyList<LogbookGroup> groups, LogbookSections closed, Language language)
    {
        ArgumentNullException.ThrowIfNull(loot);
        ArgumentNullException.ThrowIfNull(groups);
        return loot.Count > 0 && !groups.Any(g => g.Unfinished) ? loot : [.. loot, .. Rows(groups, closed, language)];
    }

    /// <param name="closed">R-2094: the sections of which only the title is shown.</param>
    public static IReadOnlyList<QuestInfoRow> Rows(IReadOnlyList<LogbookGroup> groups, LogbookSections closed, Language language)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var rows = new List<QuestInfoRow>();
        foreach (var group in groups.Where(g => g.Unfinished))
        {
            var folded = closed.HasFlag(group.Section);
            var count = group.Count is { } known ? $"{known.Owned} / {known.Total}" : $"{group.Left.Count}";
            rows.Add(Title(Loc.Get(language, Label(group.Section)), count, group.Section.ToString(), folded));
            if (folded)
            {
                continue;
            }

            if (group.Count is { } held)
            {
                rows.Add(QuestInfo.Held(Loc.Get(language, Text.Owned), held.Owned, held.Total));
            }

            rows.AddRange(group.Left.OrderBy(Rank).Select(s => Line(s, language))); // a stable order
        }

        return rows.Count > 0 ? rows : [new QuestInfoRow(string.Empty, Loc.Get(language, Text.LogbookNothing))];
    }

    /// <summary>R-2092: what can be done now, then soon, then at any time, then what must wait.</summary>
    private static int Rank(LogbookSpot spot) => spot.Hours switch
    {
        HoursState.Open => 0,
        HoursState.Soon => 1,
        null => 2,
        _ => 3,
    };

    private static string Told(LogbookSpot spot, Language language)
        => (spot.Awaited is { Length: > 0 } awaited ? Loc.Format(language, Text.LogbookAwaits, awaited) : spot.Note) is { Length: > 0 } note && !string.IsNullOrWhiteSpace(note) ? $"{spot.Name} ({note})" : spot.Name;

    private static QuestInfoRow Line(LogbookSpot spot, Language language) => new(string.Empty, Told(spot, language))
    {
        Icon = spot.Icon,
        Inside = spot.Page,
        Quest = spot.Quest,
        Place = spot.Place,
        Emote = spot.Emote,
        Met = spot.Hours == HoursState.Open ? true : null,
        Near = spot.Hours == HoursState.Soon,
        Tooltip = spot.Awaited is null || string.IsNullOrWhiteSpace(spot.Note) ? null : $"{spot.Name} ({spot.Note})", // all its conditions
        Compact = true,
    };

    /// <summary>R-2092: every condition must be met; null without any.</summary>
    public static HoursState? Every(params HoursState?[] conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        return conditions.Where(c => c is not null).DefaultIfEmpty(null).Min();
    }
}

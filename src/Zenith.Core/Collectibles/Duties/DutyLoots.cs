using System.Globalization;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>R-1933: when the loot window opens by itself.</summary>
public enum LootWindowMode : byte
{
    /// <summary>Something to collect is missing.</summary>
    Missing,
    Always,
    Never,
}

/// <summary>R-1931: a section of the loot window. <see cref="Collection"/>: what is collected, wherever it drops.</summary>
public sealed record LootSection(string Title, bool Collection, IReadOnlyList<LootItem> Items)
{
    public int Known => Items.Count(i => i.State?.Status is not (null or RowStatus.Unknown));

    public int Owned => Items.Count(DutyLoots.IsOwned);
}

/// <summary>R-1931: a line of the window: a title with its count, or some icons.</summary>
public sealed record LootLine(string? Title, string Count, bool Done, IReadOnlyList<LootItem> Items);

/// <summary>Spec F203: the loot of the duty the character is in.</summary>
public static class DutyLoots
{
    public static bool IsOwned(LootItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.State?.Status == RowStatus.Owned;
    }

    /// <summary>R-1930: the line of a ContentFinderCondition row, null for none.</summary>
    public static DutyRow? Find(IEnumerable<DutyRow> duties, uint content)
    {
        ArgumentNullException.ThrowIfNull(duties);
        if (content == 0)
        {
            return null;
        }

        DutyRow? within = null;
        foreach (var duty in duties)
        {
            if (duty.Id == content)
            {
                return duty;
            }

            within ??= duty.Contents.Contains(content) ? duty : null;
        }

        return within;
    }

    /// <summary>R-1931: what is collected first, once; then the rest in the order of the fights.</summary>
    /// <param name="given">Everything the duty gives, what its sacks hold included.</param>
    /// <param name="itemOf">Null for what is not to be shown.</param>
    public static IReadOnlyList<LootSection> Sections(DutyRow duty, IReadOnlyList<LootGroup> groups, IEnumerable<uint> given, Func<uint, LootItem?> itemOf, Func<uint, string?> bossName, Language language)
    {
        ArgumentNullException.ThrowIfNull(duty);
        ArgumentNullException.ThrowIfNull(bossName);
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(given);
        ArgumentNullException.ThrowIfNull(itemOf);
        var items = given.Concat(groups.SelectMany(g => g.Items)).Distinct().Select(itemOf).OfType<LootItem>().ToDictionary(i => i.Id);
        static bool Collected(LootItem item) => !item.Equipment && item.State is not null;
        static IReadOnlyList<LootItem> Sorted(IEnumerable<LootItem> some) => [.. some.OrderBy(i => IsOwned(i) ? 1 : 0).ThenBy(i => i.Equipment ? 0 : 1).ThenBy(i => i.Id)];
        var sections = new List<LootSection>();
        void Add(string title, bool collection, IReadOnlyList<LootItem> some)
        {
            if (some.Count > 0)
            {
                sections.Add(new LootSection(title, collection, some));
            }
        }

        Add(Loc.Get(language, Text.LootToCollect), true, Sorted(items.Values.Where(Collected)));
        var single = Loot.Parts(groups, items.GetValueOrDefault).Count == 0; // R-752
        foreach (var part in groups.GroupBy(g => single ? 0 : g.Fight).OrderBy(g => g.Key))
        {
            Add(single ? Loc.Get(language, sections.Count > 0 ? Text.LootRest : Text.LootTitle) : TitleOf(part.First(), duty, bossName, language), false,
                Sorted(part.SelectMany(g => g.Items).Distinct().Select(items.GetValueOrDefault).OfType<LootItem>().Where(i => !Collected(i))));
        }

        return sections;
    }

    /// <summary>A boss by its name, by its number when the game gives none.</summary>
    private static string TitleOf(LootGroup part, DutyRow duty, Func<uint, string?> bossName, Language language) => part.Fight switch
    {
        Loot.Coffers => Loc.Get(language, Text.LootCoffers),
        Loot.Bought => Loc.Get(language, Text.LootBought),
        Loot.Elsewhere => Loc.Get(language, Loot.HasOwnRewards(duty) ? Text.InfoRewards : Loot.GivenAtTheEnd(duty) ? Text.LootCompletion : Text.LootOther),
        _ => Loot.BossNames(part, bossName) is { Length: > 0 } name ? name : Loc.Format(language, Text.LootBoss, part.Fight + 1),
    };

    /// <summary>R-1933: never for an unknown loot. What cannot be read counts as missing.</summary>
    public static bool Opens(LootWindowMode mode, IReadOnlyList<LootSection> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        return mode switch
        {
            LootWindowMode.Always => sections.Count > 0,
            LootWindowMode.Missing => sections.Any(s => s.Collection && !s.Items.All(IsOwned)),
            _ => false,
        };
    }

    /// <summary>R-1931, R-1932: the counts are those of the whole section, whatever is hidden.</summary>
    /// <param name="width">How many icons in a line.</param>
    public static IReadOnlyList<LootLine> Lines(IReadOnlyList<LootSection> sections, bool hideOwned, int width, Language language)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        var lines = new List<LootLine>();
        foreach (var section in sections)
        {
            var items = section.Items.Where(i => !hideOwned || !IsOwned(i)).ToList();
            if (items.Count == 0)
            {
                continue;
            }

            var count = section.Known == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"{section.Owned} / {section.Known}");
            lines.Add(new LootLine(section.Title, count, section.Known > 0 && section.Owned == section.Known, []));
            lines.AddRange(items.Chunk(width).Select(some => new LootLine(null, string.Empty, false, some)));
        }

        return lines.Count == 0 && sections.Count > 0 ? [new LootLine(Loc.Get(language, Text.LootAllOwned), string.Empty, true, [])] : lines;
    }
}

/// <summary>R-1930: tells once that a duty is entered or left; a loading screen tells nothing.</summary>
public sealed class DutyVisit
{
    /// <summary>0 for none.</summary>
    public uint Current { get; private set; }

    /// <returns>Whether <see cref="Current"/> changed.</returns>
    /// <param name="settled">Not on a loading screen, and what the character has is read.</param>
    public bool Moves(uint content, bool settled)
    {
        if (!settled || content == Current)
        {
            return false;
        }

        Current = content;
        return true;
    }
}

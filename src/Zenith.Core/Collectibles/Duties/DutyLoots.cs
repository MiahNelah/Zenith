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

/// <summary>R-1951: some of what a field operation gives, under a title.</summary>
public sealed record LootPart(string Title, IReadOnlyList<uint> Items);

/// <summary>Spec F203: the loot of the duty the character is in.</summary>
public static class DutyLoots
{
    private const uint FirstField = 10_000_000; // apart from the ContentFinderCondition rows

    /// <summary>R-1950: one number for where the character is, a duty or a field operation, whose content the game may not tell; 0 for elsewhere.</summary>
    public static uint Here(uint content, uint territory) => Areas.Operation(territory) is { } field ? FirstField + field.Territories[0] : content;

    /// <summary>The <see cref="AreaRow"/> of such a number, 0 for a duty.</summary>
    public static uint FieldOf(uint here) => here > FirstField ? here - FirstField : 0;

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

    /// <summary>R-1951: what the collections say of a field operation first, once; then the rest of each part.</summary>
    /// <param name="collected">The lines of the collections it gives, those that are not followed without a state.</param>
    public static IReadOnlyList<LootSection> Field(IReadOnlyList<LootItem> collected, IReadOnlyList<LootPart> parts, Func<uint, LootItem?> itemOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(collected);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(itemOf);
        var items = parts.SelectMany(p => p.Items).Distinct().Select(itemOf).OfType<LootItem>().ToDictionary(i => i.Id);
        IReadOnlyList<LootItem> first = Sorted(collected.Where(i => i.State is not null).Concat(items.Values.Where(Collected)).DistinctBy(i => i.Page));
        var told = first.Select(i => i.Page).ToHashSet();
        var sections = new List<LootSection> { new(Loc.Get(language, Text.LootToCollect), true, first) };
        sections.AddRange(parts.GroupBy(p => p.Title, StringComparer.Ordinal).Select(same => new LootSection(same.Key, false,
            Sorted(same.SelectMany(p => p.Items).Distinct().Select(items.GetValueOrDefault).OfType<LootItem>().Where(i => !told.Contains(i.Page))))));
        told.UnionWith(items.Values.Select(i => i.Page));
        sections.Add(new LootSection(Loc.Get(language, Text.LootRest), false, Sorted(collected.Where(i => !told.Contains(i.Page)).DistinctBy(i => i.Page))));
        return [.. sections.Where(s => s.Items.Count > 0)];
    }

    private static bool Collected(LootItem item) => !item.Equipment && item.State is not null;

    private static IReadOnlyList<LootItem> Sorted(IEnumerable<LootItem> some) => [.. some.OrderBy(i => IsOwned(i) ? 1 : 0).ThenBy(i => i.Equipment ? 0 : 1).ThenBy(i => i.Id)];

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
    /// <param name="closed">R-2094: the sections of which only the title is shown, by their <see cref="QuestInfoRow.Fold"/>.</param>
    /// <param name="width">How many icons in a line.</param>
    public static IReadOnlyList<QuestInfoRow> Rows(IReadOnlyList<LootSection> sections, bool hideOwned, IReadOnlySet<string> closed, int width, Language language)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(closed);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        var rows = new List<QuestInfoRow>();
        foreach (var section in sections)
        {
            var items = section.Items.Where(i => !hideOwned || !IsOwned(i)).ToList();
            if (items.Count == 0)
            {
                continue;
            }

            var key = $"loot {section.Title}";
            rows.Add(LogbookInfo.Title(section.Title, section.Known == 0 ? null : string.Create(CultureInfo.InvariantCulture, $"{section.Owned} / {section.Known}"), key, closed.Contains(key)));
            if (!closed.Contains(key))
            {
                rows.AddRange(items.Chunk(width).Select(some => new QuestInfoRow(string.Empty) { Slots = some }));
            }
        }

        return rows.Count == 0 && sections.Count > 0 ? [new QuestInfoRow(string.Empty, Loc.Get(language, Text.LootAllOwned)) { Met = true }] : rows;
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

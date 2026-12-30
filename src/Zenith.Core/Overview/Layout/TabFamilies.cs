using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Core.Overview;

/// <summary>R-1920: an entry of the rail, with its tabs in their usual order.</summary>
/// <param name="Icon">One of the game's duty types or play styles, which share a border.</param>
public sealed record TabFamily(string Id, Text Title, uint Icon, IReadOnlyList<string> Members)
{
    /// <summary>R-1925: all its tabs are those of one group (R-1250), which are then its first level.</summary>
    public bool OneGroup { get; } = Members.Select(SubTabs.LeaderOf).Distinct(StringComparer.Ordinal).Count() == 1;
}

/// <summary>Spec F202: every tab is in one family.</summary>
public static class TabFamilies
{
    public const string Equipment = "FamilyEquipment";
    public const string Collections = "FamilyCollections";
    public const string Duties = "FamilyDuties";
    public const string Adventure = "FamilyAdventure";
    public const string Exploration = "FamilyExploration";
    public const string Jobs = "FamilyJobs";
    public const string Housing = "FamilyHousing";
    public const string Items = "FamilyItems";

    public static IReadOnlyList<TabFamily> All { get; } =
    [
        new(Equipment, Text.FamilyEquipment, 61842, [Sections.Outfit, .. Of(CollectibleKind.Armour, CollectibleKind.Weapon, CollectibleKind.Tool)]),
        new(Collections, Text.FamilyCollections, 61767, Of(
            CollectibleKind.Mount, CollectibleKind.Minion, CollectibleKind.Barding, CollectibleKind.FashionAccessory, CollectibleKind.Facewear, CollectibleKind.Hairstyle, CollectibleKind.Emote,
            CollectibleKind.Orchestrion, CollectibleKind.FadedRoll, CollectibleKind.TripleTriadCard, CollectibleKind.PortraitFrame, CollectibleKind.PortraitKit)),
        new(Duties, Text.TabInstances, 61801, Of(
            CollectibleKind.Instance, CollectibleKind.Dungeon, CollectibleKind.VariantDungeon, CollectibleKind.DeepDungeon, CollectibleKind.TreasureDungeon, CollectibleKind.Trial, CollectibleKind.Raid, CollectibleKind.AllianceRaid)),
        new(Adventure, Text.FamilyAdventure, 61825, Of(
            [CollectibleKind.Quest, CollectibleKind.Leve, CollectibleKind.Tribe, CollectibleKind.Delivery, CollectibleKind.SideContent, .. Areas.Kinds.Where(k => k != CollectibleKind.SideContent),
            CollectibleKind.Event, CollectibleKind.Achievement, CollectibleKind.Title])),
        new(Exploration, Text.FamilyExploration, 61821, Of(
            CollectibleKind.Vista, CollectibleKind.AetherCurrent, CollectibleKind.HuntingLog, CollectibleKind.Voyage, CollectibleKind.Fate, CollectibleKind.Monster, CollectibleKind.Npc)),
        new(Jobs, Text.FamilyJobs, 61816, Of(CollectibleKind.Job, CollectibleKind.Craft, CollectibleKind.Fish, CollectibleKind.Tackle, CollectibleKind.BlueMagic, CollectibleKind.Beast)),
        new(Housing, Text.TabFurnishing, 61761, Of([.. MiscItems.Furnishings, CollectibleKind.Gardening, CollectibleKind.Vessel])),
        new(Items, Text.FamilyItems, 61758, Of(
            CollectibleKind.Material, CollectibleKind.Consumable, CollectibleKind.Materia, CollectibleKind.Dye, CollectibleKind.Coffer, CollectibleKind.TreasureMap, CollectibleKind.Memento,
            CollectibleKind.Misc, CollectibleKind.OtherMisc, CollectibleKind.Currency)),
    ];

    /// <summary>Null for what is not a tab.</summary>
    public static TabFamily? Of(string? section) => All.FirstOrDefault(f => f.Members.Contains(section, StringComparer.Ordinal));

    /// <summary>R-2282: the families in the player's order.</summary>
    public static IReadOnlyList<TabFamily> InOrder(IReadOnlyList<string>? saved)
        => [.. TabOrder.Apply(saved, [.. All.Select(f => f.Id)]).Select(id => All.Single(f => f.Id == id))];

    /// <summary>R-2282: the tabs that change places with this one, itself included: those of the first line, or those under the same tab.</summary>
    public static IReadOnlyList<string> Siblings(IReadOnlyList<string> order, string section)
    {
        ArgumentNullException.ThrowIfNull(order);
        var first = IsFirstLevel(section);
        return [.. order.Where(s => Of(s) == Of(section) && IsFirstLevel(s) == first && (first || SubTabs.LeaderOf(s) == SubTabs.LeaderOf(section)))];
    }

    /// <summary>R-2282: one place up (-1) or down (+1) among its siblings; unchanged at the ends.</summary>
    /// <param name="order">Every tab, as <see cref="Order"/> gives them.</param>
    public static IReadOnlyList<string> Move(IReadOnlyList<string> order, string section, int step)
    {
        var siblings = Siblings(order, section);
        var at = siblings.ToList().IndexOf(section);
        if (step is not (1 or -1) || at < 0 || at + step < 0 || at + step >= siblings.Count)
        {
            return order;
        }

        var other = siblings[at + step];
        return Order([.. order.Select(s => s == section ? other : s == other ? section : s)], order);
    }

    /// <summary>R-1923: the player's order inside each family, the families in theirs. A tab of none comes last.</summary>
    /// <param name="families">R-2282: the families in the player's order; empty for the usual one.</param>
    public static IReadOnlyList<string> Order(IReadOnlyList<string>? saved, IReadOnlyList<string> sections, IReadOnlyList<string>? families = null)
    {
        var inOrder = InOrder(families);
        ArgumentNullException.ThrowIfNull(sections);
        var usual = All.SelectMany(f => f.Members).ToList();
        int Place(string section) => usual.IndexOf(section) is var at and >= 0 ? at : usual.Count;
        int Family(string section) => Of(section) is { } family ? inOrder.TakeWhile(f => f != family).Count() : All.Count;
        var order = TabOrder.Apply(saved, [.. sections.OrderBy(Place)]).ToList();
        int Group(string section) => Of(section)?.OneGroup != false ? order.IndexOf(section)
            : order.IndexOf(SubTabs.LeaderOf(section)) is var leader and >= 0 ? leader : order.FindIndex(s => SubTabs.LeaderOf(s) == SubTabs.LeaderOf(section)); // R-1925
        return [.. order.OrderBy(Family).ThenBy(Group).ThenBy(s => SubTabs.LeaderOf(s) != s)]; // stable
    }

    /// <summary>R-1925: the tabs of the first line of each family.</summary>
    public static bool IsFirstLevel(string section) => Of(section)?.OneGroup == true || SubTabs.LeaderOf(section) == section;

    /// <summary>R-2323: the tab with the one it is under, as the window shows them.</summary>
    public static string PathOf(string section, Func<string, string> titleOf)
    {
        ArgumentNullException.ThrowIfNull(titleOf);
        return IsFirstLevel(section) ? titleOf(section) : $"{titleOf(SubTabs.LeaderOf(section))} / {titleOf(section)}";
    }

    /// <summary>R-1925: the tabs under the one shown, itself first; none when it is alone.</summary>
    /// <param name="tabs">Those that can be shown, in order.</param>
    public static IReadOnlyList<string> Under(IEnumerable<string> tabs, string current)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        if (Of(current)?.OneGroup != false)
        {
            return [];
        }

        List<string> under = [.. tabs.Where(t => SubTabs.LeaderOf(t) == SubTabs.LeaderOf(current))];
        return under.Count > 1 ? under : [];
    }

    /// <summary>R-1924: the families whose whole content is obtained, as R-1590 for a tab.</summary>
    public static IReadOnlySet<string> Finished(IEnumerable<SectionProgress> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        return sections.Where(s => s.Progress.Total > 0 && Of(s.Section) is not null).GroupBy(s => Of(s.Section)!.Id, StringComparer.Ordinal)
            .Where(g => g.All(s => s.Known && s.Progress.Owned >= s.Progress.Total)).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>R-1922: the place of each tab, on as few lines as hold them, all filled to the end and with as many tabs as one another.</summary>
    /// <param name="needs">The width that each title asks for.</param>
    public static IReadOnlyList<(float X, float Width, int Line)> Lines(IReadOnlyList<float> needs, float room)
    {
        ArgumentNullException.ThrowIfNull(needs);
        for (var lines = 1; ; lines++)
        {
            var split = Split(needs, lines);
            if (lines >= needs.Count || split.All(l => l.Sum() <= room))
            {
                return [.. split.SelectMany((line, row) => Fill(line, room).Select(t => (t.X, t.Width, row)))];
            }
        }
    }

    private static List<float[]> Split(IReadOnlyList<float> needs, int lines)
    {
        var (each, more) = Math.DivRem(needs.Count, lines);
        var (split, at) = (new List<float[]>(), 0);
        for (var line = 0; line < lines && at < needs.Count; line++)
        {
            var count = each + (line < more ? 1 : 0);
            split.Add([.. needs.Skip(at).Take(count)]);
            at += count;
        }

        return split;
    }

    /// <summary>The same width for all when every title fits in it, else what it needs and a share of the rest.</summary>
    private static IEnumerable<(float X, float Width)> Fill(float[] line, float room)
    {
        var same = room / line.Length;
        var rest = (room - line.Sum()) / line.Length;
        var x = 0f;
        foreach (var need in line)
        {
            var width = line.Max() <= same ? same : Math.Max(1f, need + rest);
            yield return (x, width);
            x += width;
        }
    }

    private static IReadOnlyList<string> Of(params CollectibleKind[] kinds) => [.. kinds.Select(k => k.ToString())];
}

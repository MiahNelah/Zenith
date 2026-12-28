using System.Globalization;
using System.Text.Json;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>
/// R-680: what one fight of a duty gives. <see cref="Fight"/> from 0, or <see cref="Loot.Coffers"/>, or <see cref="Loot.Elsewhere"/>;
/// <see cref="Bosses"/>: BNpcName rows.
/// </summary>
public sealed record LootGroup(int Fight, IReadOnlyList<uint> Bosses, IReadOnlyList<uint> Items);

/// <summary>R-681. <see cref="State"/>: null when the plugin does not follow it.</summary>
public sealed record LootItem(uint Id, string Name, uint Icon, bool Equipment, QuestState? State)
{
    /// <summary>R-1822: missing, and the events that gave it are over.</summary>
    public bool Missed { get; init; }

    /// <summary>What <see cref="Id"/> is: an item, a whole outfit (R-1853) a monster (R-1860) or an aether current (R-1870).</summary>
    public InfoKind Kind { get; init; } = InfoKind.Item;

    /// <summary>What the mouse shows of what is not an item.</summary>
    public string Hint { get; init; } = string.Empty;

    public InfoTarget Page => Line ?? new(Kind, Id);

    /// <summary>R-1950: the line of its tab, for what no item gives; null for the rest.</summary>
    public InfoTarget? Line { get; init; }

    /// <summary>R-1870: where it is on the map, null when unknown.</summary>
    public QuestPlace? Place { get; init; }

    /// <summary>R-1870: the quest that gives it, 0 for none.</summary>
    public uint Quest { get; init; }

    /// <summary>R-698: what this coffer contains, empty for any other item.</summary>
    public IReadOnlyList<LootItem> Contents { get; init; } = [];
}

/// <summary>Spec F63.</summary>
public static class Loot
{
    public const int Coffers = 1000;
    public const int Elsewhere = 1001;
    public const int Bought = 1002; // R-1851

    /// <summary>R-682: the CSV files of LuminaSupplemental, by duty (ContentFinderCondition row).</summary>
    public static IReadOnlyDictionary<uint, IReadOnlyList<LootGroup>> FromSupplemental(string bosses, string bossChests, string bossDrops, string chests, string chestItems, string drops)
    {
        const string Duty = "ContentFinderConditionId";
        var fights = SupplementalCsv.Read(bosses, "RowId", Duty, "FightNo", "BNpcNameId");
        var fightOf = fights.ToDictionary(f => f[0], f => (Duty: f[1], Fight: (int)f[2]));
        var chestOf = SupplementalCsv.Read(chests, "RowId", Duty, "DungeonBossId")
            .ToDictionary(c => c[0], c => (Duty: c[1], Fight: fightOf.TryGetValue(c[2], out var f) && f.Duty == c[1] ? f.Fight : Coffers));
        var found = new List<(uint Duty, int Fight, uint Item)>();
        found.AddRange(SupplementalCsv.Read(bossChests, Duty, "FightNo", "ItemId").Concat(SupplementalCsv.Read(bossDrops, Duty, "FightNo", "ItemId")).Select(r => (r[0], (int)r[1], r[2])));
        found.AddRange(SupplementalCsv.Read(chestItems, "ChestId", "ItemId").Where(r => chestOf.ContainsKey(r[0])).Select(r => (chestOf[r[0]].Duty, chestOf[r[0]].Fight, r[1])));
        found.AddRange(SupplementalCsv.Read(drops, Duty, "ItemId").Select(r => (r[0], Elsewhere, r[1])));

        var names = fights.ToLookup(f => (f[1], (int)f[2]), f => f[3]);
        var count = fights.GroupBy(f => f[1]).ToDictionary(g => g.Key, g => g.Select(f => f[2]).Distinct().Count());
        return found.Where(f => f.Duty != 0 && f.Item != 0).GroupBy(f => f.Duty).OrderBy(g => g.Key).ToDictionary(g => g.Key, g =>
        {
            var used = g.Select(f => f.Fight).Where(f => f < Coffers).Distinct().ToList();
            int? only = used.Count == 1 && count.GetValueOrDefault(g.Key) <= 1 ? used[0] : null; // the coffers of a single fight are the boss's
            return (IReadOnlyList<LootGroup>)
            [
                .. g.GroupBy(f => f.Fight == Coffers && only is { } boss ? boss : f.Fight).OrderBy(f => f.Key)
                    .Select(f => new LootGroup(f.Key, [.. names[(g.Key, f.Key)].Where(n => n != 0).Distinct()], [.. f.Select(i => i.Item).Distinct().Order()])),
            ];
        });
    }

    /// <summary>{"version":1,"duties":{"4":[[fight,[bosses],[items]]]}}</summary>
    public static string Serialize(IReadOnlyDictionary<uint, IReadOnlyList<LootGroup>> loot)
    {
        ArgumentNullException.ThrowIfNull(loot);
        return JsonSerializer.Serialize(new
        {
            version = 1,
            duties = loot.OrderBy(d => d.Key).ToDictionary(d => d.Key.ToString(CultureInfo.InvariantCulture), d => d.Value.Select(g => new object[] { g.Fight, g.Bosses, g.Items })),
        });
    }

    /// <summary>Never throws: an invalid document gives nothing.</summary>
    public static IReadOnlyDictionary<uint, IReadOnlyList<LootGroup>> Parse(string? json)
    {
        var result = new Dictionary<uint, IReadOnlyList<LootGroup>>();
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        static uint[] Numbers(JsonElement e) => [.. e.EnumerateArray().Select(n => n.GetUInt32())];
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.GetProperty("version").GetInt32() != 1)
            {
                return result;
            }

            foreach (var duty in doc.RootElement.GetProperty("duties").EnumerateObject())
            {
                result[uint.Parse(duty.Name, NumberStyles.None, CultureInfo.InvariantCulture)] =
                    [.. duty.Value.EnumerateArray().Select(g => new LootGroup(g[0].GetInt32(), Numbers(g[1]), Numbers(g[2])))];
            }

            return result;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or IndexOutOfRangeException)
        {
            return new Dictionary<uint, IReadOnlyList<LootGroup>>();
        }
    }

    /// <summary>R-683.</summary>
    public static IReadOnlyList<LootGroup> Of(IReadOnlyDictionary<uint, IReadOnlyList<LootGroup>> loot, DutyRow duty)
    {
        ArgumentNullException.ThrowIfNull(loot);
        ArgumentNullException.ThrowIfNull(duty);
        var parts = duty.Contents.Append(duty.Id).Distinct().Where(loot.ContainsKey).ToList();
        return parts.Count switch
        {
            0 => [],
            1 => loot[parts[0]],
            _ => [new LootGroup(Elsewhere, [], [.. parts.SelectMany(p => loot[p]).SelectMany(g => g.Items).Distinct().Order()])], // the fights of several duties do not follow each other
        };
    }

    /// <summary>R-751, R-752: the categories of a loot, none when one list is enough.</summary>
    public static IReadOnlyList<int> Parts(IReadOnlyList<LootGroup> groups, Func<uint, LootItem?> itemOf)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(itemOf);
        var parts = groups.Where(g => g.Items.Any(i => itemOf(i) is not null)).Select(g => g.Fight).Distinct().Order().ToList();
        return (parts.Count == 1 && parts[0] != Bought) || (parts.Contains(0) && parts.Count(p => p < Coffers) == 1) ? [] : parts;
    }

    /// <summary>R-773: every category to show for these parts, the empty ones included.</summary>
    public static IReadOnlyList<int> Slots(IReadOnlyList<int> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        IReadOnlyList<int> bought = parts.Contains(Bought) ? [Bought] : [];
        return parts.Count == bought.Count ? bought : [.. Enumerable.Range(0, parts.Where(p => p < Coffers).Select(p => p + 1).DefaultIfEmpty().Max()), Coffers, Elsewhere, .. bought];
    }

    /// <summary>R-1140: what has no boss nor coffer is given at the end. So are the treasures of a hunt (R-1342). Not where the loot comes from elsewhere (deep and variant dungeons, field operations), nor for several contents.</summary>
    public static bool GivenAtTheEnd(DutyRow duty)
    {
        ArgumentNullException.ThrowIfNull(duty);
        const uint Dungeon = 2;
        const uint Trial = 4;
        const uint Raid = 5;
        const uint Treasure = 9;
        const uint Ultimate = 28;
        const uint Chaotic = 37;
        return duty.ContentType == Treasure || (duty.ContentType is Dungeon or Trial or Raid or Ultimate or Chaotic && duty.Contents.All(c => c == duty.Id));
    }

    /// <summary>R-1902: what the button of a part of this duty says; the whole loot of a variant or deep dungeon is its rewards.</summary>
    public static string PartLabel(int part, DutyRow duty, Language language)
        => part == Elsewhere && HasOwnRewards(duty) ? Loc.Get(language, Text.InfoRewards) : PartLabel(part, language, GivenAtTheEnd(duty));

    public static bool HasOwnRewards(DutyRow duty) => Duties.KindOf(duty) is CollectibleKind.VariantDungeon or CollectibleKind.DeepDungeon;

    /// <summary>R-751: what the button of a part says.</summary>
    /// <param name="end">R-1140.</param>
    public static string PartLabel(int part, Language language, bool end = false) => part switch
    {
        Coffers => Loc.Get(language, Text.LootCoffersShort),
        Bought => Loc.Get(language, Text.PageGoods),
        Elsewhere => Loc.Get(language, end ? Text.LootCompletionShort : Text.LootOtherShort),
        _ => Loc.Format(language, Text.LootBoss, part + 1),
    };

    /// <summary>R-680, R-681. <paramref name="itemOf"/>: null for an item the game does not name.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(string title, IReadOnlyList<LootGroup> groups, Func<uint, string?> bossName, Func<uint, LootItem?> itemOf, Language language, int? part = null, bool end = false)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(bossName);
        ArgumentNullException.ThrowIfNull(itemOf);
        var items = groups.SelectMany(g => g.Items).Distinct().Select(itemOf).OfType<LootItem>().ToDictionary(i => i.Id);
        var rows = new List<QuestInfoRow> { new(title) { IsHeader = true } };
        if (items.Count == 0)
        {
            return rows;
        }

        rows.Add(new QuestInfoRow(Loc.Get(language, Text.InfoRewards)) { IsHeader = true }); // R-1420
        AddCount(rows, items.Values.Concat(items.Values.SelectMany(i => i.Contents)), language); // R-698
        IEnumerable<LootItem> Named(IEnumerable<uint> ids) => Sorted(ids.Distinct().Where(items.ContainsKey).Select(i => items[i]));
        if (part is null && Parts(groups, itemOf).Count == 0) // R-752
        {
            rows.AddRange(Named(groups.SelectMany(g => g.Items)).Select(Line));
            return rows;
        }

        foreach (var group in groups.Where(g => part is null || g.Fight == part).OrderBy(g => g.Fight))
        {
            var lines = Named(group.Items).ToList();
            if (lines.Count == 0)
            {
                continue;
            }

            if ((part is null ? Heading(group, bossName, language, end) : BossNames(group, bossName)) is { Length: > 0 } heading)
            {
                rows.Add(new QuestInfoRow(heading) { IsHeader = true });
            }

            rows.AddRange(lines.Select(Line));
        }

        return rows;
    }

    /// <summary>R-698: the contents of a coffer.</summary>
    public static IReadOnlyList<QuestInfoRow> Contents(LootItem coffer, Language language)
    {
        ArgumentNullException.ThrowIfNull(coffer);
        var rows = new List<QuestInfoRow> { new(coffer.Name) { IsHeader = true } };
        AddCount(rows, coffer.Contents, language);
        rows.AddRange(Sorted(coffer.Contents.DistinctBy(i => i.Id)).Select(Line));
        return rows;
    }

    private static IOrderedEnumerable<LootItem> Sorted(IEnumerable<LootItem> items) => items.OrderBy(i => i.Equipment ? 1 : i.State is not null ? 0 : 2).ThenBy(i => i.Id);

    /// <summary>How many of the followed items are obtained; null when none is followed.</summary>
    private static (RowStatus Status, string Text)? Progress(IEnumerable<LootItem> items)
    {
        var states = items.DistinctBy(i => i.Id).Where(i => i.State is not { Text.Length: 0 }).Select(i => i.State?.Status).OfType<RowStatus>().ToList();
        if (states.Count == 0)
        {
            return null;
        }

        var owned = states.Count(s => s == RowStatus.Owned);
        var known = !states.Contains(RowStatus.Unknown);
        return (!known ? RowStatus.Unknown : owned == states.Count ? RowStatus.Owned : owned > 0 ? RowStatus.Available : RowStatus.Missing,
            string.Create(CultureInfo.InvariantCulture, $"{(known ? owned : "?")} / {states.Count}"));
    }

    private static void AddCount(List<QuestInfoRow> rows, IEnumerable<LootItem> items, Language language)
    {
        if (Progress(items) is { Status: not RowStatus.Unknown } progress) // R-771
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.LootOwned), progress.Text));
        }
    }

    /// <summary>R-681, R-698: an item and its state, that of its contents for a coffer.</summary>
    public static QuestInfoRow Line(LootItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var row = new QuestInfoRow(string.Empty, item.Name) { Icon = item.Icon, Name = item.Name, ItemId = item.Id, State = item.State };
        return item.State is not null || item.Contents.Count == 0 ? row with { Inside = item.Page } // R-1327
            : row with { Inside = new InfoTarget(InfoKind.Container, item.Id), Status = Progress(item.Contents)?.Status, StatusText = Progress(item.Contents)?.Text };
    }

    internal static string BossNames(LootGroup group, Func<uint, string?> bossName)
    {
        const int MaxNames = 2;
        var names = group.Bosses.Select(bossName).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => Names.Capitalize(n!.Trim())).Distinct().ToList();
        return string.Join(", ", names.Take(MaxNames)) + (names.Count > MaxNames ? "…" : string.Empty);
    }

    private static string Heading(LootGroup group, Func<uint, string?> bossName, Language language, bool end)
    {
        if (group.Fight >= Coffers)
        {
            return Loc.Get(language, group.Fight == Coffers ? Text.LootCoffers : group.Fight == Bought ? Text.LootBought : end ? Text.LootCompletion : Text.LootOther);
        }

        var rank = Loc.Format(language, Text.LootBoss, group.Fight + 1);
        var name = BossNames(group, bossName);
        return name.Length == 0 ? rank : $"{rank} : {name}";
    }
}

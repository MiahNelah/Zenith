using Zenith.Core.Collectibles;

namespace Zenith.Core.Overview;

/// <summary>Sections of the tracker: outfits and every collectible kind (spec F20, F22).</summary>
public static class Sections
{
    public const string Outfit = "Outfit";

    /// <summary>R-303: wished outfit pieces.</summary>
    public const string OutfitPiece = "OutfitPiece";

    public static IReadOnlyList<string> All { get; } = [Outfit, OutfitPiece, .. Enum.GetNames<CollectibleKind>().Where(k => k is not (nameof(CollectibleKind.FieldOperation) or nameof(CollectibleKind.Diadem) or nameof(CollectibleKind.Firmament) or nameof(CollectibleKind.IslandSanctuary) or nameof(CollectibleKind.SoulCrystal)))];

    /// <summary>R-530: the original order of the tabs.</summary>
    public static IReadOnlyList<string> DefaultOrder { get; } =
    [
        Outfit,
        nameof(CollectibleKind.Armour), // R-640
        nameof(CollectibleKind.Weapon),
        nameof(CollectibleKind.Tool),
        nameof(CollectibleKind.Craft), // R-650
        nameof(CollectibleKind.Instance), // F167
        nameof(CollectibleKind.Dungeon),
        nameof(CollectibleKind.VariantDungeon), // R-1780
        nameof(CollectibleKind.DeepDungeon),
        nameof(CollectibleKind.Trial),
        nameof(CollectibleKind.Raid),
        nameof(CollectibleKind.AllianceRaid), // R-1740
        nameof(CollectibleKind.Leve),
        nameof(CollectibleKind.Quest),
        nameof(CollectibleKind.Mount),
        nameof(CollectibleKind.Minion),
        nameof(CollectibleKind.Barding),
        nameof(CollectibleKind.FashionAccessory),
        nameof(CollectibleKind.Facewear),
        nameof(CollectibleKind.Hairstyle),
        nameof(CollectibleKind.Emote),
        nameof(CollectibleKind.Orchestrion),
        nameof(CollectibleKind.FadedRoll), // R-1221
        nameof(CollectibleKind.TripleTriadCard),
        nameof(CollectibleKind.PortraitFrame),
        nameof(CollectibleKind.PortraitKit), // R-1632
        nameof(CollectibleKind.Fish),
        nameof(CollectibleKind.Tackle), // R-1221
        nameof(CollectibleKind.Vista),
        nameof(CollectibleKind.AetherCurrent), // F147
        nameof(CollectibleKind.HuntingLog), // F149
        nameof(CollectibleKind.Delivery), // F164
        nameof(CollectibleKind.Tribe), // F165
        nameof(CollectibleKind.Job), // F166
        nameof(CollectibleKind.BlueMagic),
        nameof(CollectibleKind.Beast),
        nameof(CollectibleKind.Achievement),
        nameof(CollectibleKind.Title),
        nameof(CollectibleKind.SideContent), // R-1250
        nameof(CollectibleKind.Eureka),
        nameof(CollectibleKind.Bozja),
        nameof(CollectibleKind.OccultCrescent),
        nameof(CollectibleKind.CosmicExploration),
        nameof(CollectibleKind.Voyage), // F130
        nameof(CollectibleKind.Event), // F131
        nameof(CollectibleKind.Fate), // R-696, R-724: from here on, information
        nameof(CollectibleKind.Monster), // R-760
        nameof(CollectibleKind.Npc), // R-1100
        nameof(CollectibleKind.Memento), // R-1410
        nameof(CollectibleKind.Material), // R-720
        nameof(CollectibleKind.Consumable),
        nameof(CollectibleKind.Furnishing),
        nameof(CollectibleKind.HouseExterior),
        nameof(CollectibleKind.HouseInterior),
        nameof(CollectibleKind.OutdoorFurnishing),
        nameof(CollectibleKind.Tabletop),
        nameof(CollectibleKind.WallMounted),
        nameof(CollectibleKind.Painting),
        nameof(CollectibleKind.Materia),
        nameof(CollectibleKind.Dye),
        nameof(CollectibleKind.Gardening),
        nameof(CollectibleKind.Vessel),
        nameof(CollectibleKind.Misc),
        nameof(CollectibleKind.OtherMisc), // R-1221
        nameof(CollectibleKind.Currency),
        nameof(CollectibleKind.Coffer),
        nameof(CollectibleKind.TreasureMap),
    ];

    /// <summary>R-724: a tab that informs, without anything to follow.</summary>
    public static bool IsInformation(string? section) => Enum.TryParse<CollectibleKind>(section, out var kind) && !Fates.HasState(kind);

    /// <summary>R-1366: in the lower part of the side bar.</summary>
    public static bool IsBelow(string? section) => IsInformation(section) && !Areas.Kinds.Any(k => k.ToString() == section);

    public static string Of(CollectibleKind kind) => kind.ToString();

    public static bool IsKnown(string? section) => section is not null && All.Contains(section, StringComparer.Ordinal);
}

/// <summary>One trackable object, for the recap (spec F20).</summary>
/// <param name="InTotal">R-507: false for what only counts in its section.</param>
public sealed record ProgressItem(string Section, uint Id, bool Owned, int? Expansion, bool InTotal = true);

public sealed record Progress(int Owned, int Total)
{
    public float Ratio => Total == 0 ? 0f : (float)Owned / Total;
}

public sealed record SectionProgress(string Section, Progress Progress, bool Known);

public sealed record ExpansionProgress(int? Expansion, Progress Progress);

public sealed record Recap(Progress Global, IReadOnlyList<SectionProgress> Sections, IReadOnlyList<ExpansionProgress> Expansions);

/// <summary>Spec F20.</summary>
public static class RecapBuilder
{
    /// <param name="sections">Sections in display order.</param>
    /// <param name="knownSections">Sections whose ownership is known (R-191).</param>
    public static Recap Build(IReadOnlyList<string> sections, IEnumerable<ProgressItem> items, IReadOnlySet<string> knownSections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(knownSections);

        var order = sections.Distinct(StringComparer.Ordinal).ToList();
        var listed = order.ToHashSet(StringComparer.Ordinal);
        var counted = items
            .Where(i => listed.Contains(i.Section))
            .DistinctBy(i => (i.Section, i.Id))
            .Select(i => i with { Owned = i.Owned && knownSections.Contains(i.Section) }) // R-191
            .ToList();

        static Progress Sum(IEnumerable<ProgressItem> part)
        {
            var list = part.ToList();
            return new Progress(list.Count(i => i.Owned), list.Count);
        }

        return new Recap(
            Sum(counted.Where(i => i.InTotal)), // R-507
            [.. order.Select(s => new SectionProgress(s, Sum(counted.Where(i => i.Section == s)), knownSections.Contains(s)))],
            [.. Expansions.Group(counted.Where(i => i.InTotal), i => i.Expansion).Select(g => new ExpansionProgress(g.Expansion, Sum(g.Items)))]);
    }
}

/// <summary>Spec F21.</summary>
public static class Expansions
{
    /// <summary>R-200: "7.57" → 5; null when unknown.</summary>
    public static int? FromPatch(string? patch)
    {
        var text = patch?.Trim() ?? string.Empty;
        var dot = text.IndexOf('.', StringComparison.Ordinal);
        var major = dot < 0 ? text : text[..dot];
        if (major.Length is 0 or > 3 || !major.All(char.IsAsciiDigit))
        {
            return null;
        }

        var value = int.Parse(major, System.Globalization.CultureInfo.InvariantCulture);
        return value >= 2 ? value - 2 : null;
    }

    /// <summary>The first patch of an expansion, the inverse of <see cref="FromPatch"/>.</summary>
    public static string Patch(int expansion) => $"{(expansion + 2).ToString(System.Globalization.CultureInfo.InvariantCulture)}.0";

    /// <summary>R-203.</summary>
    public static IReadOnlyList<ExpansionGroup<T>> Group<T>(IEnumerable<T> items, Func<T, int?> expansionOf)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(expansionOf);
        return [.. items
            .GroupBy(expansionOf)
            .OrderBy(g => g.Key is null ? 1 : 0)
            .ThenBy(g => g.Key ?? 0)
            .Select(g => new ExpansionGroup<T>(g.Key, [.. g]))];
    }
}

public sealed record ExpansionGroup<T>(int? Expansion, IReadOnlyList<T> Items);

/// <summary>Spec R-201: patches per source file and id.</summary>
public static class PatchTable
{
    private static readonly System.Text.Json.JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static IReadOnlyDictionary<string, IReadOnlyDictionary<uint, string>> Parse(string? json)
    {
        var result = new Dictionary<string, IReadOnlyDictionary<uint, string>>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != System.Text.Json.JsonValueKind.Object
                || !root.TryGetProperty("version", out var version) || version.ValueKind != System.Text.Json.JsonValueKind.Number
                || !version.TryGetInt32(out var v) || v != 1
                || !root.TryGetProperty("kinds", out var kinds) || kinds.ValueKind != System.Text.Json.JsonValueKind.Object)
            {
                return result;
            }

            foreach (var kind in kinds.EnumerateObject())
            {
                if (kind.Value.ValueKind != System.Text.Json.JsonValueKind.Object)
                {
                    continue;
                }

                var patches = new Dictionary<uint, string>();
                foreach (var entry in kind.Value.EnumerateObject())
                {
                    if (entry.Name.All(char.IsAsciiDigit)
                        && uint.TryParse(entry.Name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id) && id != 0
                        && entry.Value.ValueKind == System.Text.Json.JsonValueKind.String
                        && entry.Value.GetString() is { } patch && patch.Trim().Length > 0)
                    {
                        patches.TryAdd(id, patch.Trim());
                    }
                }

                result[kind.Name] = patches;
            }
        }
        catch (System.Text.Json.JsonException)
        {
            result.Clear();
        }

        return result;
    }

    public static string Serialize(IReadOnlyDictionary<string, IReadOnlyDictionary<uint, string>> kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        var body = kinds.OrderBy(k => k.Key, StringComparer.Ordinal).ToDictionary(
            k => k.Key,
            k => k.Value.OrderBy(p => p.Key).ToDictionary(p => p.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), p => p.Value));
        return System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { ["version"] = 1, ["kinds"] = body }, Indented);
    }

    /// <summary>R-201: re-keys a table (facewear item → style), first patch by increasing key.</summary>
    public static IReadOnlyDictionary<uint, string> Remap(IReadOnlyDictionary<uint, string> patches, Func<uint, uint?> map)
    {
        ArgumentNullException.ThrowIfNull(patches);
        ArgumentNullException.ThrowIfNull(map);
        var result = new Dictionary<uint, string>();
        foreach (var (key, patch) in patches.OrderBy(p => p.Key))
        {
            if (map(key) is { } target && target != 0)
            {
                result.TryAdd(target, patch);
            }
        }

        return result;
    }

    /// <summary>R-202: patch of the id, else of the first variant that has one.</summary>
    public static string? For(IReadOnlyDictionary<uint, string> patches, uint id, IEnumerable<uint> variants)
    {
        ArgumentNullException.ThrowIfNull(patches);
        ArgumentNullException.ThrowIfNull(variants);
        foreach (var candidate in variants.Prepend(id))
        {
            if (patches.TryGetValue(candidate, out var patch) && !string.IsNullOrWhiteSpace(patch))
            {
                return patch;
            }
        }

        return null;
    }
}

/// <summary>Spec F22.</summary>
public static class Wishlist
{
    public static string Key(string section, uint id)
    {
        if (!Sections.IsKnown(section))
        {
            throw new ArgumentException($"Unknown section '{section}'.", nameof(section));
        }

        ArgumentOutOfRangeException.ThrowIfZero(id);
        return $"{section}:{id.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
    }

    /// <summary>R-210: null for malformed entries.</summary>
    public static (string Section, uint Id)? Parse(string? key)
    {
        var colon = key?.IndexOf(':', StringComparison.Ordinal) ?? -1;
        if (key is null || colon <= 0)
        {
            return null;
        }

        var section = key[..colon];
        var digits = key[(colon + 1)..];
        return Sections.IsKnown(section)
               && digits.Length is > 0 and <= 10 && digits[0] != '0' && digits.All(char.IsAsciiDigit)
               && uint.TryParse(digits, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id) && id != 0
            ? (section, id)
            : null;
    }

    /// <summary>R-1741: the wishes of a tab that are now in another one; false when there is none.</summary>
    public static bool Move(ISet<string> list, string from, string to, Func<uint, bool> moves)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(moves);
        var moved = list.Select(k => (Key: k, Wish: Parse(k))).Where(k => k.Wish is { } wish && wish.Section == from && moves(wish.Id)).ToList();
        foreach (var (key, wish) in moved)
        {
            list.Remove(key);
            list.Add(Key(to, wish!.Value.Id));
        }

        return moved.Count > 0;
    }

    /// <summary>R-240: the character's list (null without a character), taking over the former shared list.</summary>
    public static HashSet<string>? ForCharacter(IDictionary<string, HashSet<string>> lists, ISet<string> shared, ulong contentId)
    {
        ArgumentNullException.ThrowIfNull(lists);
        ArgumentNullException.ThrowIfNull(shared);
        if (contentId == 0)
        {
            return null;
        }

        var key = contentId.ToString("X16", System.Globalization.CultureInfo.InvariantCulture);
        if (!lists.TryGetValue(key, out var list) || list is null)
        {
            list = new HashSet<string>(StringComparer.Ordinal);
            lists[key] = list;
        }

        if (shared.Count > 0)
        {
            list.UnionWith(shared);
            shared.Clear();
        }

        return list;
    }

    /// <summary>R-242: removes the obtained entries; returns them.</summary>
    public static IReadOnlyList<string> Prune(ISet<string> wishlist, Func<string, uint, bool> obtained)
    {
        ArgumentNullException.ThrowIfNull(wishlist);
        ArgumentNullException.ThrowIfNull(obtained);
        var removed = wishlist.Where(k => Parse(k) is { } e && obtained(e.Section, e.Id)).ToList();
        foreach (var key in removed)
        {
            wishlist.Remove(key);
        }

        return removed;
    }

    /// <summary>R-211, R-241: returns true when the entry is now in the list; an obtained item is never added.</summary>
    public static bool Toggle(ISet<string> wishlist, string section, uint id, bool obtained)
    {
        ArgumentNullException.ThrowIfNull(wishlist);
        var key = Key(section, id);
        if (wishlist.Remove(key) || obtained)
        {
            return false;
        }

        wishlist.Add(key);
        return true;
    }

    /// <summary>R-211: returns true when the entry is now in the list.</summary>
    public static bool Toggle(ISet<string> wishlist, string section, uint id) => Toggle(wishlist, section, id, obtained: false);

    /// <summary>R-441: removes every entry; returns how many there were.</summary>
    public static int Clear(ISet<string> wishlist)
    {
        ArgumentNullException.ThrowIfNull(wishlist);
        var count = wishlist.Count;
        wishlist.Clear();
        return count;
    }
}

/// <summary>Spec F23.</summary>
public static class CategorySelection
{
    /// <summary>R-220: sets or clears inclusion, keeping include and exclude disjoint.</summary>
    public static void SetIncluded(ISet<string> include, ISet<string> exclude, string category, bool on) => Set(include, exclude, category, on);

    public static void SetExcluded(ISet<string> include, ISet<string> exclude, string category, bool on) => Set(exclude, include, category, on);

    private static void Set(ISet<string> target, ISet<string> other, string category, bool on)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(category);
        RemoveAll(target, category);
        if (on)
        {
            RemoveAll(other, category);
            target.Add(category);
        }
    }

    /// <summary>Removes every spelling of the category (the sets may be case-sensitive).</summary>
    private static void RemoveAll(ISet<string> set, string category)
    {
        foreach (var existing in set.Where(c => Sources.SourceCategories.Comparer.Equals(c, category)).ToList())
        {
            set.Remove(existing);
        }
    }
}

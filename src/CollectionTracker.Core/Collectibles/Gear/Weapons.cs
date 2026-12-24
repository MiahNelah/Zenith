using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-510: a main hand or off hand item; <see cref="Category"/> comes from <see cref="Weapons.CategoryOf"/>, <see cref="Jobs"/> the jobs that use it.</summary>
public sealed record WeaponRow(uint Id, string? Name, uint Icon, int Level, int ItemLevel, string? Category, IReadOnlyList<string> Jobs, bool Legacy = false);

/// <summary>Spec F47: every weapon or every tool, the relics as stages.</summary>
public static class Weapons
{
    public const string JobFacet = Relics.JobFacet;
    public const string LevelFacet = "level";

    public const string Combat = "Weapons";
    public const string Shields = "Shields";
    public const string Crafting = "Crafting Tools";
    public const string Gathering = "Gathering Tools";

    /// <summary>R-510: from the ItemUICategory row.</summary>
    public static string CategoryOf(uint uiCategory) => uiCategory switch
    {
        11 => Shields,
        >= 12 and <= 27 => Crafting,
        >= 28 and <= 32 or 99 => Gathering,
        _ => Combat,
    };

    private const int OtherOrder = 10_000_000;

    /// <param name="tools">R-510: the tools tab, else the weapons tab.</param>
    /// <param name="jobOrder">Job names in display order (R-506).</param>
    public static RelicCatalog Build(IReadOnlyList<RelicSeries> series, IEnumerable<WeaponRow> weapons, bool tools, IReadOnlyList<string> jobOrder, Language language)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(weapons);
        ArgumentNullException.ThrowIfNull(jobOrder);
        var all = weapons.Where(w => w.Category is Crafting or Gathering == tools && w.Id != 0 && !string.IsNullOrWhiteSpace(w.Name) && w.Icon != 0).DistinctBy(w => w.Id).ToDictionary(w => w.Id);
        var relics = Relics.Build([.. series.Where(s => !Relics.IsArmour(s.Key) && Relics.IsTool(s.Key) == tools)], id => all.TryGetValue(id, out var w) ? new RelicItem(w.Name, w.Icon, w.Jobs.Count > 0 ? w.Jobs[0] : null) : null, language);
        var stages = relics.Rows.Select(r => r.Id).ToHashSet();

        var rows = relics.Rows.ToList();
        var sources = relics.Sources.Sets.ToDictionary(kv => kv.Key, kv => kv.Value);
        var patches = relics.Patches.ToDictionary(kv => kv.Key, kv => kv.Value);
        foreach (var weapon in all.Values.Where(w => !stages.Contains(w.Id)))
        {
            rows.Add(new RawCollectible(weapon.Id, weapon.Name, weapon.Icon, OtherOrder + (Math.Clamp(weapon.ItemLevel, 0, 99_999) * 100) + Math.Clamp(weapon.Level, 0, 99)));
            var category = weapon.Legacy ? SourceCategories.Legacy : string.IsNullOrWhiteSpace(weapon.Category) ? SourceCategories.Unknown : weapon.Category.Trim();
            sources[weapon.Id] = [new SetSource(category, Loc.Format(language, Text.WeaponLevels, weapon.Level, weapon.ItemLevel)) { Facts = new SourceFacts { Level = weapon.Level, ItemLevel = weapon.ItemLevel } }];
            patches[weapon.Id] = Expansions.Patch(Fishing.ExpansionOfLevel(weapon.Level)); // R-511
        }

        return new RelicCatalog(rows, new SourceMetadata(sources), patches, relics.Lines,
        [
            FacetBuilder.Job(all.ToDictionary(kv => kv.Key, kv => kv.Value.Jobs), jobOrder),
            LevelFacetOf(all.Values.Select(w => (w.Id, w.Level)).ToList()),
        ]);
    }

    /// <summary>R-475, R-506, R-665: levels by ten; the maximum level alone when it begins a range.</summary>
    public static Facet LevelFacetOf(IReadOnlyList<(uint Id, int Level)> levels)
    {
        ArgumentNullException.ThrowIfNull(levels);
        static string Key(int level) => (level / 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var top = levels.Select(l => l.Level).DefaultIfEmpty(0).Max();
        return new Facet(LevelFacet, Text.FacetLevel,
            [.. levels.Where(l => l.Level > 0).Select(l => l.Level / 10).Distinct().Order()
                .Select(d => new FacetOption(Key(d * 10), d > 0 && d * 10 == top ? $"{top}" : $"{Math.Max(1, d * 10)}–{(d * 10) + 9}"))],
            levels.ToDictionary(l => l.Id, l => (IReadOnlyList<string>)(l.Level > 0 ? [Key(l.Level)] : [])));
    }
}

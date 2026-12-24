using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-650: a recipe; <see cref="Craft"/> orders the crafters, <see cref="Patch"/> is 750 for 7.5, 0 when unknown.</summary>
public sealed record CraftRow(uint Id, uint ItemId, string? Name, uint Icon, uint Craft, string Job, int Level, int Stars = 0, int Patch = 0)
{
    /// <summary>R-654.</summary>
    public string ItemType { get; init; } = string.Empty;

    public int ItemTypeOrder { get; init; }

    /// <summary>R-653: name of its master book.</summary>
    public string? Book { get; init; }

    public bool Cosmic { get; init; }

    public bool Collectable { get; init; }
}

/// <summary><see cref="Items"/>: item of each recipe (R-656); <see cref="Jobs"/>: its crafter (R-654).</summary>
public sealed record CraftCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets,
    IReadOnlyDictionary<uint, uint> Items, IReadOnlyDictionary<uint, string> Jobs);

/// <summary>Spec F60.</summary>
public static class Crafting
{
    public const string Log = "CraftLog";
    public const string Master = "CraftMaster";
    public const string Cosmic = "CraftCosmic";
    public const string Collectable = "CraftCollectable";
    public const string Other = "CraftOther";

    /// <summary>R-651: from here on, the game does not remember that a recipe was made.</summary>
    public const uint UntrackedBase = 30_000;

    public static bool IsTracked(uint recipe) => recipe < UntrackedBase;

    public static CraftCatalog Build(IEnumerable<CraftRow> recipes, Language language)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        var all = recipes.Where(r => r.Id != 0 && r.ItemId != 0 && r.Icon != 0 && !string.IsNullOrWhiteSpace(r.Name)).DistinctBy(r => r.Id).ToList();
        var jobs = all.ToDictionary(r => r.Id, r => Names.Capitalize(r.Job.Trim()) ?? string.Empty);
        return new CraftCatalog(
            [.. all.Select(r => new RawCollectible(r.Id, r.Name, r.Icon, ((int)Math.Min(r.Craft, 99) * 100_000) + (Math.Clamp(r.Level, 0, 999) * 100) + Math.Clamp(r.Stars, 0, 99)))],
            new SourceMetadata(all.ToDictionary(r => r.Id, r => (IReadOnlyList<SetSource>)[new SetSource(Category(r), Detail(r, language)) { Facts = new SourceFacts { Level = r.Level, Stars = r.Stars, Book = r.Book?.Trim() } }])),
            all.ToDictionary(r => r.Id, r => r.Patch >= 200 ? $"{r.Patch / 100}.{r.Patch % 100:00}" : Expansions.Patch(Fishing.ExpansionOfLevel(r.Level))), // R-655
            [
                FacetBuilder.Job(all.ToDictionary(r => r.Id, r => (IReadOnlyList<string>)(jobs[r.Id].Length > 0 ? [jobs[r.Id]] : [])), [.. all.OrderBy(r => r.Craft).Select(r => jobs[r.Id]).Distinct(StringComparer.Ordinal)]),
                new Facet(FacetBuilder.TypeFacet, Text.FacetType,
                    [.. all.Where(r => !string.IsNullOrWhiteSpace(r.ItemType)).GroupBy(r => r.ItemType, StringComparer.Ordinal).OrderBy(g => g.Min(r => r.ItemTypeOrder)).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => new FacetOption(g.Key, g.Key))],
                    all.ToDictionary(r => r.Id, r => (IReadOnlyList<string>)(string.IsNullOrWhiteSpace(r.ItemType) ? [] : [r.ItemType]))),
                Weapons.LevelFacetOf([.. all.Select(r => (r.Id, r.Level))]),
            ],
            all.ToDictionary(r => r.Id, r => r.ItemId),
            jobs);
    }

    /// <summary>R-653.</summary>
    private static string Category(CraftRow recipe)
        => IsTracked(recipe.Id) ? Log
            : !string.IsNullOrWhiteSpace(recipe.Book) ? Master
            : recipe.Cosmic ? Cosmic
            : recipe.Collectable ? Collectable
            : Other;

    private static string Detail(CraftRow recipe, Language language)
    {
        var level = Loc.Format(language, Text.FishLevel, recipe.Level);
        var stars = recipe.Stars > 0 ? $" {new string('★', Math.Min(recipe.Stars, 9))}" : string.Empty;
        return (string.IsNullOrWhiteSpace(recipe.Book) ? string.Empty : $"{recipe.Book.Trim()}, ") + level + stars;
    }
}

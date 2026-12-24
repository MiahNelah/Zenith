using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec F29: a row of the game's Title sheet.</summary>
public sealed record TitleRow(uint Id, string? Masculine, string? Feminine, bool IsPrefix, int Order);

/// <summary>Spec R-291: an achievement that awards a title, with the achievement's own source (R-251).</summary>
public sealed record TitleReward(uint TitleId, uint AchievementId, string AchievementName, uint AchievementIcon, SetSource AchievementSource);

/// <summary>Titles as collectibles; <see cref="Achievements"/>: the awarding achievements of each title, ascending.</summary>
public sealed record TitleCatalog(IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, IReadOnlyList<uint>> Achievements)
{
    /// <summary>R-295: masculine and feminine forms of each title of the catalog.</summary>
    public IReadOnlyDictionary<uint, (string? Masculine, string? Feminine)> Forms { get; init; } = new Dictionary<uint, (string?, string?)>();
}

/// <summary>Spec F29.</summary>
public static class Titles
{
    /// <summary>R-290: one form when both are equal or one is empty, else "masculine / feminine"; null when both are empty.</summary>
    public static string? Name(string? masculine, string? feminine)
    {
        var m = Names.Capitalize(masculine?.Trim()) ?? string.Empty; // R-300
        var f = Names.Capitalize(feminine?.Trim()) ?? string.Empty;
        return (m.Length, f.Length) switch
        {
            (0, 0) => null,
            (0, _) => f,
            (_, 0) => m,
            _ => m == f ? m : $"{m} / {f}",
        };
    }

    /// <summary>R-295: the form of the character's gender, the other one when empty; both without character (R-290).</summary>
    public static string? Name(string? masculine, string? feminine, Outfits.Gender? gender)
    {
        if (gender is not { } g)
        {
            return Name(masculine, feminine);
        }

        var m = Names.Capitalize(masculine?.Trim());
        var f = Names.Capitalize(feminine?.Trim());
        var (own, other) = g == Outfits.Gender.Female ? (f, m) : (m, f);
        return !string.IsNullOrEmpty(own) ? own : string.IsNullOrEmpty(other) ? null : other;
    }

    /// <summary>R-295: the display name of a title of the catalog, null when unknown.</summary>
    public static string? NameFor(TitleCatalog catalog, uint id, Outfits.Gender? gender)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Forms.TryGetValue(id, out var forms) ? Name(forms.Masculine, forms.Feminine, gender) : null;
    }

    /// <summary>R-290, R-291.</summary>
    public static TitleCatalog Build(IEnumerable<TitleRow> rows, IEnumerable<TitleReward> rewards, Language language)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(rewards);
        var named = rows
            .Select(r => (Row: r, Name: Name(r.Masculine, r.Feminine)))
            .Where(r => r.Name is not null)
            .ToList();
        var ids = named.Select(r => r.Row.Id).ToHashSet();
        var byTitle = rewards
            .Where(r => ids.Contains(r.TitleId))
            .GroupBy(r => r.TitleId)
            .ToDictionary(g => g.Key, g => g.GroupBy(r => r.AchievementId).Select(a => a.First()).OrderBy(r => r.AchievementId).ToList());

        var catalog = named.Select(r => new RawCollectible(
            r.Row.Id,
            r.Name,
            0, // R-295: titles have no icon
            r.Row.Order,
            0,
            null,
            null)).ToList(); // R-322: no description
        var sources = byTitle.ToDictionary(
            p => p.Key,
            p => (IReadOnlyList<SetSource>)[.. p.Value.Select(r => new SetSource(r.AchievementSource.Category, r.AchievementName.Trim())).Distinct()]);
        var achievements = byTitle.ToDictionary(p => p.Key, p => (IReadOnlyList<uint>)[.. p.Value.Select(r => r.AchievementId)]);
        return new TitleCatalog(catalog, new SourceMetadata(sources), achievements)
        {
            Forms = named.ToDictionary(r => r.Row.Id, r => (r.Row.Masculine, r.Row.Feminine)),
        };
    }

    /// <summary>R-292: patch of the first awarding achievement that has one.</summary>
    public static IReadOnlyDictionary<uint, string> Patches(TitleCatalog catalog, IReadOnlyDictionary<uint, string> achievementPatches)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(achievementPatches);
        var patches = new Dictionary<uint, string>();
        foreach (var (title, achievements) in catalog.Achievements)
        {
            foreach (var achievement in achievements)
            {
                if (achievementPatches.TryGetValue(achievement, out var patch))
                {
                    patches[title] = patch;
                    break;
                }
            }
        }

        return patches;
    }
}

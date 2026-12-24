namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec R-251: filter category of an achievement, from the English names of its kind and category.</summary>
public static class AchievementSources
{
    private const string LegacyKind = "Legacy";
    private const string SeasonalEvents = "Seasonal Events";

    public static string Category(string? kindEnglish, string? categoryEnglish)
    {
        var kind = kindEnglish?.Trim() ?? string.Empty;
        var category = categoryEnglish?.Trim() ?? string.Empty;
        if (Sources.SourceCategories.Comparer.Equals(kind, LegacyKind))
        {
            return Sources.SourceCategories.Legacy;
        }

        if (Sources.SourceCategories.Comparer.Equals(category, SeasonalEvents))
        {
            return Sources.SourceCategories.Event;
        }

        return kind.Length == 0 ? Sources.SourceCategories.Unknown : kind;
    }

    /// <summary>R-250.</summary>
    public static int Order(int kindOrder, int categoryOrder, int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(kindOrder);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(kindOrder, 213);
        ArgumentOutOfRangeException.ThrowIfNegative(categoryOrder);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(categoryOrder, 999);
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(order, 9999);
        return (kindOrder * 10_000_000) + (categoryOrder * 10_000) + order;
    }
}

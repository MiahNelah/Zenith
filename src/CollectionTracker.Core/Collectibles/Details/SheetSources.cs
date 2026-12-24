using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1301: the sources of a line of a collection besides the ways to get its item.</summary>
public static class SheetSources
{
    /// <summary>Whether a way to get the item already says it; what is not certain stays.</summary>
    public static bool Repeats(SetSource source, IReadOnlyList<Origin> ways)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(ways);
        bool Any(params OriginKind[] kinds) => ways.Any(w => kinds.Contains(w.Kind) && !w.SellerUnknown);
        bool Named(OriginKind kind) => ways.Any(w => w.Kind == kind && Same(source.Label, w.Text));
        return source.Category.ToUpperInvariant() switch
        {
            "PURCHASE" => Any(OriginKind.Shop, OriginKind.Exchange, OriginKind.Company),
            "CRAFTING" => Any(OriginKind.Craft),
            "PREMIUM" => Any(OriginKind.Store),
            "VOYAGES" => Any(OriginKind.Voyage),
            "QUEST" => Named(OriginKind.Quest),
            "FATE" => Named(OriginKind.Fate),
            "DUNGEON" or "TRIAL" or "RAID" or "CHAOTIC RAID" or "V&C DUNGEON" => Named(OriginKind.Duty),
            _ => false,
        };
    }

    /// <summary>R-1324: without the lines that have no word: the cry of a creature that says nothing is ". . . . .".</summary>
    public static string Worded(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return string.Join('\n', text.ReplaceLineEndings("\n").Split('\n').Where(l => l.Any(char.IsLetterOrDigit)));
    }

    /// <summary>The same way told twice.</summary>
    public static bool Same(Origin a, Origin b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return a.Kind == b.Kind && (a.Quest, b.Quest) switch
        {
            (0, 0) => a.Inside is { } page && b.Inside is { } other ? (page.Kind, page.Id) == (other.Kind, other.Id) : Same(a.Text, b.Text),
            var (first, second) => first == second,
        };
    }

    private static bool Same(string label, string way)
    {
        var (a, b) = (Letters(label), Letters(way));
        return b.Length > 0 && a.Contains(b, StringComparison.OrdinalIgnoreCase);
    }

    private static string Letters(string text) => string.Concat(text.Where(char.IsLetterOrDigit));
}

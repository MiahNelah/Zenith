namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec R-142: the title of an unlock item, e.g. « Méthode de coiffure “Boucles” » → « Boucles », in every client language.</summary>
public static class ItemTitle
{
    private static readonly (char Open, char Close)[] Quotes = [('“', '”'), ('„', '“'), ('«', '»'), ('"', '"'), ('「', '」'), ('『', '』')];

    public static string Extract(string? itemName)
    {
        var name = (itemName ?? string.Empty).Trim();
        var title = NonEmpty(Quoted(name) ?? AfterColon(name), name);
        return NonEmpty(AfterDash(title), title);
    }

    private static string NonEmpty(string? candidate, string fallback) => string.IsNullOrEmpty(candidate) ? fallback : candidate;

    private static string? Quoted(string name)
    {
        var best = -1;
        var close = '\0';
        foreach (var (open, c) in Quotes)
        {
            var i = name.IndexOf(open, StringComparison.Ordinal);
            if (i >= 0 && (best < 0 || i < best))
            {
                best = i;
                close = c;
            }
        }

        if (best < 0)
        {
            return null;
        }

        var end = name.LastIndexOf(close);
        return end > best ? name[(best + 1)..end].Trim() : null;
    }

    private static string? AfterColon(string name)
    {
        var i = name.IndexOfAny([':', '：']);
        return i >= 0 ? name[(i + 1)..].Trim() : null;
    }

    private static string? AfterDash(string title)
    {
        var i = title.IndexOf(" - ", StringComparison.Ordinal);
        return i >= 0 ? title[(i + 3)..].Trim() : null;
    }
}

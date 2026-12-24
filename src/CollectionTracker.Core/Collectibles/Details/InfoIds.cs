namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1381: what a page is in the data of the game, to tell of it without a doubt; the same in every language.</summary>
public static class InfoIds
{
    /// <param name="item">The item at the top of the page, 0 for none.</param>
    public static string Of(InfoTarget page, uint item = 0)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (item != 0 && page.Id == item && page.Kind is not (InfoKind.Recipe or InfoKind.Workshop or InfoKind.Sources))
        {
            return Told("Item", item);
        }

        var own = Told(page.Kind == InfoKind.Sources ? page.Tab.ToString() : page.Kind.ToString(), page.Id);
        return item == 0 ? own : $"{own}, {Told("Item", item)}";
    }

    private static string Told(string what, uint id) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{what} {id}");

    /// <summary>A name, followed by its number while a key is held.</summary>
    public static string Name(string? name, string id, bool held) => held && id.Length > 0 ? $"{name}  [{id}]" : name ?? string.Empty;
}

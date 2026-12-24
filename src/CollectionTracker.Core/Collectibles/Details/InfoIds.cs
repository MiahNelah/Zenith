namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1381: what a page is in the data of the game, to tell of it without a doubt; the same in every language.</summary>
public static class InfoIds
{
    /// <summary>R-1423: that of the item of the page, else that of the page.</summary>
    /// <param name="item">The item at the top of the page, 0 for none.</param>
    public static string Of(InfoTarget page, uint item = 0)
    {
        ArgumentNullException.ThrowIfNull(page);
        return Told(item != 0 ? item : page.Id);
    }

    public static string Told(uint id) => id == 0 ? string.Empty : id.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>R-1423: where the number is, from the start of the name; null when it does not fit after it.</summary>
    public static float? After(float name, float number, float room)
    {
        const float Gap = 8f;
        var at = name <= 0f ? 0f : name + Gap;
        return at + number <= room ? at : null;
    }
}

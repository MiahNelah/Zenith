using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec R-770: the top of a page; <see cref="Item"/> is 0 for what is not an item, <see cref="Icon"/> 0 for none.</summary>
public sealed record InfoTitle(string Name, uint Icon, uint Item)
{
    /// <summary>How many a recipe makes, empty for one.</summary>
    public string Quantity { get; init; } = string.Empty;

    /// <summary>The page a click opens, null for none.</summary>
    public InfoTarget? Inside { get; init; }

    public string Text => Quantity.Length == 0 ? Name : $"{Quantity} {Name}";

    /// <summary>The title of a recipe: how many it makes, and the way to the item.</summary>
    public InfoTitle Making(int amount, Language language) => this with
    {
        Quantity = amount > 1 ? $"{QuestInfo.Number(amount, language)}x" : string.Empty,
        Inside = Item == 0 ? null : new InfoTarget(InfoKind.Item, Item),
    };

    /// <summary>The item when the page is about one, else the first row of the page; null without a name.</summary>
    public static InfoTitle? Of(LootItem? item, IReadOnlyList<QuestInfoRow> page, uint icon)
    {
        ArgumentNullException.ThrowIfNull(page);
        var name = !string.IsNullOrWhiteSpace(item?.Name) ? item.Name : page.Count > 0 && page[0].IsHeader ? page[0].Label : null;
        return string.IsNullOrWhiteSpace(name) ? null : new InfoTitle(name.Trim(), item is { Icon: > 0 } ? item.Icon : icon, item?.Id ?? 0);
    }
}

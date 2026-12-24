namespace CollectionTracker.Core.Collectibles;

/// <summary>Spec R-725: the tab that shows an item.</summary>
public static class ItemTabs
{
    /// <summary>A line of a tab and the item it stands for (0: none). The first one wins, followed tabs before the others.</summary>
    public static IReadOnlyDictionary<uint, (CollectibleKind Kind, uint Id)> Build(IEnumerable<(CollectibleKind Kind, uint Id, uint Item)> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var tabs = new Dictionary<uint, (CollectibleKind Kind, uint Id)>();
        foreach (var (kind, id, item) in lines.Where(l => l.Item != 0 && l.Kind != CollectibleKind.Craft).OrderBy(l => !Fates.HasState(l.Kind))) // stable
        {
            tabs.TryAdd(item, (kind, id));
        }

        return tabs;
    }
}

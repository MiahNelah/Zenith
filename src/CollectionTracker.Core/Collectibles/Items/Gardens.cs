using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1363: what the seeds give.</summary>
public static class Gardens
{
    public const string HarvestFacet = "harvest";

    /// <param name="garden">Seed → what it may give.</param>
    public static Facet Harvest(IEnumerable<uint> lines, IReadOnlyDictionary<uint, IReadOnlyList<uint>> garden, Func<uint, (string Name, uint Icon)?> itemOf)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(garden);
        ArgumentNullException.ThrowIfNull(itemOf);
        var given = lines.Distinct().Select(l => (Id: l, Items: (garden.GetValueOrDefault(l) ?? []).Distinct().Select(i => (Item: i, Facts: itemOf(i))).Where(i => !string.IsNullOrWhiteSpace(i.Facts?.Name)).Select(i => (i.Item, Name: i.Facts!.Value.Name.Trim(), i.Facts.Value.Icon)).ToList())).ToList();
        List<string> names = [.. given.SelectMany(g => g.Items).Select(i => i.Name).Distinct(StringComparer.Ordinal).Order(StringComparer.CurrentCultureIgnoreCase)];
        return FacetBuilder.Several(HarvestFacet, Text.OriginGathering, names, given.Select(g => (g.Id, (IReadOnlyList<int>)[.. g.Items.Select(i => names.IndexOf(i.Name)).Distinct().Order()]))) with
        {
            FilterOnly = true,
            Shown = true,
            Pictures = given.Where(g => g.Items.Count == 1).ToDictionary(g => g.Id, g => new CellPicture(g.Items[0].Icon) { Item = g.Items[0].Item }),
        };
    }
}

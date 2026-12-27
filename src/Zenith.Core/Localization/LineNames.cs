using Zenith.Core.Collectibles;

namespace Zenith.Core.Localization;

/// <summary>Spec R-1513: where the names of the lines of the tabs are in the table. Made once, then only read, from any thread.</summary>
public sealed class LineNames
{
    private readonly NameTable table;
    private readonly Dictionary<CollectibleKind, (uint[] Ids, int[] Records)> tabs = [];

    public LineNames(NameTable table, IReadOnlyDictionary<CollectibleKind, IReadOnlyList<Collectible>> lines)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(lines);
        this.table = table;
        foreach (var (kind, tab) in lines)
        {
            var records = new SortedDictionary<uint, int>();
            foreach (var line in tab)
            {
                if (table.Record(kind, line.Id, line.Name) is >= 0 and var record)
                {
                    records.TryAdd(line.Id, record);
                }
            }

            tabs[kind] = ([.. records.Keys], [.. records.Values]);
        }
    }

    /// <summary>R-1482: as <see cref="NameTable.Line"/>.</summary>
    public string? Of(CollectibleKind kind, uint id, Language language)
        => tabs.TryGetValue(kind, out var tab) && Array.BinarySearch(tab.Ids, id) is >= 0 and var at ? table.Named(tab.Records[at], language) : null;
}

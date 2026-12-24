using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1410: an EventItem row. <see cref="Quest"/>: its line in the tab of the quests, 0 for none.</summary>
public sealed record KeyItemRow(uint Id, string? Name, uint Icon, uint Quest = 0, string? QuestName = null, uint Section = 0, string? SectionName = null, int? Expansion = null);

/// <param name="Quests">The quest of each line that has one.</param>
public sealed record KeyItemCatalog(IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyDictionary<uint, uint> Quests);

/// <summary>Spec F148: what the quests lend.</summary>
public static class KeyItems
{
    public static KeyItemCatalog Build(IEnumerable<KeyItemRow> items, Language language)
    {
        ArgumentNullException.ThrowIfNull(items);
        var all = items.Where(i => i.Id != 0 && !string.IsNullOrWhiteSpace(i.Name)).OrderBy(i => i.Quest == 0).ThenBy(i => i.Quest == 0 ? 0 : i.Section).ThenBy(i => i.Id).DistinctBy(i => (i.Name!.Trim(), i.Quest)).ToList();
        SetSource SourceOf(KeyItemRow item) => item.Quest == 0
            ? new SetSource(Loc.Get(language, Text.KeyItemNoQuest), string.Empty)
            : new SetSource(string.IsNullOrWhiteSpace(item.SectionName) ? Loc.Get(language, Text.OriginQuest) : item.SectionName.Trim(), item.QuestName?.Trim() ?? string.Empty);
        return new KeyItemCatalog(
            [.. all.Select((k, i) => new RawCollectible(k.Id, k.Name!.Trim(), k.Icon, i + 1))],
            new SourceMetadata(all.ToDictionary(i => i.Id, i => (IReadOnlyList<SetSource>)[SourceOf(i)])),
            all.Where(i => i.Quest != 0 && i.Expansion is >= 0).ToDictionary(i => i.Id, i => Expansions.Patch(i.Expansion!.Value)),
            all.Where(i => i.Quest != 0).ToDictionary(i => i.Id, i => i.Quest));
    }
}

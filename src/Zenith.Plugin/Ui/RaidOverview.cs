using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Game;

namespace Zenith.Ui;

/// <summary>Spec F182: what the cards and the pages of the raid series say. Framework thread only.</summary>
internal sealed class RaidOverview(IDataManager data, GameDataCatalog catalog, SpoilerGuard spoilers, DetailCards details, QuestCards states, Func<IReadOnlyList<CollectibleTab>> tabs)
{
    private readonly Lazy<IReadOnlyList<RaidSeries>> series = new(() => RaidCards.Build(catalog.Raids.Details.Values));
    private readonly Dictionary<uint, IReadOnlyList<uint>> collectables = []; // of a duty, the items that are not worn; they never change

    public IReadOnlyList<RaidSeries> Series => series.Value;

    private CollectibleTab? Tab => tabs().FirstOrDefault(t => t.Kind == CollectibleKind.Raid);

    /// <summary>R-1720.</summary>
    public IReadOnlyList<RaidCard> Cards(RaidMode mode) => [.. Series.Select(s => Card(s, mode)).OfType<RaidCard>()];

    public RaidCard? Card(RaidSeries one, RaidMode mode)
    {
        var tab = Tab;
        return RaidCards.Card(one, TitleOf(one), tab?.Follows == true, mode, d => states.State((CollectibleKind.Raid, d.Id)), d => tab is not null && spoilers.Hides(tab, d.Id), Collected, L.Language);
    }

    /// <summary>R-1725: without what is hidden.</summary>
    public IReadOnlyList<LootItem> LootOf(RaidVersion version)
        => version.Masked ? [] : [.. RaidCards.Sorted(details.DutyLoot(ItemsOf(version.Duty))).Where(i => !spoilers.HidesItem(i.Id))];

    private IReadOnlyList<LootItem> Collected(DutyRow duty)
    {
        if (!collectables.TryGetValue(duty.Id, out var items))
        {
            var sheet = data.GetExcelSheet<Item>();
            collectables[duty.Id] = items = [.. ItemsOf(duty).Where(i => sheet.GetRowOrDefault(i) is { EquipSlotCategory.RowId: 0 })];
        }

        return details.DutyLoot(items);
    }

    private IEnumerable<uint> ItemsOf(DutyRow duty) => Loot.Of(catalog.Origins.Loot, duty).SelectMany(g => g.Items).Distinct();

    private string TitleOf(RaidSeries one)
    {
        const string Suffix = " Quests"; // in English only
        var name = one.Genre == 0 ? null : data.GetExcelSheet<JournalGenre>().GetRowOrDefault(one.Genre)?.Name.ExtractText().Trim();
        return string.IsNullOrEmpty(name) ? one.Tiers[0].Name is { Length: > 0 } tier ? tier : one.Tiers[0].Floors[0].Name
            : name.EndsWith(Suffix, StringComparison.Ordinal) ? name[..^Suffix.Length] : name;
    }
}

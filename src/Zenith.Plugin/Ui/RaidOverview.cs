using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Game;

namespace Zenith.Ui;

/// <summary>Spec F182: what the cards and the pages of the raid series say. Framework thread only.</summary>
internal sealed class RaidOverview(IDataManager data, GameDataCatalog catalog, SpoilerGuard spoilers, DetailCards details, QuestCards states, Func<IReadOnlyList<CollectibleTab>> tabs, Func<int?, string> expansion, Func<DutyRow, bool, IReadOnlyList<SideCount>> steps)
{
    private readonly Lazy<IReadOnlyList<RaidSeries>> series = new(() => 
    [
        .. RaidCards.Build(catalog.Raids.Details.Values.Concat(catalog.AllianceRaids.Details.Values)),
        .. RaidCards.BuildByType(CollectibleKind.Dungeon, catalog.Dungeons.Details.Values, L.Language), // F185
        .. RaidCards.BuildAlone(CollectibleKind.VariantDungeon, catalog.VariantDungeons.Details.Values), // F188
        .. RaidCards.BuildAlone(CollectibleKind.DeepDungeon, catalog.DeepDungeons.Details.Values),
        .. RaidCards.BuildAlone(CollectibleKind.TreasureDungeon, catalog.TreasureDungeons.Details.Values), // F232
        .. RaidCards.BuildByType(CollectibleKind.Trial, catalog.Trials.Details.Values, L.Language),
    ]);
    private readonly Dictionary<uint, IReadOnlyList<uint>> collectables = []; // of a duty, the items that are not worn; they never change

    private readonly Dictionary<uint, IReadOnlyList<uint>> outfits = []; // the same

    public IReadOnlyList<RaidSeries> Series => series.Value;

    /// <summary>R-1720, R-1740: the series of a tab.</summary>
    public IReadOnlyList<RaidCard> Cards(CollectibleKind kind, RaidMode mode, StandingFilter filter) => [.. Series.Where(s => s.Kind == kind).Select(s => Card(s, mode, filter)).OfType<RaidCard>()];

    public RaidCard? Card(RaidSeries one, RaidMode mode, StandingFilter filter)
    {
        var kind = one.Kind;
        var tab = tabs().FirstOrDefault(t => t.Kind == kind);
        return RaidCards.Only(RaidCards.Card(one, TitleOf(one), tab?.Follows == true, mode, d => states.State((kind, d.Id)), d => tab is not null && spoilers.Hides(tab, d.Id), d => Collected(d).Concat(one.Alone ? Outfits(d) : []).Where(i => !one.Alone || !spoilers.HidesItem(i.Id)), L.Language, steps), filter);
    }

    /// <summary>R-1725, R-2251: without what is hidden.</summary>
    public IReadOnlyList<LootItem> LootOf(CollectibleKind kind, RaidVersion version)
        => version.Masked ? [] : [.. RaidCards.OnCard(kind, details.Rewards(ItemsOf(version.Duty))).Where(i => !spoilers.HidesItem(i.Id))];

    /// <summary>What it gives that is not worn.</summary>
    public IReadOnlyList<LootItem> Collected(DutyRow duty)
    {
        if (!collectables.TryGetValue(duty.Id, out var items))
        {
            var sheet = data.GetExcelSheet<Item>();
            collectables[duty.Id] = items = [.. Everything(duty).Where(i => sheet.GetRowOrDefault(i) is { EquipSlotCategory.RowId: 0 })];
        }

        return details.Rewards(items);
    }

    /// <summary>R-1850: the outfits it gives whole; the pieces themselves are not counted.</summary>
    private IReadOnlyList<LootItem> Outfits(DutyRow duty)
    {
        if (!outfits.TryGetValue(duty.Id, out var sets))
        {
            outfits[duty.Id] = sets = DungeonRewards.Whole(catalog.Sets.Select(s => (s.SetId, (IReadOnlyList<uint>)[.. s.Pieces.Select(p => p.ItemId)])), Everything(duty).ToHashSet());
        }

        return details.OutfitsWorn(sets);
    }

    private IEnumerable<uint> ItemsOf(DutyRow duty) => catalog.LootOf(duty).SelectMany(g => g.Items).Distinct();

    /// <summary>R-1852: with what the sacks hold.</summary>
    public IEnumerable<uint> Everything(DutyRow duty)
        => Duties.KindOf(duty) is CollectibleKind.VariantDungeon or CollectibleKind.DeepDungeon
            ? ItemsOf(duty).SelectMany(i => (catalog.Origins.Supplement.Containers.GetValueOrDefault(i) ?? []).Prepend(i)).Distinct() : ItemsOf(duty);

    private string TitleOf(RaidSeries one)
    {
        if (one.ByType)
        {
            return expansion(one.Expansion);
        }

        if (one.Alone)
        {
            return one.Tiers[0].Floors[0].Name;
        }

        const string Suffix = " Quests"; // in English only
        var name = one.Genre == 0 ? null : data.GetExcelSheet<JournalGenre>().GetRowOrDefault(one.Genre)?.Name.ExtractText().Trim();
        return string.IsNullOrEmpty(name) ? one.Tiers[0].Name is { Length: > 0 } tier ? tier : one.Tiers[0].Floors[0].Name
            : name.EndsWith(Suffix, StringComparison.Ordinal) ? name[..^Suffix.Length] : name;
    }
}

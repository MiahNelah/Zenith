using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-1406: a current; <see cref="Quest"/>: the quest that gives it, 0 for one of the field.</summary>
public sealed record AetherCurrentSpot(uint Id, QuestPlace? Place, uint Quest = 0, string? QuestName = null);

/// <summary>R-1405: a zone, by its AetherCurrentCompFlgSet row.</summary>
public sealed record CurrentZone(uint Id, string? Name, string? Region, int? Expansion, IReadOnlyList<AetherCurrentSpot> Spots);

public sealed record CurrentCatalog(
    IReadOnlyList<RawCollectible> Rows, SourceMetadata Sources, IReadOnlyDictionary<uint, string> Patches, IReadOnlyList<Facet> Facets, IReadOnlyDictionary<uint, CurrentZone> Details);

/// <summary>Spec F147. What is unlocked is asked by AetherCurrent row.</summary>
public static class AetherCurrents
{
    public static CurrentCatalog Build(IEnumerable<CurrentZone> zones, Func<int, string>? expansionName = null)
    {
        ArgumentNullException.ThrowIfNull(zones);
        var all = zones.Where(z => z.Id != 0 && z.Spots.Count > 0 && !string.IsNullOrWhiteSpace(z.Name)).DistinctBy(z => z.Id).OrderBy(z => z.Expansion ?? int.MaxValue).ThenBy(z => z.Id).ToList();
        return new CurrentCatalog(
            [.. all.Select((z, i) => new RawCollectible(z.Id, z.Name!.Trim(), SpotMap.Current, i + 1))],
            new SourceMetadata(all.ToDictionary(z => z.Id, z => (IReadOnlyList<SetSource>)
                [new SetSource(z.Region?.Trim() ?? string.Empty, string.Empty) { Facts = new SourceFacts { Place = z.Name!.Trim(), Expansion = z.Expansion is { } expansion ? expansionName?.Invoke(expansion) : null } }])),
            all.Where(z => z.Expansion is >= 0).ToDictionary(z => z.Id, z => Expansions.Patch(z.Expansion!.Value)),
            [FacetBuilder.Region([.. all.Select(z => (z.Id, z.Region, z.Expansion))])],
            all.ToDictionary(z => z.Id));
    }

    /// <summary>R-1405: the unlocked currents, and the zones whose currents all are.</summary>
    public static IReadOnlySet<uint> Obtained(CurrentCatalog catalog, Func<uint, bool> unlocked)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var currents = catalog.Details.Values.SelectMany(z => z.Spots).Select(s => s.Id).Where(unlocked).ToHashSet();
        return catalog.Details.Values.Where(z => z.Spots.All(s => currents.Contains(s.Id))).Select(z => z.Id).Concat(currents).ToHashSet();
    }

    public static (int Owned, int Total)? Count(CurrentZone? zone, Func<uint, bool>? unlocked)
        => zone is null || unlocked is null ? null : (zone.Spots.Count(s => unlocked(s.Id)), zone.Spots.Count);

    /// <summary>R-1406: what stays at the top.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(CurrentZone zone, Func<uint, bool>? unlocked, Language language)
    {
        ArgumentNullException.ThrowIfNull(zone);
        return [Count(zone, unlocked) is { } count ? new QuestInfoRow(Loc.Get(language, Text.CurrentsUnlocked), $"{count.Owned} / {count.Total}") : new QuestInfoRow(Loc.Get(language, Text.TabCurrents), $"{zone.Spots.Count}")];
    }

    /// <summary>R-1406.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(CurrentZone zone, Func<uint, bool>? unlocked, Func<uint, QuestState?> questState, Language language)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(questState);
        return Areas.Sections(zone.Name?.Trim() ?? string.Empty,
        [
            (Loc.Get(language, Text.CurrentsField), (IReadOnlyList<QuestInfoRow>)[.. Field(zone, language).Select(f => new QuestInfoRow(f.Name, f.Spot.Place is { Map: not 0 } place ? TreasureMaps.Coordinates(place, language) : string.Empty)
            {
                Place = f.Spot.Place,
                Status = unlocked is null ? null : unlocked(f.Spot.Id) ? RowStatus.Owned : RowStatus.Missing,
                StatusText = unlocked is null ? null : Loc.Get(language, unlocked(f.Spot.Id) ? Text.Owned : Text.Missing),
            })]),
            (Loc.Get(language, Text.TabQuests), [.. zone.Spots.Where(s => s.Quest != 0).Select(s => new QuestInfoRow(string.Empty, s.QuestName?.Trim() ?? string.Empty) { Icon = SpotMap.Quest, Quest = s.Quest, State = questState(s.Quest) })]),
        ]);
    }

    /// <summary>R-1406: the map.</summary>
    public static IReadOnlyList<QuestInfoRow> Spots(CurrentZone zone, Func<uint, bool>? unlocked, Language language)
    {
        ArgumentNullException.ThrowIfNull(zone);
        uint IconOf(AetherCurrentSpot spot, uint icon) => unlocked?.Invoke(spot.Id) == true ? SpotMap.Done : icon;
        return SpotMap.Rows(
            string.Empty,
            [
                .. Field(zone, language).Select(f => new MapSpot(f.Spot.Place, f.Name, IconOf(f.Spot, SpotMap.Current))),
                .. zone.Spots.Where(s => s.Quest != 0).Select(s => new MapSpot(s.Place, s.QuestName ?? string.Empty, IconOf(s, SpotMap.Quest)) { Quest = s.Quest }),
            ],
            language);
    }

    private static IEnumerable<(string Name, AetherCurrentSpot Spot)> Field(CurrentZone zone, Language language)
        => zone.Spots.Where(s => s.Quest == 0).Select((s, i) => (Loc.Format(language, Text.CurrentName, i + 1), s));
}

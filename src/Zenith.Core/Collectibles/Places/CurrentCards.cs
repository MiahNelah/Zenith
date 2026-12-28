using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>R-1870: the currents of a zone. <see cref="Known"/>: false when they are not followed or not read.</summary>
/// <param name="Counts">Those of the field, then those of quests.</param>
/// <param name="Spots">The missing ones first.</param>
public sealed record CurrentCard(CurrentZone Zone, string Title, bool Masked, bool Known, uint Image, IReadOnlyList<SideCount> Counts, IReadOnlyList<LootItem> Spots)
{
    public (int Done, int Total) Progress => (Counts.Sum(c => c.Owned), Counts.Sum(c => c.Total));

    public bool Done => Known && Counts.All(c => c.Done);

    public int More => Math.Max(0, Spots.Count - EventCards.MostLoot);
}

/// <summary>Spec F197.</summary>
public static class CurrentCards
{
    /// <param name="unlocked">By current, null when nothing is known.</param>
    /// <param name="hides">Whether a quest is hidden.</param>
    public static CurrentCard Card(CurrentZone zone, Func<uint, bool>? unlocked, bool masked, Func<uint, bool> hides, Language language)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(hides);
        RowStatus? StateOf(AetherCurrentSpot spot) => unlocked is null ? null : unlocked(spot.Id) ? RowStatus.Owned : RowStatus.Missing;
        SideCount? Count(Text label, bool byQuest)
        {
            var some = zone.Spots.Where(s => s.Quest != 0 == byQuest).ToList();
            return some.Count == 0 || unlocked is null ? null : new SideCount(Loc.Get(language, label), some.Count(s => unlocked(s.Id)), some.Count);
        }

        LootItem Of(AetherCurrentSpot spot, string name)
        {
            var hidden = spot.Quest != 0 && hides(spot.Quest);
            var told = hidden ? Spoilers.Mask : name;
            return new LootItem(spot.Id, told, spot.Quest == 0 ? SpotMap.Current : SpotMap.Quest, false,
                StateOf(spot) is { } state ? new QuestState(state, string.Empty, new WishLink(nameof(CollectibleKind.AetherCurrent), 0, null) { Item = zone.Id }) : null)
            {
                Kind = InfoKind.AetherCurrent,
                Quest = hidden ? 0 : spot.Quest,
                Place = hidden || spot.Place is not { Map: not 0 } ? null : spot.Place,
                Hint = string.Join('\n', new[]
                {
                    told,
                    hidden || spot.Place is not { Map: not 0 } at ? null : TreasureMaps.Coordinates(at, language),
                    spot is { Quest: 0, Place.Map: not 0 } ? Loc.Get(language, Text.SpotOpenMap) : null,
                }.Where(t => !string.IsNullOrWhiteSpace(t))),
            };
        }

        return new CurrentCard(
            zone,
            masked ? Spoilers.Mask : zone.Name?.Trim() ?? string.Empty,
            masked,
            unlocked is not null,
            masked ? 0 : zone.Picture,
            [.. new[] { Count(Text.CurrentsField, false), Count(Text.TabQuests, true) }.OfType<SideCount>()],
            masked ? [] :
            [
                .. AetherCurrents.Field(zone, language).Select(f => Of(f.Spot, f.Name)).Concat(zone.Spots.Where(s => s.Quest != 0).Select(s => Of(s, s.QuestName?.Trim() ?? string.Empty)))
                    .OrderBy(s => s.State?.Status == RowStatus.Owned),
            ]);
    }

    /// <summary>R-1871: all of them when nothing is known.</summary>
    public static IReadOnlyList<CurrentCard> Filter(IReadOnlyList<CurrentCard> cards, StandingFilter filter)
    {
        ArgumentNullException.ThrowIfNull(cards);
        return filter == StandingFilter.All || cards.All(c => !c.Known) ? cards : [.. cards.Where(c => c.Done == (filter == StandingFilter.Finished))];
    }
}

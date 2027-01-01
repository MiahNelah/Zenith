using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>R-1880: the vistas of a zone. <see cref="Known"/>: false when nothing is read yet.</summary>
/// <param name="Open">R-1881: how many of the missing ones have hours that are now.</param>
/// <param name="Spots">Those to see now, the other missing ones, then the seen ones.</param>
public sealed record VistaCard(VistaZone Zone, string Title, bool Masked, bool Known, uint Image, IReadOnlyList<SideCount> Counts, int Open, IReadOnlyList<LootItem> Spots)
{
    public (int Done, int Total) Progress => (Counts.Sum(c => c.Owned), Counts.Sum(c => c.Total));

    public bool Done => Known && Counts.All(c => c.Done);

    /// <summary>R-1883: that of the seen vistas, of all; null when they give none or nothing is known.</summary>
    public SideCount? Experience { get; init; }

    public IReadOnlyList<SideCount> Bars => Experience is null ? Counts : [.. Counts, Experience];

    public int More => Math.Max(0, Spots.Count - EventCards.MostLoot);
}

/// <summary>Spec F198.</summary>
public static class VistaCards
{
    /// <param name="seen">By vista, null when nothing is known.</param>
    /// <param name="hides">Whether a vista is hidden; the whole card is when all are.</param>
    /// <param name="open">Whether the hours and the weather of a vista are now.</param>
    /// <param name="awaits">R-2490: what a vista waits for, null when it can be recorded.</param>
    public static VistaCard Card(VistaZone zone, Func<uint, bool>? seen, Func<uint, bool> hides, Func<uint, bool> open, Language language, Func<uint, string?>? awaits = null)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(hides);
        ArgumentNullException.ThrowIfNull(open);
        var masked = zone.Vistas.All(v => hides(v.Id));
        bool Now(VistaRow vista) => seen?.Invoke(vista.Id) == false && !hides(vista.Id) && awaits?.Invoke(vista.Id) is null && open(vista.Id);
        LootItem Of(VistaRow vista)
        {
            var hidden = hides(vista.Id);
            var name = hidden ? Spoilers.Mask : Names.Capitalize(vista.Name?.Trim()) ?? string.Empty;
            var hours = Vistas.TimeWindow(vista.MinTime, vista.MaxTime);
            return new LootItem(vista.Id, name, hidden ? SpotMap.Current : vista.Icon, false,
                seen is null ? null : new QuestState(seen(vista.Id) ? RowStatus.Owned : RowStatus.Missing, string.Empty, new WishLink(nameof(CollectibleKind.Vista), 0, null) { Item = vista.Id }))
            {
                Kind = InfoKind.Sources,
                Hint = hidden ? name : string.Join('\n', new[]
                {
                    name,
                    string.IsNullOrWhiteSpace(vista.Emote) ? null : $"{Loc.Get(language, Text.InfoEmote)} : {vista.Emote.Trim()}",
                    hours is null ? null : $"{Loc.Get(language, Text.ColumnHours)} : {hours}",
                    vista.Weather is null ? null : $"{Loc.Get(language, Text.FishWeather)} : {vista.Weather}", // R-2130
                    awaits?.Invoke(vista.Id) is { } awaited ? $"{Loc.Get(language, Text.ColumnCondition)} : {awaited}" : null,
                }.OfType<string>()),
            };
        }

        return new VistaCard(
            zone,
            masked ? Spoilers.Mask : zone.Name ?? string.Empty,
            masked,
            seen is not null,
            masked ? 0 : zone.Picture,
            seen is null ? [] : [new SideCount(Loc.Get(language, Text.VistaPoints), zone.Vistas.Count(v => seen(v.Id)), zone.Vistas.Count)],
            zone.Vistas.Count(Now),
            masked ? [] : [.. zone.Vistas.OrderBy(v => Now(v) ? 0 : seen?.Invoke(v.Id) == true ? 2 : 1).Select(Of)])
        {
            Experience = masked || seen is null || zone.Vistas.Sum(v => v.Experience) is not (> 0 and var total) ? null
                : new SideCount(Loc.Get(language, Text.VistaExperience), zone.Vistas.Where(v => seen(v.Id)).Sum(v => v.Experience), total),
        };
    }

    /// <summary>R-1882: all of them when nothing is known.</summary>
    public static IReadOnlyList<VistaCard> Filter(IReadOnlyList<VistaCard> cards, StandingFilter filter)
    {
        ArgumentNullException.ThrowIfNull(cards);
        return filter == StandingFilter.All || cards.All(c => !c.Known) ? cards : [.. cards.Where(c => c.Done == (filter == StandingFilter.Finished))];
    }
}

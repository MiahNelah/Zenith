using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F197: a card for each zone and its aether currents; a click opens its sheet.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class CurrentPage(NativeSources sources, PreviewLinks preview, Action toList) : StandingListPage<CurrentCard>(CollectibleKind.AetherCurrent, sources, preview, toList)
{
    protected override bool Even => true;

    protected override IReadOnlyList<CurrentCard> Read(StandingFilter filter) => CurrentCards.Filter(Sources.Currents.Cards(), filter);

    /// <summary>R-1870: the quest that gives a current, or its place on the map of the game.</summary>
    protected override void Click(LootItem current)
    {
        if (current.Quest != 0)
        {
            Preview.Chain(current.Quest);
        }
        else if (current.Place is { } place)
        {
            Sources.ShowOnMap(place);
        }
    }

    protected override LootCard Look(CurrentCard card)
    {
        var (done, total) = card.Progress;
        var zone = card.Zone;
        return new LootCard(zone.Id, card.Title, Joined(Sources.ExpansionName(zone.Expansion), card.Masked ? null : zone.Region?.Trim()), card.Counts, card.Spots, RaidLooks.Accent(zone.Expansion ?? 0, false))
        {
            Corner = Percent(done, total),
            CornerDone = card.Done,
            Done = card.Done,
            Image = card.Image,
            Icon = SpotMap.Current,
            More = card.More,
            Open = card.Masked ? null : () => Preview.Details(new InfoTarget(InfoKind.AetherCurrent, zone.Id, CollectibleKind.AetherCurrent)),
        };
    }
}

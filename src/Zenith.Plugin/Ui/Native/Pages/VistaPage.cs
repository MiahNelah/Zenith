using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Spec F198: a card for each zone of the sightseeing log; a click on a vista opens its sheet.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class VistaPage(NativeSources sources, PreviewLinks preview, Action toList) : StandingListPage<VistaCard>(CollectibleKind.Vista, sources, preview, toList)
{
    protected override bool Even => true;

    /// <summary>R-1881: the hours of the vistas are whole ones.</summary>
    protected override int Moment => EorzeaClock.Minute(DateTimeOffset.UtcNow) / 60;

    protected override IReadOnlyList<VistaCard> Read(StandingFilter filter) => VistaCards.Filter(Sources.Vistas.Cards(EorzeaClock.Minute(DateTimeOffset.UtcNow)), filter);

    protected override void Click(LootItem vista)
    {
        if (vista.Name != Spoilers.Mask)
        {
            Preview.Details(new InfoTarget(InfoKind.Sources, vista.Id, CollectibleKind.Vista));
        }
    }

    protected override LootCard Look(VistaCard card)
    {
        var (done, total) = card.Progress;
        var zone = card.Zone;
        var region = card.Masked || zone.Region == zone.Name ? null : zone.Region;
        return new LootCard(zone.Id, card.Title, Joined(Sources.ExpansionName(zone.Expansion), region), card.Bars, card.Spots, RaidLooks.Accent(zone.Expansion ?? 0, false))
        {
            Corner = Percent(done, total),
            CornerDone = card.Done,
            Done = card.Done,
            Foot = card.Open > 0 ? L.F(Text.VistaNow, card.Open) : string.Empty,
            FootColour = CardColours.Gold,
            Image = card.Image,
            More = card.More,
        };
    }
}

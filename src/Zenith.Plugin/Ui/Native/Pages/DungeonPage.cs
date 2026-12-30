using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Spec F188, F194, F232: a card for each variant, deep or treasure dungeon, as high as what it shows; a click opens its sheet.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class DungeonPage(CollectibleKind kind, NativeSources sources, PreviewLinks preview, Action toList) : StandingListPage<RaidCard>(kind, sources, preview, toList)
{
    protected override Text Unfinished => Text.DutyLeft;

    protected override Func<IReadOnlyList<MissingWish>> Wishes => () => Sources.Missing.OfDuties(Listed.SelectMany(c => c.Shown.Versions).Where(v => !v.Masked).Select(v => v.Duty));

    /// <summary>R-1892: the cards are all on the page, but for those that the filter leaves out.</summary>
    public override bool Reveal(uint id) => RaidCards.Find(Sources.Raids.Series, id) is { } found && found.Series.Kind == Kind && RaidCards.Shows(Sources.Raids.Card(found.Series, RaidMode.All, Kept), id);

    protected override IReadOnlyList<RaidCard> Read(StandingFilter filter) => Sources.Raids.Cards(Kind, RaidMode.All, filter);

    protected override LootCard Look(RaidCard card)
    {
        var duty = card.Shown.Versions[0].Duty;
        var (done, total) = card.Progress;
        var subtitle = Joined(Sources.ExpansionName(duty.Expansion), card.Level > 0 ? $"{L.T(Text.InfoLevel)} {card.Level.ToString(CultureInfo.CurrentCulture)}" : null);
        return new LootCard(duty.Id, card.Title, subtitle, card.Counts, card.Loot, RaidLooks.Accent(card.Series))
        {
            Corner = card.Known ? Percent(done, total) : string.Empty,
            CornerDone = done == total,
            Done = card.Done,
            Image = card.Shown.Image,
            Icon = duty.Icon,
            More = card.More,
            Open = card.Shown.Masked ? null : () => Preview.Details(new InfoTarget(InfoKind.Duty, duty.Id, Kind)),
        };
    }
}

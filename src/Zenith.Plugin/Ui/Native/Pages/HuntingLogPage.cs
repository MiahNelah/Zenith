using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F196: a card for each hunting log; a click opens the page to hunt for.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class HuntingLogPage(NativeSources sources, PreviewLinks preview, Action toList) : StandingListPage<LogCard>(CollectibleKind.HuntingLog, sources, preview, toList)
{
    protected override IReadOnlyList<LogCard> Read(StandingFilter filter) => LogCards.Filter(Sources.Logs.Cards(), filter);

    protected override LootCard Look(LogCard card)
    {
        const uint Companies = 100; // after the classes
        var culture = CultureInfo.CurrentCulture;
        var (done, total) = card.Progress;
        return new LootCard(card.Owner + (card.Company ? Companies : 0), card.Title, $"{L.T(Text.VoyageRank)} {card.Rank.ToString(culture)} / {card.Ranks.ToString(culture)}", card.Counts, card.Left,
            Sources.Logs.ClassOf(card) is { } job ? JobPage.Accent(job.Role) : CardColours.Soft)
        {
            Corner = Percent(done, total),
            CornerDone = card.Done,
            Foot = string.Join(", ", card.Zones),
            Done = card.Done,
            Image = Sources.Logs.PictureOf(card),
            Icon = Sources.Logs.IconOf(card),
            More = card.More,
            Open = () => Preview.Details(new InfoTarget(InfoKind.HuntingLog, card.Next, CollectibleKind.HuntingLog)),
        };
    }
}

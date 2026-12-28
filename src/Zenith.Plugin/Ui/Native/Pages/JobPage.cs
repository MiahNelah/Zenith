using System.Globalization;
using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Spec F193: a card for each class and job; a click opens its sheet.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class JobPage(NativeSources sources, PreviewLinks preview, Action toList) : StandingListPage<JobCard>(CollectibleKind.Job, sources, preview, toList)
{
    /// <summary>A colour for each role; neither the green nor the yellow of the states.</summary>
    internal static Vector4 Accent(JobRole role) => role switch
    {
        JobRole.Tank => new Vector4(0.40f, 0.60f, 0.98f, 1f),
        JobRole.Healer => new Vector4(0.44f, 0.86f, 0.90f, 1f),
        JobRole.Melee => new Vector4(0.95f, 0.45f, 0.36f, 1f),
        JobRole.Ranged => new Vector4(0.98f, 0.48f, 0.76f, 1f),
        JobRole.Caster => new Vector4(0.72f, 0.52f, 0.98f, 1f),
        JobRole.Crafter => new Vector4(0.74f, 0.78f, 0.88f, 1f),
        _ => new Vector4(0.76f, 0.62f, 0.50f, 1f),
    };

    protected override Func<IReadOnlyList<MissingWish>> Wishes => () => Sources.Missing.OfOutfits([.. Listed.Where(c => !c.Masked).SelectMany(c => c.Outfits).Select(o => o.Id).Distinct()]);

    protected override IReadOnlyList<JobCard> Read(StandingFilter filter) => JobCards.Filter(Sources.Jobs.Cards(), filter);

    protected override LootCard Look(JobCard card)
    {
        var culture = CultureInfo.CurrentCulture;
        var type = L.T(Jobs.Label(card.Row.Role));
        return new LootCard(card.Row.Id, card.Title, card.Row.Limited ? $"{type} ({L.T(Text.JobLimited)})" : type, card.Counts, card.Outfits, Accent(card.Row.Role))
        {
            Corner = $"{card.Level?.ToString(culture) ?? "?"} / {card.Row.Cap.ToString(culture)}",
            CornerDone = card.AtCap,
            Foot = card is { Level: 0, Masked: false, Row.Unlock: { } quest } && !Sources.Spoilers.HidesQuest(quest.Id) ? $"{L.T(Text.AreaUnlock)} : {quest.Name}" : string.Empty,
            Done = card.Done,
            Image = card.Image,
            Icon = card.Masked ? 0 : card.Row.Icon,
            More = card.More,
            Open = card.Masked ? null : () => Preview.Details(new InfoTarget(InfoKind.Job, card.Row.Id, CollectibleKind.Job)),
        };
    }
}

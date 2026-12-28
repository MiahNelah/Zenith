using System.Globalization;
using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;

namespace Zenith.Ui.Native;

/// <summary>Spec F193: a card for each class and job; a click opens its sheet.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal sealed class JobPage(NativeSources sources, PreviewLinks preview, Action toList) : CardPage
{
    private const int Shown = 3; // of the highest cards, in the window
    private const float FiltersWidth = 360f;

    private TabBarNode? filters;
    private TextNode? note;
    private LootListNode? cards;
    private IReadOnlyList<uint> onPage = []; // R-1790: the outfits
    private (int Version, StandingFilter Filter, BarLook Bars)? shown;
    private bool choosing; // the bar tells its own choice as a click

    private StandingFilter Filter
    {
        get => sources.Ui.Config.StandingFilters.GetValueOrDefault(CollectibleKind.Job);
        set
        {
            if (!choosing && Filter != value)
            {
                sources.Ui.Config.StandingFilters[CollectibleKind.Job] = value;
                sources.Ui.Save();
            }
        }
    }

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

    protected override void Build(ResNode root, Vector2 size)
    {
        Button(root, CircleButtonIcon.Document, Text.ViewList, toList);
        WishMenu.Button(root, new Vector2(Bar + Gap, 0f), Bar, sources, () => sources.Missing.OfOutfits(onPage)); // F189
        filters = new TabBarNode { Position = new Vector2(2f * (Bar + Gap), 0f), Size = new Vector2(FiltersWidth, Bar) };
        filters.AttachNode(root);
        choosing = true;
        foreach (var filter in Enum.GetValues<StandingFilter>())
        {
            filters.AddTab(LabelOf(filter), () => Filter = filter);
        }

        filters.SelectTab(LabelOf(Filter));
        choosing = false;
        var x = (2f * Bar) + FiltersWidth + (4f * Gap);
        note = AddText(root, new Vector2(x, 0f), new Vector2(size.X - x, Bar));
        var top = Bar + Gap;
        var room = size.Y - top;
        cards = new LootListNode(one => preview.Details(one.Page), Gap)
        {
            Highest = MathF.Floor((room - (Shown * Gap)) / Shown) - 1f,
            Position = new Vector2(0f, top),
            Size = new Vector2(size.X, room),
        };
        cards.AttachNode(root);
    }

    protected override void ReleaseNodes()
    {
        (filters, note, cards) = (null, null, null);
        shown = null;
    }

    protected override void OnHidden()
    {
        cards?.Restart();
        base.OnHidden();
    }

    public override void Home()
    {
    }

    /// <summary>The list shows the line.</summary>
    public override bool Reveal(uint id) => false;

    public override void Refresh()
    {
        if (cards is null)
        {
            return;
        }

        var now = (sources.UnlockVersion(), Filter, NativeBars.Current);
        if (shown != now)
        {
            var filtered = shown is { } last && last.Filter != now.Filter;
            shown = now;
            var some = JobCards.Filter(sources.Jobs.Cards(), Filter);
            onPage = [.. some.Where(c => !c.Masked).SelectMany(c => c.Outfits).Select(o => o.Id).Distinct()];
            note!.String = some.Count == 0 ? L.F(Text.StandingNone, LabelOf(Filter)) : string.Empty;
            cards.Show([.. some.Select(Look)], filtered);
        }

        cards.Tick(Elapsed());
    }

    private LootCard Look(JobCard card)
    {
        var culture = CultureInfo.CurrentCulture;
        var type = L.T(Jobs.Label(card.Row.Role));
        return new LootCard(card.Row.Id, card.Title, card.Row.Limited ? $"{type} ({L.T(Text.JobLimited)})" : type, card.Counts, card.Outfits, Accent(card.Row.Role))
        {
            Corner = $"{card.Level?.ToString(culture) ?? "?"} / {card.Row.Cap.ToString(culture)}",
            CornerDone = card.AtCap,
            Foot = card is { Level: 0, Masked: false, Row.Unlock: { } quest } && !sources.Spoilers.HidesQuest(quest.Id) ? $"{L.T(Text.AreaUnlock)} : {quest.Name}" : string.Empty,
            Done = card.Done,
            Image = card.Image,
            Icon = card.Masked ? 0 : card.Row.Icon,
            More = card.More,
            Open = card.Masked ? null : () => preview.Details(new InfoTarget(InfoKind.Job, card.Row.Id, CollectibleKind.Job)),
        };
    }

    private static string LabelOf(StandingFilter filter) => L.T(filter switch { StandingFilter.Unfinished => Text.StandingUnfinished, StandingFilter.Finished => Text.DutyFinished, _ => Text.FacetAll });
}

using System.Globalization;
using System.Numerics;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>A tab made of one list of cards under a filter: a page only says what its cards are.</summary>
/// <param name="toList">Shows the usual list instead.</param>
internal abstract class CardListPage<TCard, TFilter>(NativeSources sources, PreviewLinks preview, Action toList) : CardPage
    where TFilter : struct, Enum
{
    private const int Shown = 3; // of the highest cards, in the window

    private TabBarNode? filters;
    private TextNode? note;
    private LootListNode? cards;
    private (int Version, int Moment, TFilter Filter, BarLook Bars)? shown;
    private bool choosing; // the bar tells its own choice as a click

    protected NativeSources Sources => sources;

    protected PreviewLinks Preview => preview;

    /// <summary>The cards on the page.</summary>
    protected IReadOnlyList<TCard> Listed { get; private set; } = [];

    /// <summary>The filter, as the settings keep it.</summary>
    protected abstract TFilter Kept { get; set; }

    protected virtual float FiltersWidth => 360f;

    /// <summary>R-1872: cards of one height.</summary>
    protected virtual bool Even => false;

    /// <summary>What the cards depend on besides the character: they are read again when it changes.</summary>
    protected virtual int Moment => 0;

    /// <summary>R-1790: what the page can add to the wishes, asked at the click; null for no button.</summary>
    protected virtual Func<IReadOnlyList<MissingWish>>? Wishes => null;

    protected abstract string LabelOf(TFilter filter);

    protected abstract IReadOnlyList<TCard> Read(TFilter filter);

    protected abstract LootCard Look(TCard card);

    /// <summary>A click on an icon of a card.</summary>
    protected virtual void Click(LootItem item) => preview.Details(item.Page);

    protected static string Percent(int done, int total) => total > 0 ? $"{(done * 100 / total).ToString(CultureInfo.CurrentCulture)} %" : string.Empty;

    protected static string Joined(params string?[] parts) => string.Join("  ·  ", parts.Where(p => !string.IsNullOrEmpty(p)));

    protected override void Build(ResNode root, Vector2 size)
    {
        Button(root, CircleButtonIcon.Document, Text.ViewList, toList);
        var x = Bar + Gap;
        if (Wishes is { } wishes)
        {
            WishMenu.Button(root, new Vector2(x, 0f), Bar, sources, wishes); // F189
            x += Bar + Gap;
        }

        filters = new TabBarNode { Position = new Vector2(x, 0f), Size = new Vector2(FiltersWidth, Bar) };
        filters.AttachNode(root);
        choosing = true;
        foreach (var filter in Enum.GetValues<TFilter>())
        {
            filters.AddTab(LabelOf(filter), () => Choose(filter));
        }

        filters.SelectTab(LabelOf(Kept));
        choosing = false;
        x += FiltersWidth + (2f * Gap);
        note = AddText(root, new Vector2(x, 0f), new Vector2(size.X - x, Bar));
        var top = Bar + Gap;
        var room = size.Y - top;
        cards = new LootListNode(Click, Gap)
        {
            Even = Even,
            Highest = MathF.Floor((room - (Shown * Gap)) / Shown) - 1f,
            Position = new Vector2(0f, top),
            Size = new Vector2(size.X, room),
        };
        cards.AttachNode(root);
    }

    private void Choose(TFilter filter)
    {
        if (!choosing && !EqualityComparer<TFilter>.Default.Equals(Kept, filter))
        {
            Kept = filter;
            sources.Ui.Save();
        }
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

    /// <summary>The cards are all on the page.</summary>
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

        var filter = Kept;
        var now = (sources.UnlockVersion(), Moment, filter, NativeBars.Current);
        if (!now.Equals(shown))
        {
            var filtered = shown is { } last && !EqualityComparer<TFilter>.Default.Equals(last.Filter, filter);
            shown = now;
            Listed = Read(filter);
            note!.String = Listed.Count == 0 ? L.F(Text.StandingNone, LabelOf(filter)) : string.Empty;
            cards.Show([.. Listed.Select(Look)], filtered);
        }

        cards.Tick(Elapsed());
    }
}

/// <summary>The same with the usual filter: all, those in progress, those done.</summary>
internal abstract class StandingListPage<TCard>(CollectibleKind kind, NativeSources sources, PreviewLinks preview, Action toList) : CardListPage<TCard, StandingFilter>(sources, preview, toList)
{
    protected CollectibleKind Kind => kind;

    /// <summary>What the filter calls the cards that are not done.</summary>
    protected virtual Text Unfinished => Text.StandingUnfinished;

    protected sealed override StandingFilter Kept
    {
        get => Sources.Ui.Config.StandingFilters.GetValueOrDefault(kind);
        set => Sources.Ui.Config.StandingFilters[kind] = value;
    }

    protected sealed override string LabelOf(StandingFilter filter) => L.T(filter switch { StandingFilter.Unfinished => Unfinished, StandingFilter.Finished => Text.DutyFinished, _ => Text.FacetAll });
}

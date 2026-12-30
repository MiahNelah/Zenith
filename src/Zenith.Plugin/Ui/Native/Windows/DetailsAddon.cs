using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace Zenith.Ui.Native;

/// <summary>
/// Spec R-680, R-693, F75: the loot of a duty or of a FATE, the contents of a coffer, the origins of an item, a recipe;
/// each page leads to others. A page has its icon and its name (R-770), rows that stay (R-774), category buttons, then the rows of the category.
/// </summary>
internal sealed unsafe class DetailsAddon(NativeSources client, SheetLanguage<NativeSources> language, Action<WishLink> open, Action<uint> quest, Action<InfoTarget> go, Navigation navigation) : NativeAddon
{
    private const float Bar = 28f;
    private const float Gap = 8f;
    private const float IconSize = 48f;

    private BackButton? back; // R-1141
    private LanguageBar? letters; // R-1445
    private int shownLanguage;

    /// <summary>F154: in the language chosen for the sheets.</summary>
    private NativeSources sources => language.Current;

    /// <summary>R-1446: the window is closed.</summary>
    public Action? Closed { get; init; }

    private IconNode? framed; // R-770: an item, as in its tooltip
    private IconImageNode? plain; // anything else
    private TextNode? name;
    private IdNode? id; // R-1423
    private ItemZoneNode? zone;
    private readonly RollSample sample = RollPlayer.Make(); // F152
    private CircleButtonNode? play; // R-1435
    private WishStarNode? star; // R-1760
    private (InfoTarget Page, int Wishes, int Version)? starred; // what it was made from
    private uint heard; // the roll its icon tells of
    private MenuTarget? menu;
    private TabBarNode? bar; // R-740, R-751
    private IReadOnlyList<InfoButton> inBar = [];
    private readonly Dictionary<InfoTarget, int> parts = []; // R-751: until another line is opened
    private bool selecting; // a bar follows the choice, it does not make it
    private InfoPage itemPage = InfoPage.Sources; // R-726, not saved
    private int outfitPart; // R-1462, not saved
    private InsetNode? inset; // R-1324
    private InsetNode? wayInset; // R-1343
    private PictureNode? picture; // R-1325
    private InfoListNode? head; // R-774
    private InfoListNode? places; // R-802
    private InfoListNode? under; // R-1673: what stays, but below the description
    private InfoListNode? list;
    private SpotMapNode? map; // R-1191
    private TextInputNode? searchInput; // R-1171
    private string search = string.Empty; // of the page shown
    private InfoTarget? target;
    private float width = InfoWidths.Whole; // R-1335
    private InfoTitle? titled;
    private bool numbered; // R-1381

    /// <summary>R-1335: the window has another width.</summary>
    public Action? Resized { get; init; }

    public (Vector2 Position, Vector2 Size)? Frame => IsOpen ? (RootNode.ScreenPosition, Size * RootNode.Scale) : null;

    private (InfoTarget Target, InfoTarget Page, int Version, int Stock, string Search)? shown;

    /// <summary>Where to put the window at its next update (screen position), once.</summary>
    public Vector2? Dock { get; set; }

    private static bool HasPreview(InfoTarget page) => page.Kind == InfoKind.Sources && PreviewLinks.Has(page.Tab);

    /// <summary>R-1359.</summary>
    private static bool HasPortrait(InfoTarget page) => page is { Kind: InfoKind.Sources, Tab: CollectibleKind.Hairstyle };

    /// <summary>R-1328: its page has the image that the preview would show.</summary>
    public bool Pictured => target is { } page && HasPreview(page);

    /// <summary>R-1328: this image, 0 for none.</summary>
    public uint Picture => target is not { } page || !HasPreview(page) ? 0
        : page.Tab == CollectibleKind.TripleTriadCard ? PreviewAddon.FirstCard + page.Id : sources.Title(page)?.Icon ?? 0;

    /// <param name="again">Opened from a list: the chosen categories start again.</param>
    public void Show(InfoTarget page, bool again)
    {
        if (again)
        {
            parts.Clear();
        }

        target = sources.PageOf(page); // shown at the next update, not inside the event
        if (!IsOpen)
        {
            width = WidthOf(target);
            Size = Size with { X = width };
        }
    }

    private float WidthOf(InfoTarget page) => page.Kind is InfoKind.Sources ? InfoWidths.Of(sources.ButtonsOf(page).Count > 0, sources.Details(page)) : InfoWidths.Whole;

    /// <summary>R-1335.</summary>
    /// <returns>Whether the title must be laid out again.</returns>
    private bool Resize(InfoTarget page)
    {
        if (WidthOf(page) is var wanted && wanted == width)
        {
            return false;
        }

        width = wanted;
        SetWindowSize(Size with { X = width });
        back?.Place(width);
        letters?.Place(width);
        foreach (var node in new[] { head, places, under, list })
        {
            node!.Size = node.Size with { X = ContentSize.X }; // before they measure their lines
        }

        Resized?.Invoke();
        return true;
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        back = BackButton.In(this, WindowNode, Size.X, navigation);
        letters = LanguageBar.In(this, WindowNode, Size.X, language);

        framed = new IconNode { Position = ContentStartPosition, Size = new Vector2(IconSize, IconSize), IsVisible = false };
        framed.AttachNode(this);
        plain = new IconImageNode { Position = ContentStartPosition, Size = new Vector2(IconSize, IconSize), FitTexture = true, IsVisible = false };
        plain.AttachNode(this);
        name = new TextNode
        {
            Position = ContentStartPosition,
            Size = new Vector2(ContentSize.X, IconSize),
            AlignmentType = AlignmentType.Left, // centred in height
            FontSize = 16,
            TextFlags = TextFlags.WordWrap | TextFlags.MultiLine,
            TextColor = Inks.White,
        };
        name.AttachNode(this);
        id = new IdNode();
        id.AttachNode(this);
        zone = new ItemZoneNode { Position = ContentStartPosition, Size = new Vector2(ContentSize.X, IconSize), Target = () => menu, IsVisible = false }; // R-330
        zone.AttachNode(this);
        play = new CircleButtonNode { Size = new Vector2(Bar, Bar), Icon = CircleButtonIcon.Volume, TextTooltip = L.T(Text.RollPlay), IsVisible = false, Position = QuestInfoRowNode.Away, OnClick = () => sample.Switch(Roll) };
        play.AttachNode(this);
        heard = 0;
        star = new WishStarNode { Size = new Vector2(Bar, Bar), FontSize = 22, IsVisible = false, Position = QuestInfoRowNode.Away, OnToggle = _ =>
        {
            if (target is { } page)
            {
                SheetWish.Toggle(client, page);
            }
        } };
        star.AttachNode(this);
        starred = null;
        bar = new TabBarNode { Position = ContentStartPosition, Size = new Vector2(ContentSize.X, Bar), IsVisible = false };
        bar.AttachNode(this);
        inBar = [];
        search = string.Empty;
        searchInput = new TextInputNode { Position = ContentStartPosition, Size = new Vector2(ContentSize.X, Bar), PlaceholderString = L.T(Text.Search), OnInputReceived = text => search = text.ExtractText(), IsVisible = false };
        searchInput.AttachNode(this);
        inset = new InsetNode { IsVisible = false };
        inset.AttachNode(this);
        wayInset = new InsetNode { IsVisible = false };
        wayInset.AttachNode(this);
        picture = new PictureNode { Position = QuestInfoRowNode.Away, IsVisible = false };
        picture.AttachNode(this);
        head = List();
        head.IsVisible = false;
        places = List();
        places.IsVisible = false;
        under = List();
        under.IsVisible = false;
        list = List();
        map = new SpotMapNode(client, () => RootNode.Scale.X, Follow) { Position = ContentStartPosition, Size = ContentSize, IsVisible = false };
        map.AttachNode(this);
        shown = null;
        Refresh();
    }

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        if (Dock is { } dock)
        {
            Dock = null;
            SetWindowPosition(dock);
        }

        Refresh();
    }

    /// <summary>R-1436, R-1446: at once, the window is only destroyed later.</summary>
    protected override void OnHide(AtkUnitBase* addon)
    {
        base.OnHide(addon);
        sample.Stop();
        Closed?.Invoke();
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        SheetHover.Forget();
        base.OnFinalize(addon);
        sample.Stop(); // closed without being hidden first
        play = null;
        star = null;
        starred = null;
        back = null;
        letters = null;
        framed = null;
        plain = null;
        name = null;
        id = null;
        zone = null;
        menu = null;
        bar = null;
        inBar = [];
        inset = null;
        wayInset = null;
        picture = null;
        head = null;
        places = null;
        under = null;
        list = null;
        map = null;
        searchInput = null;
        shown = null;
        Closed?.Invoke();
    }

    private int ChosenOf(InfoTarget page) => page.Kind is InfoKind.Item or InfoKind.Fish ? (int)itemPage : page.Kind == InfoKind.Outfit ? outfitPart : parts.GetValueOrDefault(page);

    /// <summary>Shown at the next update, not inside the event.</summary>
    private void Choose(int key)
    {
        if (selecting || target is not { } page)
        {
            return;
        }

        if (page.Kind is InfoKind.Item or InfoKind.Fish)
        {
            itemPage = (InfoPage)key;
        }
        else if (page.Kind == InfoKind.Outfit)
        {
            outfitPart = key;
        }
        else
        {
            parts[page] = key;
        }
    }

    /// <summary>R-744, R-773: these buttons, the empty ones greyed, with the one that is on.</summary>
    private void ShowBar(TabBarNode shownBar, IReadOnlyList<InfoButton> all, InfoButton? on)
    {
        shownBar.IsVisible = all.Count > 0;
        if (all.Count == 0)
        {
            return;
        }

        selecting = true;
        try
        {
            if (!all.Select(b => (b.Key, b.Label, b.Enabled)).SequenceEqual(inBar.Select(b => (b.Key, b.Label, b.Enabled))))
            {
                shownBar.Clear();
                foreach (var button in all)
                {
                    var key = button.Key;
                    shownBar.AddTab(button.Label, () => Choose(key), button.Tooltip is { } tip ? (Lumina.Text.ReadOnly.ReadOnlySeString?)tip : null);
                    if (!button.Enabled)
                    {
                        shownBar.DisableTab(button.Label);
                    }
                }

                inBar = all;
            }

            if (on is not null)
            {
                shownBar.SelectTab(on.Label);
            }
        }
        finally
        {
            selecting = false;
        }
    }

    private InfoListNode List()
    {
        var node = new InfoListNode(new QuestInfoActions(open, client.ShowOnMap, quest) { Inside = Go, Wish = (row, _) => client.Ui.ToggleWish(Sections.OutfitPiece, row.ItemId, false) }) { Position = ContentStartPosition, Size = ContentSize };
        node.AttachNode(this);
        return node;
    }

    /// <summary>R-2370: as the line of the spot does.</summary>
    private void Follow(SpotPage page)
    {
        if (page.Quest != 0)
        {
            quest(page.Quest);
        }
        else if (page.Inside is { } to)
        {
            Go(to);
        }
    }

    private void Go(InfoTarget to)
    {
        if (to.Kind == InfoKind.Event && target is { Kind: InfoKind.Event } asked && asked.Id == to.Id)
        {
            parts[asked] = to.Part ?? 0; // R-1370: another run of the same page
            return;
        }

        if (sources.PageOf(to) is var page && page != target)
        {
            go(page);
        }
    }

    /// <summary>R-1381.</summary>
    private void NameIt()
    {
        numbered = sources.ShowsIds();
        name?.String = titled?.Text ?? string.Empty;
        id?.Show(name, target is { } page ? InfoIds.Of(page, titled?.Item ?? 0) : string.Empty, numbered);
    }

    /// <summary>R-1435: the roll of the page, 0 for none.</summary>
    private uint Roll => target is { } page ? sources.RollOf(page) : 0;

    /// <summary>R-770: a large icon, the name at its right.</summary>
    private void ShowTitle(InfoTitle? title)
    {
        if (framed is null || plain is null || name is null || zone is null)
        {
            return;
        }

        var (icon, item) = (title?.Icon ?? 0, title?.Item ?? 0);
        framed.IsVisible = icon != 0 && item != 0;
        plain.IsVisible = icon != 0 && item == 0;
        if (framed.IsVisible)
        {
            framed.IconId = icon;
        }
        else if (plain.IsVisible)
        {
            plain.IconId = icon;
            NativeLists.Shape(plain, icon); // R-1332
        }

        var x = icon == 0 ? 0f : IconSize + Gap + 4f;
        name.Position = ContentStartPosition + new Vector2(x, 0f);
        var rolls = Roll != 0;
        var wishable = star is { IsVisible: true };
        star!.Position = wishable ? ContentStartPosition + new Vector2(ContentSize.X - Bar - 4f, (IconSize - Bar) / 2f) : QuestInfoRowNode.Away;
        name.Size = new Vector2(ContentSize.X - x - (rolls ? Bar + 4f : 0f) - (wishable ? Bar + 4f : 0f), IconSize);
        play!.IsVisible = rolls;
        play.Position = rolls ? ContentStartPosition + new Vector2(ContentSize.X - ((Bar + 4f) * (wishable ? 2 : 1)), (IconSize - Bar) / 2f) : QuestInfoRowNode.Away;

        titled = title;
        NameIt();
        menu = item == 0 ? null : new MenuTarget(item, title!.Name);
        zone.IsVisible = item != 0;
        zone.Size = new Vector2(x + name.Size.X, IconSize); // not over the button
        zone.SetTooltip(item, string.Empty);
        zone.Click = title?.Inside is { } inside ? () => Go(inside) : null; // the item of a recipe
    }

    /// <summary>R-774, R-802: the rows that stay, the list of places, the buttons, then the category.</summary>
    /// <param name="before">R-1376: the height of the lines of the page that are above the picture, 0 when it is above them.</param>
    /// <param name="later">R-1673: the height of the rows that stay below the description, 0 for none.</param>
    private void Arrange(InfoListNode top, InfoListNode scrolled, TabBarNode shownBar, InfoListNode rest, QuestInfoRow? told, QuestInfoRow? phrase, bool pictured, float before, float rows, float later, InfoPlan moving, bool buttons, bool below, bool searched)
    {
        static void Place(NodeBase node, Vector2 position, Vector2 size)
        {
            if (node.Position != position)
            {
                node.Position = position;
            }

            if (node.Size != size)
            {
                node.Size = size; // the list makes its lines again
            }
        }

        var y = IconSize + Gap; // R-770
        float Deep(InsetNode? node, QuestInfoRow? text, InfoKind page) => node?.Show(text?.Label ?? string.Empty, text?.Value, ContentSize.X, InfoHeights.TextLines(page)) is > 0f and var height ? height + Gap : 0f;
        var (first, second) = (Deep(inset, told, target?.Kind ?? InfoKind.Item), Deep(wayInset, phrase, InfoKind.Sources)); // R-1324, R-1343
        var deep = first + second;
        var extent = picture?.Extent ?? PictureNode.ImageSize;
        var share = pictured ? Math.Clamp((ContentSize.Y - y - deep - rows - later - before - (3 * Gap)) / extent.Y, 0.4f, 1f) : 0f; // R-1325: smaller under a long text
        var image = pictured ? (extent.Y * share) + Gap : 0f;
        var shares = InfoPages.Shares(ContentSize.Y - y - deep - image - (buttons ? Bar + Gap : 0f) - (searched ? Bar + Gap : 0f) - (later > 0f ? 2 * Gap : Gap), rows + later, moving.Total, below);
        var early = later > 0f ? Math.Min(rows, shares.Fixed) : shares.Fixed;
        void Stay(InfoListNode? node, float high)
        {
            node?.IsVisible = high > 0f;
            if (node is not null && high > 0f)
            {
                Place(node, ContentStartPosition + new Vector2(0f, y), new Vector2(ContentSize.X, high));
                y += high;
            }
            else
            {
                node?.Position = QuestInfoRowNode.Away; // R-870, R-1761: else it could be over the lines of another list
            }
        }

        var whole = shares.Scrolled > 0f ? MathF.Floor(shares.Scrolled / moving.Heights[^1]) * moving.Heights[^1] : 0f; // R-832
        Stay(top, early);
        if (later <= 0f)
        {
            Stay(scrolled, whole);
        }

        if (early + (later <= 0f ? shares.Scrolled : 0f) > 0f)
        {
            y += Gap;
        }

        foreach (var (node, high) in new[] { (inset, first), (wayInset, second) })
        {
            if (node is not null && high > 0f)
            {
                node.Position = ContentStartPosition + new Vector2(0f, y);
                y += high;
            }
        }

        Stay(under, shares.Fixed - early); // R-1673
        if (later > 0f)
        {
            Stay(scrolled, whole);
            y += Gap;
        }

        if (before > 0f)
        {
            var high = Math.Max(InfoHeights.Row, Math.Min(before, ContentSize.Y - y - image - Gap));
            Place(rest, ContentStartPosition + new Vector2(0f, y), new Vector2(ContentSize.X, high));
            y += high + Gap;
        }

        if (picture is not null)
        {
            picture.IsVisible = pictured;
            picture.Position = pictured ? ContentStartPosition + new Vector2(MathF.Max(0f, (ContentSize.X - (extent.X * share)) / 2f), y) : QuestInfoRowNode.Away;
            picture.Scale = pictured ? new Vector2(share, share) : Vector2.One;
            y += image;
        }

        if (buttons)
        {
            Place(shownBar, ContentStartPosition + new Vector2(0f, y), new Vector2(ContentSize.X, Bar));
            y += Bar + Gap;
        }

        if (searchInput is not null)
        {
            searchInput.IsVisible = searched;
            if (searched)
            {
                Place(searchInput, ContentStartPosition + new Vector2(0f, y), new Vector2(ContentSize.X, Bar));
                y += Bar + Gap;
            }
        }

        if (before <= 0f)
        {
            Place(rest, ContentStartPosition + new Vector2(0f, y), ContentSize - new Vector2(0f, y));
        }
    }

    /// <summary>R-1191: the map takes the place of the list.</summary>
    private void ShowMap(InfoTarget page, InfoListNode rest, bool another)
    {
        if (map is null)
        {
            return;
        }

        map.IsVisible = page.Kind == InfoKind.Spots;
        map.Position = map.IsVisible ? rest.Position : QuestInfoRowNode.Away;
        if (map.IsVisible)
        {
            map.Size = rest.Size;
            map.Show(TreasureMaps.Zones(sources.Details(page)), another);
        }
    }

    /// <summary>R-1760: whether the page can be wished; the room of the name follows.</summary>
    private void ShowStar(InfoTarget page)
    {
        var now = (page, client.Ui.WishlistVersion, client.UnlockVersion());
        if (star is null || starred == now)
        {
            return;
        }

        starred = now;
        var wish = SheetWish.StateOf(client, page);
        var before = star.IsVisible;
        star.IsVisible = wish != WishState.None;
        star.SetValueSilent(wish == WishState.On);
        star.TextTooltip = wish == WishState.None ? string.Empty : L.T(wish == WishState.On ? Text.RemoveFromWishlist : Text.AddToWishlist);
        if (before != star.IsVisible)
        {
            ShowTitle(sources.Title(page));
        }
    }

    /// <summary>Only when the page or what the character has changed.</summary>
    private void Refresh()
    {
        if (head is null || places is null || list is null || bar is null || back is null || target is not { } asked)
        {
            return;
        }

        language.Update(); // R-1447
        back.Refresh();
        letters?.Refresh();
        if (shownLanguage != language.Version)
        {
            shownLanguage = language.Version;
            shown = null; // R-1445: the same page, told again
        }

        sample.Show(Roll); // R-1436
        ShowStar(asked);
        if (play is not null && heard != sample.Playing) // R-1435
        {
            heard = sample.Playing;
            play.Icon = heard != 0 ? CircleButtonIcon.Mute : CircleButtonIcon.Volume;
            play.TextTooltip = L.T(heard != 0 ? Text.RollStop : Text.RollPlay);
        }

        var buttons = sources.ButtonsOf(asked);
        var usable = buttons.Where(b => b.Enabled).ToList();
        var key = InfoPages.On([.. usable.Select(b => b.Key)], ChosenOf(asked));
        var on = usable.Find(b => b.Key == key);
        var page = asked.Kind == InfoKind.Event && parts.TryGetValue(asked, out var run) ? asked with { Part = run } /* R-1370 */ : on?.Shown ?? asked; // the history keeps the item
        if (shown is { } former && former.Page != page && search.Length > 0)
        {
            search = string.Empty;
            searchInput?.SetValueSilent(string.Empty);
        }

        var searched = page is { Kind: InfoKind.Merchant, Part: (int)MerchantPage.Goods or (int)MerchantPage.Quests or (int)MerchantPage.Prizes } or { Kind: InfoKind.Area } && on is not null || on?.Searched == true; // R-1171, R-1294
        var now = (asked, page, sources.UnlockVersion(), page.Kind == InfoKind.Recipe ? sources.StockVersion()
            : asked.Kind == InfoKind.Outfit ? HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(sources.Outfits.View), sources.Ui.WishlistVersion) : HashCode.Combine(sources.HoursOf(page), sources.HoursOf(asked), sources.Ui.NamesFor(search).Version, asked.Kind is InfoKind.Standing or InfoKind.Merchant || page.Kind is InfoKind.Standing or InfoKind.Merchant ? sources.StockVersion() : 0 /* R-1600, R-1601 */), search); // R-711, R-1137
        if (shown == now)
        {
            if (numbered != sources.ShowsIds())
            {
                NameIt();
            }

            head.Tick();
            inset?.Tick();
            wayInset?.Tick();
            places.Tick();
            under?.Tick();
            list.Tick();
            map?.Tick();
            return;
        }

        var (anotherTarget, anotherPage) = (shown?.Target != asked, shown?.Page != page || shown?.Search != search);
        shown = now;
        if (Resize(asked) || anotherTarget)
        {
            ShowTitle(sources.Title(asked));
        }

        var whole = sources.Details(page);
        var own = whole.Count > 1 && whole[1].Wraps; // R-1324
        var told = own ? whole[1] : sources.TextOf(asked); // R-1339
        told = told?.Label == L.T(Text.SheetDescription) && sources.HidesDescriptions() ? null : told; // R-1344
        var (phrase, rows) = ToldRows.Apart([.. whole.Skip(own ? 2 : 1)]); // R-770: the name is at the top; R-1343
        rows = InfoPages.Leads(asked.Kind) ? InfoPages.Lead(rows).Others : rows; // R-1672: already above
        var portrait = HasPortrait(page) ? sources.Title(asked)?.Icon ?? 0 : 0; // R-1359
        var layers = sources.LayersOf(page); // R-1622
        var pictured = HasPreview(page) || portrait != 0 || layers.Count > 0;
        if (layers.Count > 0)
        {
            picture?.Show(layers[0], null, over: [.. layers.Skip(1)], wide: page.Kind == InfoKind.Route);
        }
        else if (pictured)
        {
            picture?.Show(portrait != 0 ? portrait : Picture, portrait != 0 ? null : sources.CardOf(Picture), portrait != 0);
        }

        var stays = head.Fit(sources.Fixed(asked.Kind == InfoKind.Event ? page : asked)); // R-871, R-1370
        var below = buttons.Count == 0 ? rows.Count > 0 || !pictured : on is not null;
        var moving = stays.Where(r => r.Scrolls).ToList();
        var (still, after) = asked.Kind == InfoKind.Fish && told is not null ? InfoPages.Lead([.. stays.Where(r => !r.Scrolls)]) : ([.. stays.Where(r => !r.Scrolls)], []); // R-1673
        Arrange(head, places, bar, list, told, phrase, pictured, portrait == 0 || rows.Count == 0 ? 0f : InfoHeights.Plan(list.Fit(rows)).Total /* R-1376 */, InfoHeights.Plan(still).Total, InfoHeights.Plan(after).Total, InfoHeights.Plan(moving), buttons.Count > 0, below, searched);
        ShowBar(bar, buttons, on);
        head.Show(still, anotherTarget, true);
        places.Show(moving, anotherTarget, true);
        under?.Show(after, anotherTarget, true);
        ShowMap(page, list, anotherPage);
        if (page.Kind != InfoKind.Spots && stays.Count == 0 && told is null && phrase is null && !pictured && ((on is null && buttons.Count > 0) || rows.Count == 0))
        {
            list.Show([new QuestInfoRow(string.Empty, L.T(Text.NoDetails))], anotherPage); // R-1311
            return;
        }

        list.Show(page.Kind == InfoKind.Spots || (buttons.Count > 0 && on is null) ? [] : InfoSearch.Keep(rows, searched ? search : null, L.Language, sources.Ui.NamesFor(search)), anotherPage);
    }
}

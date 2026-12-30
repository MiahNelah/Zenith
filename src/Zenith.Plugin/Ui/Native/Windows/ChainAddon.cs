using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;

namespace Zenith.Ui.Native;

/// <summary>Spec R-565, R-566, F58: a quest between those before and after it, then its sheet, in a window of its own.</summary>
internal sealed unsafe class ChainAddon(NativeSources client, SheetLanguage<NativeSources> language, Action<WishLink> open, Action<uint> go, Navigation navigation) : NativeAddon
{
    private const float ButtonHeight = 28f;
    private const float Gap = 8f;

    private const float IconSize = 48f;
    private static readonly Vector2 BannerSize = new(376f, 120f); // the size of the game's pictures
    private const float Border = 8f; // of their frame
    private const float Shadow = 16f; // around it
    private static readonly QuestPage[] Pages = [QuestPage.Needs, QuestPage.Chain, QuestPage.Rewards]; // R-1341

    private ListNode<ChainRow, ChainRowNode>? list;
    private IconImageNode? icon;
    private TextNode? name;
    private IdNode? id; // R-1423
    private InfoListNode? head; // R-1341
    private IconImageNode? banner; // R-1349
    private SimpleNineGridNode? frame; // R-1351
    private int links;
    private InfoListNode? card; // R-620
    private QuestCard? sheet;
    private QuestPage page = QuestPage.Needs; // R-627, not saved
    private QuestPage? shownPage;
    private TabBarNode? tabs;
    private bool selecting; // R-773: the bar follows the page shown
    private BackButton? back; // R-1141
    private LanguageBar? letters; // R-1445
    private int shownLanguage;

    /// <summary>F154: in the language chosen for the sheets.</summary>
    private NativeSources sources => language.Current;

    /// <summary>R-1446: the window is closed.</summary>
    public Action? Closed { get; init; }

    private uint quest;
    private string? named;
    private bool numbered; // R-1381
    private (uint Quest, int Version)? shown;

    public static Vector2 WindowSize => new(560f, CollectionAddon.WindowSize.Y); // R-620

    /// <summary>Where to put the window at its next update (screen position), once.</summary>
    public Vector2? Dock { get; set; }

    /// <summary>Shown at the next update, not inside the event.</summary>
    public void Show(uint id) => quest = id;

    public Vector2? Place => IsOpen ? RootNode.ScreenPosition : null; // R-1692

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        var height = Quests.Window * ChainRowNode.ItemHeight;
        list = new ListNode<ChainRow, ChainRowNode>
        {
            Position = ContentStartPosition,
            Size = new Vector2(ContentSize.X, height),
            IsVisible = false,
            EnableSelection = false,
            ShowPlaceholderString = false,
            AutoResetScroll = false,
            NodeReferenceData = new ChainActions(Go, () => !client.Ui.Config.QuestStateText),
        };
        list.AttachNode(this);
        icon = new IconImageNode { Position = ContentStartPosition, Size = new Vector2(IconSize, IconSize), FitTexture = true, IsVisible = false };
        icon.AttachNode(this);
        name = new TextNode
        {
            Position = ContentStartPosition,
            Size = new Vector2(ContentSize.X, IconSize),
            AlignmentType = AlignmentType.Left,
            FontSize = 16,
            TextFlags = TextFlags.WordWrap | TextFlags.MultiLine,
            TextColor = Inks.White,
        };
        name.AttachNode(this);
        id = new IdNode();
        id.AttachNode(this);
        head = new InfoListNode(new QuestInfoActions(open, client.ShowOnMap, Go)) { Position = ContentStartPosition + new Vector2(0f, IconSize + Gap), Size = new Vector2(ContentSize.X, InfoHeights.Compact), IsVisible = false };
        head.AttachNode(this);
        frame = new SimpleNineGridNode // R-1351: the frame of the pictures of the journal, with its shadow
        {
            TexturePath = "ui/uld/Journal_Detail.tex",
            TextureCoordinates = new Vector2(376f, 28f),
            TextureSize = new Vector2(96f, 96f),
            TopOffset = 28f,
            BottomOffset = 28f,
            LeftOffset = 28f,
            RightOffset = 28f,
            Size = BannerSize + new Vector2(2f * (Shadow + Border)),
            IsVisible = false,
        };
        frame.AttachNode(this);
        banner = new IconImageNode { Size = BannerSize, FitTexture = true, IsVisible = false };
        banner.AttachNode(this);
        tabs = new TabBarNode { Position = ContentStartPosition, Size = new Vector2(ContentSize.X, ButtonHeight) }; // R-620, as R-512
        tabs.AttachNode(this);
        shownLanguage = language.Version;
        MakeTabs();
        shownPage = null;
        back = BackButton.In(this, WindowNode, Size.X, navigation);
        letters = LanguageBar.In(this, WindowNode, Size.X, language);
        card = new InfoListNode(new QuestInfoActions(open, client.ShowOnMap, Go)) // R-626
        {
            Position = ContentStartPosition,
            Size = ContentSize,
        };
        card.AttachNode(this);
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

    /// <summary>R-1446.</summary>
    protected override void OnHide(AtkUnitBase* addon)
    {
        base.OnHide(addon);
        Closed?.Invoke();
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        SheetHover.Forget();
        base.OnFinalize(addon);
        list = null;
        icon = null;
        name = null;
        id = null;
        head = null;
        banner = null;
        frame = null;
        tabs = null;
        card = null;
        sheet = null;
        back = null;
        letters = null;
        shownPage = null;
        shown = null;
        Closed?.Invoke();
    }

    private void MakeTabs()
    {
        tabs?.Clear();
        foreach (var choice in Pages)
        {
            tabs?.AddTab(PageLabel(choice), () =>
            {
                if (!selecting)
                {
                    page = choice;
                }
            }); // shown at the next update, not inside the event
        }
    }

    private static string PageLabel(QuestPage page) => L.T(page switch
    {
        QuestPage.Needs => Text.PageNeeds,
        QuestPage.Chain => Text.PageChain,
        _ => Text.InfoRewards,
    });

    private void Go(uint id)
    {
        if (id != 0 && id != quest)
        {
            go(id);
        }
    }

    /// <summary>Only when the quest or what the character has done changed.</summary>
    private void Refresh()
    {
        if (list is null || card is null || back is null)
        {
            return;
        }

        language.Update(); // R-1447
        back.Refresh();
        letters?.Refresh();
        if (shownLanguage != language.Version)
        {
            shownLanguage = language.Version;
            shown = null;
        }

        if (shown == (quest, sources.UnlockVersion()))
        {
            if (numbered != sources.ShowsIds())
            {
                NameIt();
            }

            card.Tick();
            head?.Tick();
            if (shownPage != Usable())
            {
                ShowSheet(true);
            }

            return;
        }

        var another = shown?.Quest != quest;
        shown = (quest, sources.UnlockVersion());
        var view = sources.Chain(quest);
        sheet = sources.QuestCard(quest);
        list.Options = [.. view?.Rows ?? []];
        links = view?.Rows.Count ?? 0;
        ShowHead(view?.Rows.FirstOrDefault(r => r.Current), another);
        ShowTabs();
        ShowSheet(another || shownPage != Usable());
    }

    /// <summary>R-773: the chosen page, or the first one with a content.</summary>
    private QuestPage Usable() => InfoPages.On([.. Pages.Where(Has)], page);

    /// <summary>A quest alone is not a chain.</summary>
    private bool Has(QuestPage choice) => choice == QuestPage.Chain ? links > 1 : sheet?.On(choice).Count > 0;

    /// <summary>R-1381.</summary>
    private void NameIt()
    {
        numbered = sources.ShowsIds();
        name?.String = named ?? string.Empty;
        id?.Show(name, InfoIds.Told(quest), numbered);
    }

    /// <summary>R-1341: the quest and what it asks, then the buttons, then the category.</summary>
    private void ShowHead(ChainRow? shownQuest, bool another)
    {
        if (icon is null || name is null || head is null || tabs is null || card is null || list is null || banner is null || frame is null)
        {
            return;
        }

        var x = shownQuest is { Icon: > 0 } ? IconSize + Gap + 4f : 0f;
        icon.IsVisible = x > 0f;
        if (shownQuest is { Icon: > 0 })
        {
            icon.IconId = shownQuest.Icon;
        }

        name.Position = ContentStartPosition + new Vector2(x, 0f);
        name.Size = new Vector2(ContentSize.X - x, IconSize);
        named = shownQuest?.Name;
        NameIt();
        var y = IconSize + Gap;
        banner.IsVisible = sheet is { Banner: not 0 };
        banner.Position = banner.IsVisible ? ContentStartPosition + new Vector2(MathF.Max(0f, (ContentSize.X - BannerSize.X) / 2f), y + Border) : QuestInfoRowNode.Away;
        frame.IsVisible = banner.IsVisible;
        frame.Position = banner.IsVisible ? banner.Position - new Vector2(Shadow + Border) : QuestInfoRowNode.Away;
        if (sheet is { Banner: not 0 and var picture })
        {
            banner.IconId = picture;
            y += BannerSize.Y + (2f * Border) + Gap;
        }

        IReadOnlyList<QuestInfoRow> asked = [.. sheet?.On(QuestPage.Head) ?? []];
        head.Position = ContentStartPosition + new Vector2(0f, y);
        head.IsVisible = asked.Count > 0;
        if (asked.Count > 0)
        {
            var height = Math.Min(InfoHeights.Plan(head.Fit(asked)).Total, MathF.Floor(ContentSize.Y * 0.4f / InfoHeights.Compact) * InfoHeights.Compact);
            head.Size = new Vector2(ContentSize.X, height);
            y += height + Gap;
        }

        head.Show(asked, another);
        tabs.Position = ContentStartPosition + new Vector2(0f, y);
        y += ButtonHeight + Gap;
        list.Position = ContentStartPosition + new Vector2(0f, y);
        list.Size = new Vector2(ContentSize.X, MathF.Min(Quests.Window * ChainRowNode.ItemHeight, ContentSize.Y - y));
        card.Position = list.Position;
        card.Size = ContentSize - new Vector2(0f, y);
    }

    /// <summary>R-773: the empty pages are greyed.</summary>
    private void ShowTabs()
    {
        foreach (var choice in Pages)
        {
            if (Has(choice))
            {
                tabs?.EnableTab(PageLabel(choice));
            }
            else
            {
                tabs?.DisableTab(PageLabel(choice));
            }
        }
    }

    private void ShowSheet(bool another)
    {
        var usable = Usable();
        shownPage = usable;
        selecting = true;
        try
        {
            tabs?.SelectTab(PageLabel(usable));
        }
        finally
        {
            selecting = false;
        }

        if (card is not null)
        {
            card.IsVisible = usable != QuestPage.Chain;
            card.Show([.. sheet?.On(usable) ?? []], another);
        }

        if (list is not null)
        {
            list.IsVisible = usable == QuestPage.Chain;
        }
    }
}

/// <param name="Coloured">R-1172: the name tells the state.</param>
internal sealed record ChainActions(Action<uint> Go, Func<bool> Coloured);

internal sealed record QuestInfoActions(Action<WishLink> Open, Action<QuestPlace> ShowOnMap, Action<uint> Go)
{
    /// <summary>R-693: another page of the details window.</summary>
    public Action<InfoTarget>? Inside { get; init; }

    /// <summary>R-2094.</summary>
    public Action<string>? Fold { get; init; }

    /// <summary>R-2120.</summary>
    public Action<uint>? Perform { get; init; }

    /// <summary>R-1931: a star on its icon.</summary>
    public Func<LootItem, bool>? IsWished { get; init; }

    /// <summary>R-1463.</summary>
    public Action<QuestInfoRow, bool>? Wish { get; init; }
}

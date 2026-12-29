using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Spec F203: the loot of the duty the character is in, against a side of the screen.</summary>
internal sealed unsafe class LootAddon(NativeSources sources, Action<InfoTarget> open, Action settings) : NativeAddon
{
    private const float Chrome = 62f; // border 16, title 38, bottom padding 8
    private const float Bar = 28f;
    private const float BarRoom = 14f; // of the scroll bar
    private const int MostLines = 12; // the rest scrolls

    private ListNode<LootLine, LootLineNode>? list;
    private CheckboxNode? hide;
    private SideKeeper? keeper;
    private LootPlace? place;
    private LootPlace? titled; // whose name is the title
    private IReadOnlyList<LootLine> lines = [];
    private (LootPlace Place, int Unlocks, int Wishes, bool Hidden)? shown;

    private static float Wide => LootLineNode.Room + BarRoom + 32f;

    private Configuration Config => sources.Ui.Config;

    private (LootPlace Place, int Unlocks, int Wishes, bool Hidden) Now => (place!, sources.UnlockVersion(), sources.Ui.WishlistVersion, Config.LootHideOwned);

    /// <summary>The window is there, even hidden by the game (a cutscene), unlike <see cref="NativeAddon.IsOpen"/>.</summary>
    public bool Exists => list is not null;

    /// <summary>What to show, open or not. Not the title: once closed, the toolkit still holds the frame that is gone, and would write in it.</summary>
    public void Show(LootPlace entered)
    {
        place = entered;
        if (!Exists)
        {
            Read();
            Size = Fitting();
        }
    }

    private void Entitle()
    {
        titled = place;
        Title = Names.Capitalize(place?.Name) ?? L.T(Text.LootTitle);
    }

    private void Read()
    {
        shown = Now;
        lines = DutyLoots.Lines(sources.Loots.Sections(place!), Config.LootHideOwned, LootLineNode.Icons, L.Language);
    }

    private Vector2 Fitting() => new(Wide, Chrome + Bar + (Math.Clamp(lines.Count, 1, MostLines) * LootLineNode.ItemHeight) + 4f);

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        Entitle();
        keeper = new SideKeeper(new ScreenSide(Config.LootOnRight, Config.LootTop));
        var gear = new CircleButtonNode
        {
            Position = new Vector2(Size.X - 33f - 28f - 4f, 5f), // as in the main window
            Size = new Vector2(28f, 28f),
            Icon = CircleButtonIcon.GearCog,
            TextTooltip = L.T(Text.NativeSettings),
            OnClick = settings,
        };
        if (WindowNode is WindowNode window)
        {
            gear.AttachNode(window.HeaderContainerNode);
        }
        else
        {
            gear.AttachNode(this);
        }

        hide = new CheckboxNode
        {
            Position = ContentStartPosition,
            Size = new Vector2(ContentSize.X, 20f),
            String = L.T(Text.LootHideOwned),
            OnChecked = on =>
            {
                Config.LootHideOwned = on;
                sources.Ui.Save();
            },
        };
        hide.AttachNode(this);
        hide.SetValueSilent(Config.LootHideOwned);
        list = new ListNode<LootLine, LootLineNode>
        {
            Position = ContentStartPosition + new Vector2(0f, Bar),
            Size = ContentSize - new Vector2(0f, Bar),
            EnableSelection = false,
            ShowPlaceholderString = false,
            AutoResetScroll = false,
            NodeReferenceData = new LootLinks(open, IsWished),
        };
        list.AttachNode(this);
        NativeLists.Show(list, [.. lines], true);
        SetWindowPosition(keeper.Start(Size * RootNode.Scale, Screen));
    }

    private static Vector2 Screen => ImGui.GetMainViewport().Size;

    private bool IsWished(LootItem item) => (item.Line is null && sources.Ui.IsWished(Sections.OutfitPiece, item.Id)) || SheetWish.StateOf(sources, item.Page) == WishState.On;

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        if (list is null || keeper is null || place is null)
        {
            return;
        }

        if (titled != place)
        {
            Entitle();
        }

        if (shown != Now)
        {
            var another = shown?.Place != place || shown?.Hidden != Config.LootHideOwned;
            Read();
            if (Fitting() is var size && size != Size)
            {
                SetWindowSize(size);
                list.Size = ContentSize - new Vector2(0f, Bar);
            }

            NativeLists.Show(list, [.. lines], another);
        }

        NativeLists.Guard(list); // R-316
        var side = keeper.Side;
        if (keeper.Next(RootNode.ScreenPosition, Size * RootNode.Scale, Screen, ImGui.IsMouseDown(ImGuiMouseButton.Left), Environment.TickCount64) is { } to)
        {
            SetWindowPosition(to);
        }

        if (keeper.Side != side)
        {
            (Config.LootOnRight, Config.LootTop) = (keeper.Side.Right, keeper.Side.Top);
            sources.Ui.Save();
        }
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        base.OnFinalize(addon);
        list = null;
        hide = null;
        keeper = null;
        shown = null;
    }
}

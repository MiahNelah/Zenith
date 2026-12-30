using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes.Components;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Ui.Native;

/// <summary>Spec F203, F219, F220: where the character is, the loot of the duty or what is left to do in the zone, against a side of the screen.</summary>
internal sealed unsafe class LogbookAddon(NativeSources sources, Action<InfoTarget> open, Action<uint> quest, Action settings) : NativeAddon
{
    private const long Every = 2000; // the hours
    private const float Wide = 400f;
    private const float Chrome = 62f; // border 16, title 38, bottom padding 8
    private const float Top = 32f; // R-2094: the bar
    private const float Box = 26f; // R-1932
    private const float Highest = 480f; // the rest scrolls

    private readonly HashSet<string> closedLoot = new(StringComparer.Ordinal); // R-2094: until the plugin stops
    private readonly IdleTimer idle = new();
    private int folds;
    private InfoListNode? head;
    private InfoListNode? list;
    private CheckboxNode? hide;
    private SideKeeper? keeper;
    private bool leaving;
    private (uint Id, LootPlace? Place)? duty;
    private LogbookAsked? asked;
    private LogbookPage page = new(null, [], false);
    private long read;

    private Configuration Config => sources.Ui.Config;

    /// <summary>The window is there, even hidden by the game (a cutscene), unlike <see cref="NativeAddon.IsOpen"/>.</summary>
    public bool Exists => list is not null;

    /// <summary>R-2101: closed by the delay, not by the player.</summary>
    public bool Rests { get; set; }

    /// <summary>R-2140: something new to see, the delay starts again.</summary>
    public void Stay() => idle.Restart();

    /// <summary>R-2230, R-2231: closed by a setting.</summary>
    /// <param name="back">It comes back with the next zone.</param>
    public void PutAway(bool back)
    {
        if (Exists && !leaving)
        {
            (leaving, Rests) = (true, back);
            Close();
        }
    }

    private static Vector2 Screen => ImGui.GetMainViewport().Size;

    private float Above => Top + (page.Loot ? Box : 0f);

    private Vector2 Fitting() => new(Wide, Chrome + Above + Math.Clamp(InfoHeights.Plan(page.Rows).Total, InfoHeights.Row, Highest) + 4f);

    /// <summary>Before it opens: the size is only taken then. Not the title: once closed, the toolkit still holds the frame that is gone, and would write in it.</summary>
    public void Prepare()
    {
        if (!Exists)
        {
            asked = null;
            Read();
            Size = Fitting();
        }
    }

    /// <returns>What changed: nothing, the lines, or the place too.</returns>
    private (bool Lines, bool Place) Read()
    {
        var now = Environment.TickCount64;
        if (sources.DutyHere() is var id && duty?.Id != id)
        {
            duty = (id, sources.Loots.Find(id));
        }

        var ask = new LogbookAsked(sources.ZoneHere(), duty!.Value.Place, HashCode.Combine(sources.UnlockVersion(), sources.Ui.WishlistVersion), Config.LogbookHidden, Config.LogbookClosed, Config.LootHideOwned, folds, Config.Reminders ? ~Config.RemindersHidden : ReminderKinds.None, Config.RemindersClosed);
        if (ask == asked && now - read < Every)
        {
            return (false, false);
        }

        var place = asked?.Zone != ask.Zone || asked?.Place != ask.Place;
        var told = sources.Logbook.Read(ask, closedLoot);
        (asked, read) = (ask, now);
        if (!place && told.Overall == page.Overall && told.Loot == page.Loot && told.Rows.SequenceEqual(page.Rows))
        {
            return (false, false);
        }

        page = told;
        return (true, place);
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        (leaving, Rests) = (false, false);
        idle.Restart();
        keeper = new SideKeeper(new ScreenSide(Config.LootOnRight, Config.LootTop));
        var actions = new QuestInfoActions(_ => { }, sources.ShowOnMap, quest) { Inside = open, Fold = Fold, IsWished = IsWished, Perform = ItemMenu.Perform };
        head = new InfoListNode(actions) { Position = ContentStartPosition, Size = ContentSize with { Y = InfoHeights.Row } };
        head.AttachNode(this);
        hide = new CheckboxNode
        {
            Position = ContentStartPosition + new Vector2(0f, Top - 2f),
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
        list = new InfoListNode(actions) { Position = ContentStartPosition + new Vector2(0f, Above), Size = ContentSize - new Vector2(0f, Above) };
        list.AttachNode(this);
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

        Present(true);
        SetWindowPosition(keeper.Start(Size * RootNode.Scale, Screen));
    }

    private void Present(bool place)
    {
        if (place)
        {
            Title = Names.Capitalize(asked?.Place?.Name) ?? sources.Logbook.NameOf(sources.ZoneHere()) ?? L.T(Text.LogbookTitle);
        }

        if (Fitting() is var size && size != Size)
        {
            SetWindowSize(size);
        }

        hide!.IsVisible = page.Loot;
        list!.Position = ContentStartPosition + new Vector2(0f, Above);
        list.Size = ContentSize - new Vector2(0f, Above);
        head!.Show(page.Overall is { } overall ? [overall] : [], place);
        list.Show(page.Rows, place);
    }

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        if (list is null || keeper is null || leaving)
        {
            return;
        }

        list.Tick();
        if (sources.Settled() && sources.ZoneHere() != 0 && Read() is { Lines: true } changed) // else a loading screen
        {
            Present(changed.Place);
            if (changed.Place)
            {
                idle.Restart();
            }
        }

        var (own, now) = (Size * RootNode.Scale, Environment.TickCount64);
        var side = keeper.Side;
        if (keeper.Next(RootNode.ScreenPosition, own, Screen, ImGui.IsMouseDown(ImGuiMouseButton.Left), now) is { } to)
        {
            SetWindowPosition(to);
        }

        if (keeper.Side != side)
        {
            (Config.LootOnRight, Config.LootTop) = (keeper.Side.Right, keeper.Side.Top);
            sources.Ui.Save();
        }

        var mouse = ImGui.GetMousePos() - ImGui.GetMainViewport().Pos - RootNode.ScreenPosition;
        if (idle.Next(mouse.X >= 0f && mouse.Y >= 0f && mouse.X <= own.X && mouse.Y <= own.Y, now, Config.LogbookAutoHide ? Config.LogbookHideAfter : 0)) // R-2101
        {
            (leaving, Rests) = (true, true);
            Close();
        }
    }

    private bool IsWished(LootItem item) => (item.Line is null && sources.Ui.IsWished(Sections.OutfitPiece, item.Id)) || SheetWish.StateOf(sources, item.Page) == WishState.On;

    /// <summary>R-2094: shown at the next update, not inside the event.</summary>
    private void Fold(string section)
    {
        if (section == Reminders.Key)
        {
            Config.RemindersClosed = !Config.RemindersClosed;
            sources.Ui.Save();
            return;
        }

        if (Enum.TryParse<LogbookSections>(section, out var zone))
        {
            Config.LogbookClosed ^= zone;
            sources.Ui.Save();
            return;
        }

        if (!closedLoot.Remove(section))
        {
            closedLoot.Add(section);
        }

        folds++;
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        SheetHover.Forget();
        base.OnFinalize(addon);
        head = null;
        list = null;
        hide = null;
        keeper = null;
        asked = null;
    }
}

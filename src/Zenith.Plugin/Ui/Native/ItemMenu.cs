using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Extensions;
using KamiToolKit.Core.Primitives;
using GameMenu = KamiToolKit.UI.ContextMenu.ContextMenu;

namespace Zenith.Ui.Native;

/// <summary>
/// What a right click acts on: the item (0 for none), the name shown on the line, an owned fashion accessory to equip
/// (0 for none), the preview of a portrait frame (R-356, null for none), the actions of its kind on the collectible
/// <paramref name="CollectibleId"/> (R-360).
/// </summary>
internal sealed record MenuTarget(
    uint ItemId, string Name, uint Ornament = 0, Action? Preview = null, IReadOnlyList<ItemAction>? Actions = null, uint CollectibleId = 0, Action? Chain = null, Action? UnlockQuest = null, Text QuestLabel = Text.MenuUnlockQuest);

/// <summary>
/// Spec R-326, R-98: the item menu of the native lists, opened by a right click on an icon or a name.
/// The only class allowed to use game members besides the read-only gateway, and only those listed in R-98:
/// the event delegate (to tell a right click), "try on", "compare", "search the recipe", "equip" a fashion accessory and the entries of R-1070.
/// Nothing runs without a click, or a press of the shortcut (R-2453).
/// </summary>
internal static unsafe class ItemMenu
{
    private static GameMenu? menu;
    private static Func<uint, ItemFacts> facts = _ => new ItemFacts(false, false);

    private static readonly OutfitTryOn fitting = new(); // F181

    public static void Initialize(Func<uint, ItemFacts> itemFacts)
    {
        facts = itemFacts;
        menu ??= new GameMenu();
    }

    /// <summary>R-1710: at every update, on the game's thread; does nothing unless the player asked for an outfit.</summary>
    public static void Tick()
    {
        if (fitting.Waits && AgentTryon.Instance() is var room && room is not null && fitting.Next() is var piece and not 0)
        {
            // R-1711: the option is on for this call only, and as the player left it right after.
            var own = room->SaveDeleteOutfit;
            room->SaveDeleteOutfit = own || fitting.Keeps;
            try
            {
                fitting.Tried(AgentTryon.TryOn(0, piece));
            }
            finally
            {
                room->SaveDeleteOutfit = own;
            }
        }
    }

    /// <summary>R-2120: after a click on its icon only, as in the game's window of emotes; nothing when the game would refuse it.</summary>
    public static void Perform(uint emote)
    {
        if (emote is > 0 and <= ushort.MaxValue && AgentEmote.Instance() is var agent && agent is not null && agent->CanUseEmote((ushort)emote))
        {
            agent->ExecuteEmote((ushort)emote);
        }
    }

    public static void Dispose()
    {
        fitting.Start([]);
        menu?.Dispose();
        menu = null;
    }

    /// <summary>
    /// R-1251: the mouse held on a node of the plugin and moved, until it is released, even elsewhere. The moves are those the game's
    /// interface tells: ImGui is not told of a button pressed over a window of the game. Here for the same reason as the wheel.
    /// </summary>
    public sealed class Drag : IDisposable
    {
        private readonly NodeBase node;
        private KamiToolKit.UI.Events.ViewportEventListener? viewport;
        private System.Numerics.Vector2 last;
        private System.Numerics.Vector2 moved;
        private bool pressed;
        private bool released;

        public Drag(NodeBase node)
        {
            this.node = node;
            node.AddEvent(AtkEventType.MouseDown, (AtkEventListener* listener, AtkEventType type, int param, AtkEvent* atkEvent, AtkEventData* data) =>
            {
                if (data is not null && !data->IsRightClick)
                {
                    last = data->MousePosition;
                    moved = System.Numerics.Vector2.Zero;
                    pressed = true;
                    released = false;
                }
            });
        }

        /// <summary>At every update, on the game's thread: how far the mouse went since the last call. The listener is made and let go here, never inside an event.</summary>
        public System.Numerics.Vector2 Take()
        {
            if (pressed && viewport is null)
            {
                viewport = new KamiToolKit.UI.Events.ViewportEventListener(OnViewport);
                viewport.AddEvent(AtkEventType.MouseMove, node);
                viewport.AddEvent(AtkEventType.MouseUp, node);
            }

            var way = moved;
            moved = System.Numerics.Vector2.Zero;
            if (released)
            {
                Dispose();
            }

            return way;
        }

        private void OnViewport(AtkEventListener* listener, AtkEventType type, int param, AtkEvent* atkEvent, AtkEventData* data)
        {
            if (data is null || !pressed)
            {
                return;
            }

            var now = data->MousePosition;
            moved += now - last;
            last = now;
            released |= type == AtkEventType.MouseUp;
        }

        public void Dispose()
        {
            pressed = false;
            released = false;
            viewport?.Dispose();
            viewport = null;
        }
    }

    /// <summary>R-1251: the wheel over a node of the plugin: where the mouse is, and whether it goes up. Here because only this class may read an event (R-98).</summary>
    public static void OnWheel(NodeBase node, Action<System.Numerics.Vector2, bool> turned)
        => node.AddEvent(AtkEventType.MouseWheel, (AtkEventListener* listener, AtkEventType type, int param, AtkEvent* atkEvent, AtkEventData* data) =>
        {
            if (data is not null && (data->IsScrollUp || data->IsScrollDown))
            {
                turned(data->MousePosition, data->IsScrollUp);
            }
        });

    /// <summary>
    /// A right click on <paramref name="node"/> opens the menu of the target known at click time; a left click runs
    /// <paramref name="click"/> (R-356), when given. <paramref name="other"/>: a right click where there is no target.
    /// </summary>
    public static void Attach(NodeBase node, Func<MenuTarget?> target, Func<Action?>? open = null, Func<Action?>? click = null, Func<Action?>? other = null)
        => node.AddEvent(AtkEventType.MouseClick, (AtkEventListener* listener, AtkEventType type, int param, AtkEvent* atkEvent, AtkEventData* data) =>
        {
            if (data is null)
            {
                return;
            }

            if (data->IsRightClick)
            {
                if (target() is { } t)
                {
                    Open(node, t, open?.Invoke());
                }
                else
                {
                    other?.Invoke()?.Invoke();
                }
            }
            else
            {
                click?.Invoke()?.Invoke();
            }
        });

    /// <summary>R-1790: choices that only concern the plugin.</summary>
    public static void Choose(NodeBase node, IReadOnlyList<(string Label, Action Run)> choices)
    {
        if (menu is null || choices.Count == 0)
        {
            return;
        }

        menu.Clear();
        foreach (var (label, run) in choices)
        {
            menu.AddItem(label, run);
        }

        menu.Open(node);
    }

    /// <summary>
    /// R-2330: the flag of the player on a place, without opening the map, and "&lt;flag&gt;" in the player's own line, as the game's map does.
    /// Sends nothing: the player does.
    /// </summary>
    public static void Share(QuestPlace place)
    {
        const uint Flag = 1048; // TextCommandParam
        var map = AgentMap.Instance();
        var chat = AgentChatLog.Instance();
        if (map is not null && chat is not null)
        {
            map->SetFlagMapMarker(place.Territory, place.Map, new System.Numerics.Vector3(place.X, place.Y, place.Z));
            chat->InsertTextCommandParam(Flag, false);
        }
    }

    /// <summary>R-2453: the game's window about another player, as its own menu does; after a press of the shortcut only. One request to the server.</summary>
    public static void Examine(uint entity)
    {
        var room = AgentInspect.Instance();
        if (room is not null)
        {
            room->ExamineCharacter(entity, false);
        }
    }

    /// <summary>R-2341: after a click on an aetheryte of a map only: the teleport of the game, with its cast and its price. Nothing when the game would refuse it.</summary>
    public static void TravelTo(uint aetheryte)
    {
        const uint Spell = 5; // Action
        var actions = ActionManager.Instance();
        var travel = FFXIVClientStructs.FFXIV.Client.Game.UI.Telepo.Instance();
        if (aetheryte != 0 && actions is not null && travel is not null && actions->GetActionStatus(ActionType.Action, Spell) == 0)
        {
            travel->Teleport(aetheryte, 0);
        }
    }

    private static void Open(NodeBase node, MenuTarget target, Action? open)
    {
        var entries = ItemMenus.Entries(target.ItemId, target.ItemId == 0 ? new ItemFacts(false, false) : facts(target.ItemId), open is not null, target.Ornament != 0, target.Preview is not null, target.Actions);
        if (menu is null || entries.Count == 0)
        {
            return;
        }

        menu.Clear();
        foreach (var entry in entries)
        {
            menu.AddItem(Label(entry, target), () => Run(entry, target, open));
        }

        menu.Open(node);
    }

    private static string Label(ItemAction action, MenuTarget target) => L.T(action switch
    {
        ItemAction.TryOn => Text.MenuTryOn,
        ItemAction.TryOnAll => Text.MenuTryOnAll,
        ItemAction.Compare => Text.MenuCompare,
        ItemAction.Recipe => Text.MenuRecipe,
        ItemAction.CopyName => Text.MenuCopyName,
        ItemAction.Equip => Text.MenuEquip,
        ItemAction.Preview => Text.NativePreview,
        ItemAction.Summon => Text.MenuSummon,
        ItemAction.Ride => Text.MenuRide,
        ItemAction.Achievements => Text.MenuAchievements,
        ItemAction.OpenDuty => Text.MenuOpenDuty,
        ItemAction.UnlockQuest => target.QuestLabel, // R-613
        ItemAction.Chain => Text.MenuChain,
        ItemAction.Related => Text.MenuRelated, // R-1070
        ItemAction.Materials => Text.MenuMaterials,
        ItemAction.Gather => Text.MenuGather,
        ItemAction.Owned => Text.MenuOwned,
        ItemAction.Link => Text.MenuLink,
        _ => Text.OpenInTab,
    });

    private static void Run(ItemAction action, MenuTarget target, Action? open)
    {
        switch (action)
        {
            case ItemAction.TryOn:
                AgentTryon.TryOn(0, target.ItemId);
                break;
            case ItemAction.TryOnAll: // R-1710
                fitting.Start(facts(target.ItemId).Pieces);
                break;
            case ItemAction.Compare:
                AgentItemComp.Instance()->CompareItem(0, target.ItemId, 0, 0); // R-630: shows the window
                break;
            case ItemAction.Recipe:
                AgentRecipeNote.Instance()->SearchRecipeByItemId(target.ItemId);
                break;
            case ItemAction.Equip:
                ActionManager.Instance()->UseAction(ActionType.Ornament, target.Ornament); // R-337
                break;
            case ItemAction.CopyName:
                ImGui.SetClipboardText(target.Name);
                break;
            case ItemAction.Summon:
                ActionManager.Instance()->UseAction(ActionType.Companion, target.CollectibleId); // R-361
                break;
            case ItemAction.Ride:
                ActionManager.Instance()->UseAction(ActionType.Mount, target.CollectibleId); // R-361
                break;
            case ItemAction.Achievements:
                AgentAchievement.Instance()->Show(); // R-361
                break;
            case ItemAction.OpenDuty:
                AgentContentsFinder.Instance()->OpenRegularDuty(target.CollectibleId); // R-552: shows the window, registers nothing
                break;
            case ItemAction.UnlockQuest:
                target.UnlockQuest?.Invoke(); // R-612: another tab of this window
                break;
            case ItemAction.Chain:
                target.Chain?.Invoke(); // R-565
                break;
            case ItemAction.Preview:
                target.Preview?.Invoke();
                break;
            case ItemAction.Related: // R-1070: windows of the game, as in its own menu
                AgentRecipeProductList.Instance()->SearchForRecipesUsingItem(target.ItemId);
                break;
            case ItemAction.Materials:
                AgentRecipeMaterialList.Instance()->OpenByRecipeId((ushort)facts(target.ItemId).Recipe);
                break;
            case ItemAction.Gather when facts(target.ItemId) is { Fished: true } or { Speared: true }:
                AgentFishGuide.Instance()->OpenForItemId(target.ItemId, facts(target.ItemId).Speared);
                break;
            case ItemAction.Gather:
                AgentGatheringNote.Instance()->OpenGatherableByItemId((ushort)target.ItemId);
                break;
            case ItemAction.Owned:
                ItemFinderModule.Instance()->SearchForItem(target.ItemId);
                break;
            case ItemAction.Link:
                AgentChatLog.Instance()->LinkItem(target.ItemId); // in the player's own line, sends nothing
                break;
            case ItemAction.Open:
                open?.Invoke();
                break;
        }
    }

    /// <summary>
    /// Spec R-393: the game windows that load what a tab needs, opened by the button under its warning. Nothing runs
    /// without a click.
    /// </summary>
    public static class GameWindows
    {
        public static void OpenAchievements() => AgentAchievement.Instance()->Show();

        public static void OpenTitles() => AgentModule.Instance()->GetAgentByInternalId(AgentId.CharacterTitle)->Show();

        public static void OpenPortraitEditor()
            => AgentBannerEditor.Instance()->OpenForGearset(RaptureGearsetModule.Instance()->CurrentGearsetIndex);
    }
}

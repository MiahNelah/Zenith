#!/usr/bin/env python3
"""Refuses the calls that could make the game, or the plugin, talk to a server (docs/APPELS_SERVEUR.md).

  check_server_calls.py            checks the files of the working folder
  check_server_calls.py --staged   checks what is about to be committed (the pre-commit hook)
  check_server_calls.py --list     prints the catalogue

Four rules, on the C# code of src/, without its comments and its strings:
  NAME    a member of the catalogue below is never written, whatever the class
  TYPE    a class of the game or of .NET made for exchanges is never named
  ACCESS  the classes of the game are only used by the files of GATEWAYS
  CALL    in these files, a method called or a field written through a pointer must be in REVIEWED, as many times as written there

The compiled plugin is checked too, by tests/Zenith.Plugin.Tests/Safety: this script is the quick net before a commit.
"""
import re
import subprocess
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SOURCES = "src"

# Members, by what they do. The names come from Dalamud 15 and its FFXIVClientStructs.
NAMES = {
    "Dalamud: runs a command, of the game or of a plugin": """
        ProcessCommand DispatchCommand""",
    "Simulates a key of the game, or changes its shortcuts": """
        SetRawValue SetKeybind""",
    "Dalamud: opens a web page": """
        OpenLink""",
    "Dalamud: changes the target": """
        FocusTarget SoftTarget MouseOverTarget PreviousTarget MouseOverNameplateTarget GPoseTarget""",
    "Dalamud: asks another plugin to act": """
        GetIpcSubscriber GetIpcProvider""",
    "Dalamud: calls or replaces any function of the game": """
        HookFromAddress HookFromSignature HookFromSymbol HookFromImport HookFromFunctionPointerVariable InitializeFromAttributes
        GetOriginalVirtualTable ScanText TryScanText ScanModule TryScanModule GetStaticAddressFromSig TryGetStaticAddressFromSig""",
    "Game: sends a packet, a command or a line of chat": """
        SendPacket ExecuteCommand ExecuteCommandInner ExecuteLocationCommand ExecuteMainCommand ExecuteExtraCommand ExecuteMacro
        ProcessChatBoxEntry SendEventCommand SendEventCompletePacket SendMachineAction SendTitleIdUpdate SendOnlineStatusUpdate
        SendUpdateData SendVerificationPacket SendLoginRequestPacket SendBannerData SendCharaCardData SendJoinRequest""",
    "Game: clicks for the player in a window": """
        FireCallback FireCallbackInt ReceiveEventWithResult SendEvent""",
    "Game: performs an action": """
        UseActionLocation ExecuteSlot ExecuteSlotById ExecuteDutyActionSlot ExecuteStatusOff UsePomander UseStone UseFromHolster
        InteractWithObject OpenObjectInteraction InteractWithHandlerFromSelector InteractWithReactionEventObject
        SetHardTarget SetSoftTarget SetFocusTargetByObjectId SetTargetId SetSoftTargetId PlaceFieldMarker PlacePreset ClearFieldMarker ClearFieldMarkers
        CollectSingleAndDismiss ScheduleCraft PlayTrack""",
    "Game: travels, or enters and leaves a duty": """
        TeleportWithTickets TeleportToAetheryte TeleportToOwnEstateWard ConfirmTeleport OpenFriendEstateTeleportation MoveToEntry
        QueueDuties QueueRoulette RegisterForDuty LeaveCurrentContent LeaveParty AbandonQuest AbandonMission ReportMission""",
    "Game: moves, uses, sells or changes items": """
        MoveItemSlot MoveItemInChest MoveToRetainerMarket MoveFromRetainerMarketToPlayerInventory MoveFromRetainerMarketToRetainerInventory
        SetRetainerMarketPrice DiscardItem SendTradeRequest RefuseTrade SetTradeGilAmount ExecuteBuy SendPurchaseRequestPacket
        RepairItem RepairAllItems RepairEquipped ReduceItem EquipGearset EquipGearsetInternal EquipRecommendedGear DeleteGearset
        StoreCabinetItem WithdrawCabinetItem StoreExistingOutfit StoreNewOutfit RestorePrismBoxItem RestorePrismBoxSetItem""",
    "Game: acts on other players": """
        InviteToParty InviteToPartyContentId InviteToPartyInInstanceByContentId InviteToPartyInInstanceByEntityId InviteToNoviceNetwork
        DeleteLetter RequestRewardDelivery""",
    "Game: asks the server for data": """
        RequestSimple RequestVenturesTimers RequestResetTimestamps RequestTitleList RequestWardInfo RequestParameters RequestData
        RequestDemandFull RequestFavorData RequestAchievementProgress RequestCompletedAchievements RequestAllNearCompletionAchievements
        RequestNearCompletionAchievementSlot RequestFateProgressTab RequestCharaCardForContentId RequestCharaCardForGameObject
        RequestCharaCardUpdate RequestCurrentBannerData RequestCurrentCharaCard RequestDataForCharacter RequestDetailData RequestFriendInfo
        RequestCategoryListings RequestListingsUpdate""",
    "Calls that the analysis cannot follow": """
        MemberFunctionPointers StaticAddressPointers StaticVirtualTablePointer VirtualTable GetDelegateForFunctionPointer
        GetFunctionPointerForDelegate GetMethod GetRuntimeMethod InvokeMember DynamicInvoke DynamicMethod DllImport DllImportAttribute
        LibraryImport LibraryImportAttribute GetExport TryGetExport unmanaged""",
}

# Classes. A final * stands for any end.
TYPES = {
    "Dalamud: hooks, signatures, targets": """
        IGameInteropProvider ISigScanner SigScanner ITargetManager ICallGateSubscriber ICallGateProvider""",
    "Game: network, lists of the server, orders": """
        ZoneClient LobbyClient NetworkModule* PacketDispatcher ServerRequestCallbackManager ServerRequestCallbackInterface InfoProxy* InfoModule
        TitleController TitleList TargetSystem EventFramework EventHandler EmoteManager GameMain RepairManager Telepo CharaCard ContentsFinderQueueInfo
        MarkingController RaptureShellModule ShellCommand* ShellCommands UIModule RaptureHotbarModule RecommendEquipModule BannerHelper ExtraCommandHelper
        AgentLookingForGroup AgentInventoryContext AgentPartyMember AgentFriendlist AgentGearSet AgentTeleport AgentTelepotTown AgentHousingPortal
        AgentTrade AgentShop AgentLobby AgentDawn AgentDawnStory AgentPurify AgentSalvage AgentRetainer AgentFreeCompanyChest""",
    ".NET: Internet and other programs": """
        HttpClient HttpClientHandler HttpRequestMessage HappyHttpClient WebClient WebRequest HttpWebRequest Socket TcpClient TcpListener UdpClient
        ClientWebSocket WebSocket NamedPipeClientStream SmtpClient Dns ProcessStartInfo NativeLibrary""",
}

# The files that may use the classes of the game (R-94, R-98, R-427, R-1437, R-1962, R-2071).
GATEWAYS = {
    "src/Zenith.Plugin/Game/GameStateReader.cs",
    "src/Zenith.Plugin/Game/ShopTint.cs",
    "src/Zenith.Plugin/Services/Notifier.cs",
    "src/Zenith.Plugin/Ui/Native/ItemMenu.cs",
    "src/Zenith.Plugin/Ui/Native/ItemTooltip.cs",
    "src/Zenith.Plugin/Ui/Native/RollPlayer.cs",
}

# What was reviewed: file, member, number of uses, reason. A use more, or less, is an error: the change must be looked at.
READ, SCREEN, WINDOW, SERVER = "only reads", "changes the player's screen", "opens a window of the game", "REACHES THE SERVER, after a click or a key"
REVIEWED = {
    "src/Zenith.Plugin/Game/GameStateReader.cs": {
        "GetActiveRetainer": (1, READ), "GetContentValue": (1, READ), "GetCurrentWeather": (1, READ), "GetGearset": (1, READ),
        "GetInventoryContainer": (3, READ), "GetInventoryItemCount": (1, READ), "GetInventorySlot": (2, READ), "IsAetheryteUnlocked": (1, READ),
        "IsCabinetLoaded": (1, READ), "IsFishCaught": (1, READ), "IsItemInCabinet": (1, READ), "IsSetSlotUnlocked": (1, READ),
        "IsSpearfishCaught": (1, READ), "IsValidGearset": (1, READ),
        "GetKeybindSpan": (1, READ), "IsTextInputActive": (1, READ),
    },
    "src/Zenith.Plugin/Game/ShopTint.cs": {"IsVisible": (1, READ), "SetText": (1, SCREEN)},
    "src/Zenith.Plugin/Ui/Native/ItemTooltip.cs": {"SetValue": (1, SCREEN)},
    "src/Zenith.Plugin/Ui/Native/ItemMenu.cs": {
        "UseAction": (3, SERVER), "ExecuteEmote": (1, SERVER), "Teleport": (1, SERVER), "ExamineCharacter": (1, SERVER),
        "GetActionStatus": (1, READ),
        "CanUseEmote": (1, READ), "GetAgentByInternalId": (1, READ),
        "SaveDeleteOutfit": (2, SCREEN), "LinkItem": (1, SCREEN),
        "SetFlagMapMarker": (1, SCREEN), "InsertTextCommandParam": (1, SCREEN),
        "Show": (3, WINDOW), "CompareItem": (1, WINDOW), "OpenByRecipeId": (1, WINDOW), "OpenForGearset": (1, WINDOW), "OpenForItemId": (1, WINDOW),
        "OpenGatherableByItemId": (1, WINDOW), "OpenRegularDuty": (1, WINDOW), "SearchForItem": (1, WINDOW),
        "SearchForRecipesUsingItem": (1, WINDOW), "SearchRecipeByItemId": (1, WINDOW),
    },
}

# These are looked for everywhere, in case they are not called through a pointer.
WATCHED = {"UseAction", "ExecuteEmote", "Teleport", "ExamineCharacter"}

# A class of TYPES that a file may name only because this member of it was reviewed there.
TYPE_FOR = {"Telepo": "Teleport"}

# R-2451: words refused everywhere else, with their number of uses in one file, and what may surround the member: a reading, never "= value".
TARGETS = "src/Zenith.Plugin/Services/WorldHover.cs"
ONLY_READ = re.compile(r"\btargets\s*\.\s*MouseOverTarget\s+is\s+not\s*\{")
# Handing the service over names its class, and nothing else.
HANDED = {TARGETS: 1, "src/Zenith.Plugin/Plugin.cs": 1}

CHAR = re.compile(r"'(?:\\[^\n][^'\n]*|[^'\\\n])'")
STRING = re.compile(r'([$@]*)("+)')
WORD = re.compile(r"[^\W\d]\w*")
POINTER_CALL = re.compile(r"->\s*@?(\w+)\s*(?:<[^<>;(){}]*>\s*)?\(")
POINTER_WRITE = re.compile(r"->\s*@?(\w+)(?:\s*(?:\.|->)\s*@?\w+|\s*\[[^\]]*\])*\s*(?:(?:[-+*/%&|^]|<<|>>|\?\?)?=(?![=>])|\+\+|--)")
GAME = re.compile(r"\bFFXIVClientStructs\s*\.\s*(?!FFXIV\s*\.\s*Component\s*\.\s*GUI\b)\w+(?:\s*\.\s*\w+)*")
OPAQUE = [
    (re.compile(r"\bdelegate\s*\*"), "function pointer"),
    (re.compile(r"\bHook\s*<|\bDalamud\s*\.\s*Hooking\b"), "Dalamud hook"),
    (re.compile(r"\(\s*\*\s*\w+\s*\)\s*\."), "call through (*pointer): write pointer->member"),
    (re.compile(r"\\[uU][0-9a-fA-F]{4}"), "name written with an escape"),
    (re.compile(r"\bSystem\s*\.\s*Net\b"), "System.Net"),
    (re.compile(r"\bProcess\s*\.\s*Start\b"), "starts a program"),
]


def code_of(text):
    """The text, comments and strings replaced by spaces: lines and columns are kept, and the code of the {holes} too."""
    out = list(text)
    size = len(text)

    def erase(start, end):
        for k in range(start, min(end, size)):
            if out[k] != "\n":
                out[k] = " "

    def string(at, prefix, quotes):
        dollars, verbatim = prefix.count("$"), "@" in prefix
        start = at + len(prefix)
        raw = len(quotes) >= 3
        if not raw and len(quotes) == 2 and not (verbatim and text[start + 2:start + 3] == '"'):
            erase(at, start + 2)
            return start + 2
        fence = quotes if raw else '"'
        i = start + len(fence)
        erase(at, i)
        while i < size:
            char = text[i]
            if char == "{" and dollars:
                run = 1
                while text[i + run:i + run + 1] == "{":
                    run += 1
                opened = run >= dollars if raw else run % 2 == 1
                erase(i, i + run)
                i += run
                if opened:
                    i = code(i, True)
                    closing = dollars if raw else 1
                    erase(i, i + closing)
                    i += closing
            elif raw and text.startswith(fence, i):
                erase(i, i + len(fence))
                return i + len(fence)
            elif not raw and char == '"':
                if verbatim and text[i + 1:i + 2] == '"':
                    erase(i, i + 2)
                    i += 2
                else:
                    erase(i, i + 1)
                    return i + 1
            elif not raw and not verbatim and char == "\\":
                erase(i, i + 2)
                i += 2
            elif not raw and not verbatim and char == "\n":
                return i  # a string never goes past its line
            else:
                erase(i, i + 1)
                i += 1
        return i

    def code(i, hole):
        depth = 0
        while i < size:
            char = text[i]
            if text.startswith("//", i):
                end = text.find("\n", i)
                end = size if end < 0 else end
                erase(i, end)
                i = end
            elif text.startswith("/*", i):
                end = text.find("*/", i + 2)
                end = size if end < 0 else end + 2
                erase(i, end)
                i = end
            elif char == "'" and (found := CHAR.match(text, i)):
                erase(i, found.end())
                i = found.end()
            elif char in '$@"' and (found := STRING.match(text, i)):
                i = string(i, found[1], found[2])
            elif hole and char == "}" and depth == 0:
                return i
            else:
                depth += (char == "{") - (char == "}")
                i += 1
        return i

    code(0, False)
    return "".join(out)


def table(groups):
    exact, starts = {}, {}
    for reason, words in groups.items():
        for word in words.split():
            (starts if word.endswith("*") else exact)[word.rstrip("*")] = reason
    return exact, starts


NAME_OF, _ = table(NAMES)
TYPE_OF, TYPE_STARTS = table(TYPES)


def check(files):
    """files: path (with /) -> text. Returns the errors, sorted."""
    errors = []
    for path, text in files.items():
        code = code_of(text)
        reviewed = REVIEWED.get(path, {})
        uses = Counter()

        def tell(at, rule, message):
            errors.append((path, code.count("\n", 0, at) + 1, rule, message))

        for found in WORD.finditer(code):
            word = found[0]
            if word == "MouseOverTarget" and path == TARGETS and any(m.start() <= found.start() < m.end() for m in ONLY_READ.finditer(code)):
                pass
            elif word == "ITargetManager" and path in HANDED and sum(1 for w in WORD.finditer(code) if w[0] == word) == HANDED[path]:
                pass
            elif word in NAME_OF:
                tell(found.start(), "NAME", f"{word}: {NAME_OF[word]}")
            elif word in TYPE_OF and TYPE_FOR.get(word) in reviewed:
                pass
            elif word in TYPE_OF:
                tell(found.start(), "TYPE", f"{word}: {TYPE_OF[word]}")
            elif start := next((s for s in TYPE_STARTS if word.startswith(s)), None):
                tell(found.start(), "TYPE", f"{word}: {TYPE_STARTS[start]}")
            elif word in WATCHED and word not in reviewed:
                tell(found.start(), "CALL", f"{word}: {SERVER}; only in the files of REVIEWED")
        for pattern, message in OPAQUE:
            for found in pattern.finditer(code):
                tell(found.start(), "NAME", message)
        if path not in GATEWAYS:
            for found in GAME.finditer(code):
                tell(found.start(), "ACCESS", f"{found[0]}: this file may not use the classes of the game")
        last = {}
        for found in [*POINTER_CALL.finditer(code), *POINTER_WRITE.finditer(code)]:
            name = found[1]
            uses[name] += 1
            last[name] = found.start()
            if name not in reviewed and name not in NAME_OF:
                tell(found.start(), "CALL", f"{name}: not reviewed; read what it does in the game, then add it to REVIEWED")
        for name in WATCHED & set(reviewed):
            uses[name] = sum(1 for found in WORD.finditer(code) if found[0] == name)
        for name, (count, _) in reviewed.items():
            if uses[name] != count:
                tell(last.get(name, 0), "CALL", f"{name}: used {uses[name]} time(s), {count} reviewed; look at the change, then correct REVIEWED")
    errors += [(path, 1, "ACCESS", "this file of the script no longer exists") for path in sorted(GATEWAYS | set(REVIEWED)) if path not in files]
    return sorted(set(errors))


def working():
    files = (p for p in (ROOT / SOURCES).rglob("*.cs") if not {"bin", "obj"} & set(p.relative_to(ROOT).parts))
    return {p.relative_to(ROOT).as_posix(): p.read_text(encoding="utf-8-sig") for p in files}


def staged():
    """What the commit will hold, not what the folder holds."""
    def git(*arguments, **more):
        return subprocess.run(["git", *arguments], cwd=ROOT, check=True, capture_output=True, **more).stdout

    paths = [p for p in git("ls-files", "-z", "--cached", "--", SOURCES).decode("utf-8").split("\0") if p.lower().endswith(".cs")]
    data = git("cat-file", "--batch", input="".join(f":{p}\n" for p in paths).encode("utf-8"))
    files, at = {}, 0
    for path in paths:
        end = data.index(b"\n", at)
        size = int(data[at:end].split()[-1])
        files[path] = data[end + 1:end + 1 + size].decode("utf-8-sig")
        at = end + size + 2
    return files


def show_catalogue():
    for title, groups in (("Members", NAMES), ("Classes", TYPES)):
        print(f"\n{title} never used")
        for reason, words in groups.items():
            print(f"  {reason}\n    {' '.join(words.split())}")
    print("\nCalls reviewed")
    for path, members in REVIEWED.items():
        print(f"  {path}")
        for name, (count, reason) in members.items():
            print(f"    {name} x{count}: {reason}")


def main(arguments):
    for stream in (sys.stdout, sys.stderr):
        stream.reconfigure(encoding="utf-8")
    if arguments == ["--list"]:
        show_catalogue()
        return 0
    if arguments not in ([], ["--staged"]):
        print(__doc__, file=sys.stderr)
        return 2
    files = staged() if arguments else working()
    errors = check(files)
    for path, line, rule, message in errors:
        print(f"{path}:{line}: [{rule}] {message}", file=sys.stderr)
    if errors:
        print(f"\n{len(errors)} call(s) refused: they could reach a server. See docs/APPELS_SERVEUR.md.", file=sys.stderr)
        return 1
    print(f"No unreviewed server call in {len(files)} files.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

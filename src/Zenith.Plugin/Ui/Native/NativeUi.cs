using Zenith.Core.Overview;
using Zenith.Core.Localization;
using Dalamud.Plugin;
using KamiToolKit;

namespace Zenith.Ui.Native;

/// <summary>What the native window shows and where its section links lead (spec F28).</summary>
internal sealed record NativeSources(
    Func<Recap> Recap,
    Func<string, string> SectionTitle,
    Func<int?, string> ExpansionName,
    OutfitView Outfits,
    IReadOnlyList<CollectibleTab> Tabs,
    UiContext Ui,
    Action<string> ShowInImGui,
    Action PruneWishlist,
    Func<uint, ItemFacts> ItemFacts,
    Func<uint, bool> OrnamentOwned,
    Func<uint, uint> SpellAction)
{
    /// <summary>F93.</summary>
    public required EpicProgress Epic { get; init; }

    /// <summary>F92.</summary>
    public required SpoilerGuard Spoilers { get; init; }

    /// <summary>F182.</summary>
    public required RaidOverview Raids { get; init; }

    /// <summary>F203.</summary>
    public required LootOverview Loots { get; init; }

    /// <summary>R-2301: who sells an item, and for what; null while the merchants are being read.</summary>
    public Func<uint, IReadOnlyList<ShopOffer>?> Offers { get; init; } = _ => null;

    /// <summary>R-2318.</summary>
    public Func<bool> EscapeHeld { get; init; } = () => false;

    /// <summary>R-2313.</summary>
    public Services.OriginSearch? Origins { get; init; }

    public Dalamud.Plugin.Services.IPluginLog? Log { get; init; }

    /// <summary>R-1930: the ContentFinderCondition row of the duty the character is in, 0 for none.</summary>
    public Func<uint> DutyHere { get; init; } = () => 0;

    /// <summary>R-1930: false on a loading screen.</summary>
    public Func<bool> Settled { get; init; } = () => false;

    /// <summary>R-2382: the views of the character are made.</summary>
    public Func<bool> Prepared { get; init; } = () => false;

    /// <summary>F229.</summary>
    public Services.KeyboardShortcut? Shortcut { get; init; }

    /// <summary>F183.</summary>
    public required StandingOverview Standings { get; init; }

    /// <summary>F198.</summary>
    public required VistaOverview Vistas { get; init; }

    /// <summary>F197.</summary>
    public required CurrentOverview Currents { get; init; }

    /// <summary>F196.</summary>
    public required LogOverview Logs { get; init; }

    /// <summary>F193.</summary>
    public required JobOverview Jobs { get; init; }

    /// <summary>F192.</summary>
    public required EventOverview Events { get; init; }

    /// <summary>F219.</summary>
    public required LogbookOverview Logbook { get; init; }

    /// <summary>R-2090: the TerritoryType row where the character is, 0 for none.</summary>
    public Func<uint> ZoneHere { get; init; } = () => 0;

    /// <summary>R-2140: nothing that a window would disturb.</summary>
    public Func<bool> Calm { get; init; } = () => false;

    /// <summary>F189.</summary>
    public required MissingFinder Missing { get; init; }

    /// <summary>F39: the recommendations tab.</summary>
    public AdviceView? Advice { get; init; }

    public Func<uint, string> ItemName { get; init; } = id => $"#{id}";

    public Func<uint, uint> ItemIcon { get; init; } = _ => 0;

    /// <summary>R-565: a quest among those before and after it.</summary>
    public Func<uint, Core.Collectibles.ChainView?> Chain { get; init; } = _ => null;

    /// <summary>F58: the sheet of a quest.</summary>
    public Func<uint, Core.Collectibles.QuestCard?> QuestCard { get; init; } = _ => null;

    /// <summary>R-693: a page of the details window, its title first.</summary>
    public Func<Core.Collectibles.InfoTarget, IReadOnlyList<Core.Collectibles.QuestInfoRow>> Details { get; init; } = _ => [];

    /// <summary>R-1090.</summary>
    public Func<uint, ItemProperties?> PropertiesOf { get; init; } = _ => null;

    /// <summary>R-725, R-770: where a page is shown; null for nowhere.</summary>
    public Func<Core.Collectibles.InfoTarget, WishLink?> TabOf { get; init; } = _ => null;

    /// <summary>R-770: the top of a page.</summary>
    public Func<Core.Collectibles.InfoTarget, Core.Collectibles.InfoTitle?> Title { get; init; } = _ => null;

    /// <summary>R-1381: Ctrl, Alt or Shift is held.</summary>
    public Func<bool> ShowsIds { get; init; } = () => false;

    /// <summary>F174: the cards of the side contents, then what changes with them.</summary>
    public Func<IReadOnlyList<Core.Collectibles.SideCard>> SideContents { get; init; } = () => [];

    public Func<int> SideVersion { get; init; } = () => 0;

    /// <summary>R-1435: the orchestrion roll of a page, 0 for none.</summary>
    public Func<Core.Collectibles.InfoTarget, uint> RollOf { get; init; } = _ => 0;

    /// <summary>R-1622: the images of a portrait without frame, from the back to the front.</summary>
    public Func<Core.Collectibles.InfoTarget, IReadOnlyList<uint>> LayersOf { get; init; } = _ => [];

    /// <summary>R-1344.</summary>
    public Func<bool> HidesDescriptions { get; init; } = () => false;

    /// <summary>R-1339: what the game says of a page, null for nothing.</summary>
    public Func<Core.Collectibles.InfoTarget, Core.Collectibles.QuestInfoRow?> TextOf { get; init; } = _ => null;

    /// <summary>R-800: the card of a preview image, null for another image.</summary>
    public Func<uint, Core.Collectibles.CardFacts?> CardOf { get; init; } = _ => null;

    /// <summary>R-792: the recipe of an item, null for none.</summary>
    public Func<uint, Core.Collectibles.InfoTarget?> RecipeFor { get; init; } = _ => null;

    /// <summary>R-774: what stays above the buttons.</summary>
    public Func<Core.Collectibles.InfoTarget, IReadOnlyList<Core.Collectibles.QuestInfoRow>> Fixed { get; init; } = _ => [];

    /// <summary>R-772.</summary>

    /// <summary>R-736: the page that really shows a target.</summary>
    public Func<Core.Collectibles.InfoTarget, Core.Collectibles.InfoTarget> PageOf { get; init; } = page => page;

    /// <summary>R-740: the category buttons of a page.</summary>
    public Func<Core.Collectibles.InfoTarget, IReadOnlyList<Core.Collectibles.InfoButton>> ButtonsOf { get; init; } = _ => [];

    /// <summary>R-626.</summary>
    public Action<Core.Collectibles.QuestPlace> ShowOnMap { get; init; } = _ => { };

    /// <summary>R-2340: those of a Map row.</summary>
    public Func<uint, IReadOnlyList<Core.Collectibles.MapAetheryte>> AetherytesOf { get; init; } = _ => [];

    /// <summary>R-2341: by aetheryte, from where the player is; the game counts them at each call.</summary>
    public Func<IReadOnlyDictionary<uint, uint>> Fares { get; init; } = () => new Dictionary<uint, uint>();

    /// <summary>The zone of the player.</summary>
    public Func<uint> Territory { get; init; } = () => 0;

    /// <summary>R-2390: the icon of the plugin.</summary>
    public Func<Task<Dalamud.Interface.Textures.TextureWraps.IDalamudTextureWrap>>? OwnIcon { get; init; }

    /// <summary>R-1191: the image of a Map row, to be disposed of.</summary>
    public Func<uint, Task<Dalamud.Interface.Textures.TextureWraps.IDalamudTextureWrap>?> MapImage { get; init; } = _ => null;

    /// <summary>Changes with what the character has unlocked.</summary>
    public Func<int> UnlockVersion { get; init; } = () => 0;

    /// <summary>R-711: changes with the inventory.</summary>
    public Func<int> StockVersion { get; init; } = () => 0;

    /// <summary>R-1137.</summary>
    public Func<Core.Collectibles.InfoTarget, int> HoursOf { get; init; } = _ => 0;

    /// <summary>R-1685: where the notices of the game are.</summary>
    public Func<(System.Numerics.Vector2 Position, System.Numerics.Vector2 Size)?> NoticePlace { get; init; } = () => null;

    /// <summary>F40: the notifications, for their test buttons.</summary>
    public Services.Notifier? Notifier { get; init; }
}

/// <summary>
/// Spec F28, R-97: the native window, built with KamiToolKit, in parallel with the ImGui window.
/// The only type outside this namespace that the plugin uses for it; it exposes no KamiToolKit type.
/// </summary>
internal sealed class NativeUi(NativeSources sources, SheetLanguage<NativeSources> language) : IAsyncDisposable
{
    /// <summary>R-1141: what the three side windows show.</summary>
    private abstract record SidePage;

    private sealed record QuestSide(uint Quest) : SidePage;

    private sealed record StagesSide(CollectibleTab Tab, Core.Collectibles.RelicLine Line) : SidePage;

    private sealed record DetailsSide(Core.Collectibles.InfoTarget Page) : SidePage;

    private readonly PageHistory<SidePage> history = new();

    /// <summary>R-2456: asked before a window opens; tells the player why it does not.</summary>
    public Func<bool> Refuses { get; init; } = () => false;

    /// <summary>What is open already stays, and is still used.</summary>
    private bool Refused() => addon?.IsOpen != true && SideWindow() is null && Refuses();

    private Navigation Back => new(() => history.CanGoBack, GoBack);

    /// <summary>From a list: the way back starts again.</summary>
    private void Open(SidePage page)
    {
        if (Refused())
        {
            return;
        }

        CloseQuestion();
        history.Restart(page);
        Present(page, true);
    }

    private void Present(SidePage page, bool again)
    {
        switch (page)
        {
            case QuestSide quest: ShowChain(quest.Quest); break;
            case StagesSide relic: ShowStages(relic.Tab, relic.Line); break;
            case DetailsSide target: ShowDetails(target.Page, again); break;
        }
    }

    /// <summary>R-1141: another page from a side window; the main window shows its line (R-725, R-770).</summary>
    private void FollowPage(Core.Collectibles.InfoTarget to)
    {
        var page = sources.PageOf(to);
        history.Follow(new DetailsSide(page));
        ShowDetails(page, false);
        ShowLine(page);
    }

    private void FollowQuest(uint quest)
    {
        history.Follow(new QuestSide(quest));
        ShowChain(quest);
    }

    private void GoBack()
    {
        switch (history.Back())
        {
            case DetailsSide { Page: var page } before:
                Present(before, false);
                ShowLine(page);
                break;
            case QuestSide { Quest: var quest } before:
                if (chain?.IsOpen != true)
                {
                    ShowQuestLine(quest);
                }

                Present(before, false);
                break;
            case { } before:
                Present(before, false);
                break;
        }
    }

    private CollectionAddon? addon;
    private readonly Dictionary<string, OptionsAddon> options = new(StringComparer.Ordinal);
    private PreviewAddon? preview;
    private ChainAddon? chain; // R-565
    private StagesAddon? stages; // R-670
    private DetailsAddon? details; // R-693
    private ChoiceAddon? question; // R-2471, R-2481
    private KamiToolKit.UI.Overlays.UiOverlay.OverlayController? overlay;
    private NotificationCard? card; // R-1683: a single one, whose content changes
    private bool ready;

    /// <summary>R-2072: nodes can be made.</summary>
    public bool IsReady => ready;

    public async Task InitializeAsync(IDalamudPluginInterface pluginInterface)
    {
        await KamiToolKitLibrary.InitializeAsync(pluginInterface, "Zenith");
        ItemMenu.Initialize(sources.ItemFacts); // R-326
        overlay = new KamiToolKit.UI.Overlays.UiOverlay.OverlayController(); // R-1680
        await overlay.EnableAsync();
        ready = true;
    }

    /// <summary>R-1680, R-1683: a card over the interface, after those that wait. Main thread only.</summary>
    public void ShowCard(Core.Notifications.Announcement notice)
    {
        if (!ready || overlay is null)
        {
            return;
        }

        if (card is null)
        {
            card = new NotificationCard((size, screen) => Core.Notifications.CardPlaces.At(sources.Ui.Config.CardPlace, size, screen, sources.NoticePlace()));
            overlay.AddNode(card);
        }

        card.Add(notice);
    }

    /// <summary>R-1710: at every update of the game.</summary>
    public void Tick()
    {
        if (ready)
        {
            ItemMenu.Tick();
            var config = sources.Ui.Config;
            if (sources.Settled()) // a loading screen tells nothing
            {
                allowed = presence.Allowed(config.Logbook, config.LogbookInDuties, sources.DutyHere() != 0);
                if (!allowed)
                {
                    logbook?.PutAway(config.Logbook && !byItself && !called); // R-2231: the player's own comes back after the duty
                }
            }

            if (visit.Moves(sources.DutyHere(), sources.Settled() && sources.Loots.Ready))
            {
                ShowLoot();
            }

            if (zones.Moves(sources.ZoneHere(), sources.Settled()) && logbook is { Exists: false, Rests: true } && !byItself && !called && allowed) // R-2101
            {
                OpenLogbook(logbook);
            }

            Watch();
        }
    }

    private readonly Core.Collectibles.DutyVisit visit = new();
    private readonly Core.Collectibles.DutyVisit zones = new(); // the same, of the zones
    private LogbookAddon? logbook; // F203, F219
    private readonly Core.Collectibles.LogbookPresence presence = new(); // F234
    private bool allowed;
    private bool byItself; // for a loot: it goes away with it
    private bool called; // R-2140: opened for something that became possible, it does not come back with the next zone
    private readonly Core.Collectibles.ReadyWatch watch = new();
    private long watched;

    /// <summary>R-2140: what happens in a fight or in a duty is told after it.</summary>
    private void Watch()
    {
        var (config, now) = (sources.Ui.Config, Environment.TickCount64);
        if (!allowed || now - watched < 2000 || config.LogbookCalls == Core.Collectibles.LogbookCalls.None || !sources.Settled() || !sources.Prepared() || !sources.Calm() || sources.ZoneHere() is not (not 0 and var zone))
        {
            return;
        }

        watched = now;
        if (sources.Logbook.Ready(zone, HashCode.Combine(sources.UnlockVersion(), sources.Ui.WishlistVersion), config.LogbookHidden, config.Reminders ? ~config.RemindersHidden : Core.Collectibles.ReminderKinds.None) is not { } possible
            || !watch.Next(zone, possible, config.LogbookCalls))
        {
            return;
        }

        var window = Logbook();
        if (window.Exists)
        {
            window.Stay();
            return;
        }

        called |= !window.Rests;
        OpenLogbook(window);
    }

    /// <summary>R-1930, R-1933: closed by the player, the window stays so until another duty.</summary>
    private void ShowLoot()
    {
        if (allowed && sources.Loots.Find(visit.Current) is { } place && Core.Collectibles.DutyLoots.Opens(sources.Ui.Config.LootWindow, sources.Loots.Sections(place)))
        {
            var window = Logbook();
            if (!window.Exists)
            {
                byItself |= !window.Rests || called; // asked for before, it stays after the duty
                OpenLogbook(window);
            }
        }
        else if (byItself && logbook is not null)
        {
            (byItself, called, logbook.Rests) = (false, false, false);
            if (logbook.Exists)
            {
                logbook.Close();
            }
        }
    }

    private LogbookAddon Logbook() => logbook ??= new LogbookAddon(sources, page => Open(new DetailsSide(sources.PageOf(page))), quest => Open(new QuestSide(quest)), () => Window()?.ShowSettings(logbook: true))
    {
        InternalName = "ZenithNativeLogbook",
        Title = L.T(Core.Localization.Text.LogbookTitle),
        Subtitle = string.Empty, // R-383
        RememberClosePosition = false, // R-1934
        OpenWindowSoundEffectId = 0, // it may open by itself
    };

    private static void OpenLogbook(LogbookAddon window)
    {
        window.Rests = false; // once: a duty and a zone may be entered together
        window.Prepare();
        window.Open();
    }

    /// <summary>R-2090.</summary>
    public void ToggleLogbook()
    {
        if (!ready || !sources.Ui.Config.Logbook)
        {
            return;
        }

        (byItself, called) = (false, false);
        var window = Logbook();
        presence.Ask(!window.Exists); // R-2231
        if (window.Exists)
        {
            window.Close();
        }
        else
        {
            OpenLogbook(window);
        }
    }

    /// <summary>R-451: "/zenith" opens or closes the window. Ignored until the toolkit is initialized.</summary>
    public void Toggle()
    {
        if (!Refused() && Window() is { } window)
        {
            window.Toggle();
        }
    }

    /// <summary>R-451, R-452: "/zenith config" and Dalamud's settings button open the settings.</summary>
    public void OpenSettings()
    {
        if (!Refused())
        {
            Window()?.ShowSettings();
        }
    }

    private CollectionAddon? Window()
    {
        if (!ready)
        {
            return null;
        }

        return addon ??= new CollectionAddon(sources, ToggleOptions, CloseOptions, new PreviewLinks(ShowPreview, HoverPreview, quest => Open(new QuestSide(quest)), (tab, line) => Open(new StagesSide(tab, line)), page => Open(new DetailsSide(sources.PageOf(page)))), FollowMain)
        {
            InternalName = "ZenithNative",
            Title = "Zenith",
            Subtitle = string.Empty, // R-383: not the plugin name a second time
            Size = CollectionAddon.WindowSize,
            Logbook = ToggleLogbook, LogbookOpen = () => logbook is { Exists: true }, // R-2090
        };
    }

    /// <summary>R-278, R-287: the advanced options of a section, behind its gear button (one small window per section).</summary>
    private void ToggleOptions(string section, Func<SectionOptions> make)
    {
        if (!ready)
        {
            return; // the plugin is stopping
        }

        if (!options.TryGetValue(section, out var window))
        {
            var model = make();
            window = new OptionsAddon(model, sources.Ui)
            {
                InternalName = $"ZenithNativeOptions{section}",
                Title = model.Caption ?? L.T(Core.Localization.Text.Options).TrimEnd('…'),
                Subtitle = model.Title,
                Size = new System.Numerics.Vector2(OptionsAddon.WidthFor(model), OptionsAddon.HeightFor(model)),
                RememberClosePosition = false, // R-335: docked at each opening
            };
            options[section] = window;
        }

        if (!window.IsOpen)
        {
            foreach (var other in options.Values.Where(w => w.IsOpen))
            {
                other.Close(); // R-551: one at a time, they open at the same place
            }

            CloseSide(); // R-671
            window.Dock = Docked(window.Size); // R-335
        }

        window.Toggle();
    }

    /// <summary>R-335: next to the main window, on the side with room; null when it is closed.</summary>
    private System.Numerics.Vector2? Docked(System.Numerics.Vector2 size)
    {
        if (addon?.Frame is not { } frame)
        {
            return null;
        }

        var screen = Dalamud.Bindings.ImGui.ImGui.GetMainViewport().Size;
        var scale = frame.Size.X / Math.Max(1f, addon.Size.X);
        return WindowDock.Place(frame.Position, frame.Size, size * scale, screen);
    }

    /// <summary>R-1692: next to the main window; without it, where the sheet it takes the place of is, else in the middle.</summary>
    private System.Numerics.Vector2 PlaceOfSheet(System.Numerics.Vector2 size)
        => Docked(size) ?? details?.Frame?.Position ?? chain?.Place ?? stages?.Place ?? WindowDock.Centre(size, Dalamud.Bindings.ImGui.ImGui.GetMainViewport().Size);

    /// <summary>R-2443: the page of a line of a tab.</summary>
    public void OpenSheet(Core.Collectibles.InfoTarget page) => Open(new DetailsSide(sources.PageOf(page)));

    /// <summary>R-2471: asks which sheet to open, that of a piece or that of its glamour. Main thread only.</summary>
    public void AskGlamour(uint piece, uint glamour, Action<uint> open)
    {
        ChoiceLine Of(Core.Localization.Text label, uint item) => new(label, sources.ItemName(item), sources.ItemIcon(item), () => open(item), item);
        Ask(L.T(Core.Localization.Text.GlamourTitle), [Of(Core.Localization.Text.GlamourPiece, piece), Of(Core.Localization.Text.GlamourLook, glamour)]);
    }

    /// <summary>R-2471, R-2481: asks what to open, in a small window under the mouse. Main thread only.</summary>
    public void Ask(string title, IReadOnlyList<ChoiceLine> choices)
    {
        if (!ready || Refused())
        {
            return;
        }

        question ??= new ChoiceAddon
        {
            InternalName = "ZenithNativeChoice",
            Title = title,
            Subtitle = string.Empty, // R-383
            Size = ChoiceAddon.SizeOf(choices.Count),
            RememberClosePosition = false,
        };
        question.Show(title, choices);
        var screen = Dalamud.Bindings.ImGui.ImGui.GetMainViewport();
        question.Dock = WindowDock.Under(Dalamud.Bindings.ImGui.ImGui.GetMousePos() - screen.Pos, question.Size, screen.Size);
        if (!question.IsOpen)
        {
            question.Open();
        }
    }

    private void CloseQuestion()
    {
        if (question?.IsOpen == true)
        {
            question.Close();
        }
    }

    /// <summary>R-1690: the sheet of an item, of an outfit or of a quest, without opening the main window. Main thread only.</summary>
    /// <returns>False when nothing has this number.</returns>
    public bool OpenSheet(uint id)
    {
        if (!ready)
        {
            return true; // nothing can be told yet
        }

        var outfit = new Core.Collectibles.InfoTarget(Core.Collectibles.InfoKind.Outfit, id);
        if (sources.ButtonsOf(outfit).Count > 0)
        {
            Open(new DetailsSide(outfit));
        }
        else if (sources.ItemFacts(id).Known)
        {
            Open(new DetailsSide(sources.PageOf(new Core.Collectibles.InfoTarget(Core.Collectibles.InfoKind.Item, id))));
        }
        else if (!sources.Spoilers.HidesQuest(id) && (sources.Chain(id) is not null || sources.QuestCard(id) is not null))
        {
            Open(new QuestSide(id));
        }
        else
        {
            return false;
        }

        return true;
    }

    /// <summary>R-356: a portrait frame in the preview window, opened next to the main window when closed.</summary>
    private void ShowPreview(uint icon, string name)
    {
        if (!ready)
        {
            return; // the plugin is stopping
        }

        if (details is { IsOpen: true, Pictured: true } && details.Picture == icon) // R-1328: already in the page
        {
            if (preview?.IsOpen == true)
            {
                preview.Close();
            }

            return;
        }

        preview ??= new PreviewAddon
        {
            InternalName = "ZenithNativePreview",
            Title = L.T(Core.Localization.Text.NativePreview),
            Subtitle = string.Empty, // R-383
            Size = PreviewAddon.WindowSize,
            RememberClosePosition = false,
        };
        preview.Show(icon, name, sources.CardOf(icon));
        var beside = SideWindow();
        if (!preview.IsOpen)
        {
            preview.Dock = PlaceOfPreview();
            preview.Open();
        }
        else if (previewBeside != beside)
        {
            preview.Dock = PlaceOfPreview();
        }

        previewBeside = beside;
    }

    private KamiToolKit.Core.Primitives.NativeAddon? previewBeside; // the window it was put next to

    /// <summary>R-671: the window that is next to the main one, null for none.</summary>
    private KamiToolKit.Core.Primitives.NativeAddon? SideWindow() => details?.IsOpen == true ? details : chain?.IsOpen == true ? chain : stages?.IsOpen == true ? stages : options.Values.FirstOrDefault(w => w.IsOpen);

    /// <summary>R-1312: the preview is beyond the window that is next to the main one.</summary>
    private System.Numerics.Vector2? PlaceOfPreview(KamiToolKit.Core.Primitives.NativeAddon? opening = null)
    {
        if (preview is null || addon?.Frame is not { } frame)
        {
            return null;
        }

        if ((opening ?? SideWindow()) is not { } side || Docked(side.Size) is not { } at)
        {
            return Docked(preview.Size);
        }

        var scale = frame.Size.X / Math.Max(1f, addon.Size.X);
        return WindowDock.Beyond(frame.Position, frame.Size, at, side.Size * scale, preview.Size * scale, Dalamud.Bindings.ImGui.ImGui.GetMainViewport().Size);
    }

    private KamiToolKit.Core.Primitives.NativeAddon? sheet; // the last one shown

    /// <summary>R-1446: a window that gives its place to the other one is not the end of the reading.</summary>
    private void SheetClosed(KamiToolKit.Core.Primitives.NativeAddon? closed)
    {
        if (ReferenceEquals(closed, sheet))
        {
            language.Reset();
        }
    }

    /// <summary>R-565: the chain of a quest, next to the main window; it takes the place of the filters.</summary>
    private void ShowChain(uint quest)
    {
        if (!ready)
        {
            return; // the plugin is stopping
        }

        chain ??= new ChainAddon(sources, language, OpenInMain, FollowQuest, Back)
        {
            InternalName = "ZenithNativeChain",
            Title = L.T(Core.Localization.Text.ChainTitle),
            Subtitle = string.Empty, // R-383
            Size = ChainAddon.WindowSize,
            RememberClosePosition = false,
            Closed = () => SheetClosed(chain),
        };
        sheet = chain;
        chain.Show(quest);
        if (!chain.IsOpen)
        {
            foreach (var window in options.Values.Where(w => w.IsOpen))
            {
                window.Close();
            }

            var place = PlaceOfSheet(chain.Size);
            CloseSide(); // R-671
            chain.Dock = place;
            chain.Open();
        }
    }

    /// <summary>R-670, R-671: the stages of a relic, next to the main window, in the place of the filters or of a quest.</summary>
    private void ShowStages(CollectibleTab tab, Core.Collectibles.RelicLine line)
    {
        if (!ready)
        {
            return; // the plugin is stopping
        }

        stages ??= new StagesAddon(sources, OpenInMain, FollowFromStages, Back)
        {
            InternalName = "ZenithNativeStages",
            Title = L.T(Core.Localization.Text.StagesTitle),
            Subtitle = string.Empty, // R-383
            Size = StagesAddon.SizeFor(sources.Tabs),
            RememberClosePosition = false,
        };
        stages.Show(tab, line);
        if (!stages.IsOpen)
        {
            foreach (var window in options.Values.Where(w => w.IsOpen))
            {
                window.Close();
            }

            var place = PlaceOfSheet(stages.Size);
            CloseSide();
            stages.Dock = place;
            stages.Open();
        }
    }

    /// <summary>R-694: a quest that gives an item: its line, then its chain in the place of the details.</summary>
    private void ShowQuest(uint id)
    {
        // R-1202: a quest out of the journal has no line, and the main window may be closed; its sheet is there all the same.
        var quest = ShowQuestLine(id) ?? QuestTab.QuestLine?.Invoke(id)?.Id ?? (sources.Spoilers.HidesQuest(id) ? 0 : id);
        if (quest != 0 && (sources.Chain(quest) is not null || sources.QuestCard(quest) is not null))
        {
            FollowQuest(quest);
        }
    }

    private CollectibleTab QuestTab => sources.Tabs.First(t => t.Kind == Core.Collectibles.CollectibleKind.Quest);

    /// <summary>The line of a quest in its tab, null when it has none.</summary>
    private uint? ShowQuestLine(uint id)
    {
        if (addon?.IsOpen != true || QuestTab.QuestLine?.Invoke(id) is not { } quest)
        {
            return null;
        }

        OpenInMain(new WishLink(Sections.Of(Core.Collectibles.CollectibleKind.Quest), 0, quest.Name) { Item = quest.Id });
        return quest.Id;
    }

    /// <summary>R-1082: a stage in the details window; the main window keeps its line.</summary>
    private void FollowFromStages(Core.Collectibles.InfoTarget to)
    {
        var page = sources.PageOf(to);
        history.Follow(new DetailsSide(page));
        ShowDetails(page, false);
    }

    private bool keepDetails; // R-725: while the main window changes tab for them

    /// <summary>R-725, R-770: what a page shows, in its tab, next to it.</summary>
    private void ShowLine(Core.Collectibles.InfoTarget page)
    {
        if (sources.TabOf(page) is not { } link)
        {
            return;
        }

        keepDetails = true;
        try
        {
            OpenInMain(link);
        }
        finally
        {
            keepDetails = false;
        }
    }

    /// <summary>R-693: a page of the details, with the same rules as <see cref="ShowStages"/>.</summary>
    /// <param name="again">Opened from a list.</param>
    private void ShowDetails(Core.Collectibles.InfoTarget page, bool again)
    {
        if (!ready)
        {
            return; // the plugin is stopping
        }

        details ??= new DetailsAddon(sources, language, OpenInMain, ShowQuest, FollowPage, Back)
        {
            InternalName = "ZenithNativeDetails",
            Title = L.T(Core.Localization.Text.InfoTitle),
            Subtitle = string.Empty, // R-383
            Size = ChainAddon.WindowSize,
            RememberClosePosition = false,
            Resized = KeepSide,
            Closed = () => SheetClosed(details),
        };
        sheet = details;
        details.Show(page, again);
        if (details.Pictured && preview?.IsOpen == true)
        {
            preview.Close(); // R-1328
        }

        if (!details.IsOpen)
        {
            foreach (var window in options.Values.Where(w => w.IsOpen))
            {
                window.Close();
            }

            var place = PlaceOfSheet(details.Size);
            CloseSide();
            details.Dock = place;
            details.Open();
            if (preview?.IsOpen == true)
            {
                preview.Dock = PlaceOfPreview(details);
                previewBeside = details;
            }
        }
    }

    /// <summary>R-1335: at the left of the main window, its right side stays against it.</summary>
    private void KeepSide()
    {
        if (details?.Frame is { } own && addon?.Frame is { } main && own.Position.X < main.Position.X)
        {
            details.Dock = Docked(details.Size);
        }

        if (preview?.IsOpen == true)
        {
            preview.Dock = PlaceOfPreview();
        }
    }

    /// <summary>R-671: the quest, stages and details windows share one place.</summary>
    private void CloseSide()
    {
        if (chain?.IsOpen == true)
        {
            chain.Close();
        }

        if (stages?.IsOpen == true)
        {
            stages.Close();
        }

        if (details?.IsOpen == true && !keepDetails)
        {
            details.Close();
        }
    }

    /// <summary>R-623: a content or a reward in its tab.</summary>
    private void OpenInMain(WishLink link)
    {
        if (link is { Section: Sections.Outfit, SetId: not 0, KeepsDetails: false }) // R-1464
        {
            FollowPage(new Core.Collectibles.InfoTarget(Core.Collectibles.InfoKind.Outfit, link.SetId));
            return;
        }

        if (addon?.IsOpen == true)
        {
            addon.Open(InClient(link));
        }
    }

    /// <summary>R-1446: the search of the main window has the name of the client.</summary>
    private WishLink InClient(WishLink link)
        => !language.IsClient && link.Item != 0 && sources.Tabs.FirstOrDefault(t => t.Section == link.Section) is { } tab && tab.View.Entries.FirstOrDefault(e => e.Item.Id == link.Item) is { } line
            ? link with { Search = tab.NameOf(line.Item) } : link;

    /// <summary>R-363: an open preview window shows the hovered line.</summary>
    private void HoverPreview(uint icon, string name)
    {
        if (preview?.IsOpen == true)
        {
            preview.Show(icon, name, sources.CardOf(icon));
        }
    }

    /// <summary>R-363: the preview window stays against the main window when it moves.</summary>
    private void FollowMain()
    {
        if (preview?.IsOpen == true)
        {
            preview.Dock = PlaceOfPreview();
        }

        if (chain?.IsOpen == true)
        {
            chain.Dock = Docked(chain.Size);
        }

        if (stages?.IsOpen == true)
        {
            stages.Dock = Docked(stages.Size);
        }

        if (details?.IsOpen == true)
        {
            details.Dock = Docked(details.Size);
        }

        foreach (var window in options.Values.Where(w => w.IsOpen))
        {
            window.Dock = Docked(window.Size); // R-381
        }
    }

    /// <summary>R-335, R-356: the filters and preview windows belong to the page they were opened from.</summary>
    private void CloseOptions()
    {
        foreach (var window in options.Values.Where(w => w.IsOpen))
        {
            window.Close();
        }

        if (preview?.IsOpen == true)
        {
            preview.Close(); // R-356
        }

        CloseSide(); // R-671
    }

    public async ValueTask DisposeAsync()
    {
        var started = ready;
        ready = false; // first: a window takes several frames to close, and a click must not make another one
        if (addon is not null)
        {
            await addon.DisposeAsync();
            addon = null;
        }

        foreach (var window in options.Values.ToList())
        {
            await window.DisposeAsync();
        }

        options.Clear();
        if (logbook is not null)
        {
            await logbook.DisposeAsync();
            logbook = null;
        }

        card = null;
        if (overlay is not null)
        {
            await overlay.DisposeAsync(); // also disposes the card
            overlay = null;
        }

        if (question is not null)
        {
            await question.DisposeAsync();
            question = null;
        }

        if (preview is not null)
        {
            await preview.DisposeAsync();
            preview = null;
        }

        if (chain is not null)
        {
            await chain.DisposeAsync();
            chain = null;
        }

        if (stages is not null)
        {
            await stages.DisposeAsync();
            stages = null;
        }

        if (details is not null)
        {
            await details.DisposeAsync();
            details = null;
        }

        if (started)
        {
            ItemMenu.Dispose();
            await KamiToolKitLibrary.DisposeAsync();
        }
    }
}

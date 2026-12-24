using System.Globalization;
using System.Numerics;
using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Outfits;
using CollectionTracker.Core.Notifications;
using CollectionTracker.Core.Overview;
using CollectionTracker.Core.Search;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces.Nodes;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;

namespace CollectionTracker.Ui.Native;

/// <summary>R-612.</summary>
internal static class QuestLinks
{
    /// <summary>The quest in its tab, then its chain: changing tab closes the side windows.</summary>
    public static void Show(NativeSources sources, RawCollectible quest, Action<WishLink> open, PreviewLinks preview)
    {
        open(new WishLink(sources.Tabs.First(t => t.Kind == CollectibleKind.Quest).Section, 0, quest.Name) { Item = quest.Id });
        preview.Chain(quest.Id);
    }
}

/// <summary>Spec R-356, R-363, R-364: the preview window, opened by a click, followed by the hover once open.</summary>
internal sealed record PreviewLinks(Action<uint, string> Show, Action<uint, string> Hover, Action<uint> Chain, Action<CollectibleTab, RelicLine> Stages, Action<InfoTarget> Details)
{
    public static bool Has(CollectibleKind kind) => kind is CollectibleKind.PortraitFrame or CollectibleKind.TripleTriadCard;

    /// <summary>The frame image (its icon), or the card image (87000 + row); 0 for none.</summary>
    public static uint IconOf(CollectibleKind kind, ItemRow row) => kind switch
    {
        CollectibleKind.PortraitFrame => row.Icon,
        CollectibleKind.TripleTriadCard when row.Id != 0 => PreviewAddon.FirstCard + row.Id,
        _ => 0,
    };
}

/// <summary>R-490, R-493: the look of every progress bar.</summary>
internal sealed record BarLook(BarShape Shape, Vector4 Color, Vector4 Back, Vector4 Filter);

/// <summary>Spec R-384, R-493: the chosen look of the bars and the game's title font for totals.</summary>
internal static class NativeBars
{
    /// <summary>Read from the configuration at each update of the main window.</summary>
    public static BarLook Current { get; private set; } = new(BarShape.Flat, Configuration.DefaultBarColor, Configuration.DefaultBarBackColor, Configuration.DefaultBarFilterColor);

    public static void Use(Configuration config)
    {
        var look = new BarLook(config.BarShape, config.BarColor, config.BarBackColor, config.BarFilterColor);
        if (look != Current)
        {
            Current = look;
        }
    }

    public static void CountStyle(TextNode text)
    {
        text.FontType = FontType.TrumpGothic;
        text.FontSize = 20;
        text.TextColor = Labels.White;
    }
}

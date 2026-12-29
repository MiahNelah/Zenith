using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text.ReadOnly;
using Zenith.Core.Collectibles;

namespace Zenith.Game;

/// <summary>
/// Spec F206, R-1962: writes in red, in the shops of the game, the names of what is to be collected and is missing.
/// Spec F207: in the dreamfitting, the sets are green once complete, red until then.
/// The only class that changes a window of the game, and only the colours of its texts: nothing is clicked, bought or sent.
/// </summary>
internal sealed unsafe class ShopTint : IDisposable
{
    private const ushort FirstComponent = 1000; // NodeType
    private const int Deepest = 8;
    private const uint Red = 0x7373F2; // BGR, that of the lists of the plugin
    private const uint Green = 0x73D973;
    private const uint Opaque = 0xFF000000;
    private const short More = 120;
    private const byte LessOthers = 50; // percent

    private const string Fitting = "FittingShop";

    /// <summary>Where something is bought or exchanged. A name the game does not have is never met.</summary>
    private static readonly string[] Shops =
    [
        "Shop", "ShopExchangeItem", "ShopExchangeCurrency", "ShopExchangeCoin", "InclusionShop", "GrandCompanyExchange", "FreeCompanyExchange",
        "FreeCompanyCreditShop", "FreeShop", "LotteryExchangeShop", "MerchantShop", Fitting,
    ];

    private readonly IAddonLifecycle windows;
    private readonly IPluginLog log;
    private readonly Func<bool> wanted;
    private readonly Func<int> version;
    private readonly Func<uint, bool> lacks;
    private readonly Func<IReadOnlyList<uint>, bool?> complete;
    private readonly Lazy<Task<ShopNames>> names;
    private readonly Lazy<Task<FittingSets>> sets;
    private readonly HashSet<nint> open = [];
    private readonly Dictionary<nint, Former> painted = [];
    private readonly Dictionary<(int Text, bool Fitting), (Tint Tint, bool Coloured)> known = [];
    private FittingSets? fitting; // in the window being read
    private int read;
    private bool failed;

    /// <param name="wanted">The setting.</param>
    /// <param name="version">Changes with what the character has.</param>
    /// <param name="items">Their names in the language of the game; read once, at the first shop.</param>
    /// <param name="complete">R-1970: whether the character has all these pieces, null when they are not followed.</param>
    /// <param name="sets">Read once, at the first dreamfitting.</param>
    public ShopTint(IAddonLifecycle windows, IPluginLog log, Func<bool> wanted, Func<int> version, Func<uint, bool> lacks, Func<IEnumerable<(uint Id, string Name)>> items,
        Func<IReadOnlyList<uint>, bool?> complete, Func<IEnumerable<FittingSet>> sets)
    {
        (this.windows, this.log, this.wanted, this.version, this.lacks, this.complete) = (windows, log, wanted, version, lacks, complete);
        names = new(() => Task.Run(() => new ShopNames(items())));
        this.sets = new(() => Task.Run(() => new FittingSets(sets())));
        windows.RegisterListener(AddonEvent.PreDraw, Shops, OnDraw);
        windows.RegisterListener(AddonEvent.PreFinalize, Shops, OnClose);
    }

    private enum Tint
    {
        None,
        Red,
        Green,
    }

    /// <summary>What a text was before.</summary>
    private sealed class Former(Tint tint, uint colour, short addRed, short addGreen, byte multiplyRed, byte multiplyGreen, byte multiplyBlue, bool mixed) // not a record: R-95 also refuses what the compiler would write
    {
        public Tint Tint { get; } = tint;

        public uint Colour { get; } = colour;

        public short AddRed { get; } = addRed;

        public short AddGreen { get; } = addGreen;

        public byte MultiplyRed { get; } = multiplyRed;

        public byte MultiplyGreen { get; } = multiplyGreen;

        public byte MultiplyBlue { get; } = multiplyBlue;

        public bool Mixed { get; } = mixed;
    }

    /// <summary>On the game's thread: the shops that are open have their colours back.</summary>
    public void Dispose()
    {
        windows.UnregisterListener(OnDraw);
        windows.UnregisterListener(OnClose);
        foreach (var window in open)
        {
            Walk(&((AtkUnitBase*)window)->UldManager, null, 0);
        }

        open.Clear();
        painted.Clear();
    }

    private void OnClose(AddonEvent type, AddonArgs args)
    {
        open.Remove(args.Addon.Address);
        if (open.Count == 0)
        {
            painted.Clear(); // the nodes are gone with their window
        }
    }

    private void OnDraw(AddonEvent type, AddonArgs args)
    {
        var window = args.Addon.Address;
        if (window == 0 || failed || (!wanted() && painted.Count == 0))
        {
            return;
        }

        try
        {
            open.Add(window);
            var now = version();
            if (now != read)
            {
                read = now;
                known.Clear();
            }

            var ready = wanted() && names.Value.IsCompletedSuccessfully ? names.Value.Result : null;
            fitting = null;
            if (ready is not null && args.AddonName == Fitting)
            {
                fitting = sets.Value.IsCompletedSuccessfully ? sets.Value.Result : null;
                ready = fitting is null ? null : ready; // both or none: a set may have the name of an item
            }

            Walk(&((AtkUnitBase*)window)->UldManager, ready, 0);
            if (ready is null && !wanted())
            {
                painted.Clear();
            }
        }
        catch (Exception e)
        {
            failed = true; // not at every frame
            log.Error(e, "The names of the shops are no longer coloured.");
        }
    }

    /// <param name="all">Null to give the colours back.</param>
    private void Walk(AtkUldManager* nodes, ShopNames? all, int depth)
    {
        if (nodes->NodeList == null || depth > Deepest)
        {
            return;
        }

        for (var i = 0; i < nodes->NodeListCount; i++)
        {
            var node = nodes->NodeList[i];
            if (node == null || (all is not null && !node->IsVisible()))
            {
                continue;
            }

            if ((ushort)node->Type >= FirstComponent)
            {
                var component = ((AtkComponentNode*)node)->Component;
                if (component != null)
                {
                    Walk(&component->UldManager, all, depth + 1);
                }
            }
            else if (node->Type == NodeType.Text)
            {
                Paint((AtkTextNode*)node, all);
            }
        }
    }

    private void Paint(AtkTextNode* node, ShopNames? all)
    {
        var (tint, coloured) = all is null ? (Tint.None, false) : Read(node->NodeText.AsSpan(), all);
        var former = painted.GetValueOrDefault((nint)node);
        if (former is not null && (tint != former.Tint || coloured != former.Mixed))
        {
            GiveBack(node, former);
            painted.Remove((nint)node);
            former = null;
        }

        if (tint == Tint.None)
        {
            return;
        }

        var current = node->TextColor;
        var mine = (current.RGBA & Opaque) | ColourOf(tint);
        if (former is null)
        {
            painted[(nint)node] = new Former(tint, current.RGBA, node->AddRed, node->AddGreen, node->MultiplyRed, node->MultiplyGreen, node->MultiplyBlue, coloured);
        }
        else if (!coloured && current.RGBA != mine)
        {
            painted[(nint)node] = new Former(tint, current.RGBA, former.AddRed, former.AddGreen, former.MultiplyRed, former.MultiplyGreen, former.MultiplyBlue, false); // the game wrote its own again
        }

        if (!coloured)
        {
            current.RGBA = mine;
            node->TextColor = current;
            return;
        }

        node->MultiplyBlue = LessOthers;
        if (tint == Tint.Red)
        {
            node->AddRed = More;
            node->MultiplyGreen = LessOthers;
        }
        else
        {
            node->AddGreen = More;
            node->MultiplyRed = LessOthers;
        }
    }

    private static uint ColourOf(Tint tint) => tint == Tint.Green ? Green : Red;

    /// <summary>Unless the game changed it since.</summary>
    private static void GiveBack(AtkTextNode* node, Former former)
    {
        if (former.Mixed)
        {
            node->AddRed = former.AddRed;
            node->AddGreen = former.AddGreen;
            node->MultiplyRed = former.MultiplyRed;
            node->MultiplyGreen = former.MultiplyGreen;
            node->MultiplyBlue = former.MultiplyBlue;
            return;
        }

        var current = node->TextColor;
        if ((current.RGBA & ~Opaque) == ColourOf(former.Tint))
        {
            current.RGBA = (current.RGBA & Opaque) | (former.Colour & ~Opaque);
            node->TextColor = current;
        }
    }

    private (Tint Tint, bool Coloured) Read(ReadOnlySpan<byte> text, ShopNames all)
    {
        if (text.IsEmpty)
        {
            return (Tint.None, false);
        }

        var key = (ShopNames.KeyOf(text), fitting is not null);
        if (!known.TryGetValue(key, out var seen))
        {
            known[key] = seen = (TintOf(new ReadOnlySeStringSpan(text).ExtractText(), all), ShopNames.HasColour(text));
        }

        return seen;
    }

    private Tint TintOf(string text, ShopNames all)
        => fitting?.Names(text) == true
            ? fitting.Complete(text, complete) switch { true => Tint.Green, false => Tint.Red, _ => Tint.None } // R-1970
            : all.Lacks(text, lacks) ? Tint.Red : Tint.None;
}

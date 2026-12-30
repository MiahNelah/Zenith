using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text.ReadOnly;
using Zenith.Core.Collectibles;

namespace Zenith.Game;

/// <summary>
/// Spec F206, F209: in the shops, the market and the loot windows of the game, a red star comes before the names of what is to be collected and is missing.
/// Spec F210: a green star, before what is already unlocked and the packs of cards that have nothing more to give.
/// Spec F207: in the dreamfitting, the sets have the green star once complete, the red star until then.
/// Spec F211: a yellow star, before what is wished, instead of the red one.
/// Spec F212: in the duty finder, the star of a duty tells whether it still gives something to collect.
/// Spec F215: in the crafting log, the same stars before the recipes and their ingredients.
/// R-2030: only the stars the player asks for; all of them in the dreamfitting (R-2420).
/// R-1962: the only class that changes a window of the game, and only by these symbols: names keep their letters and colours, nothing is clicked, bought or sent.
/// </summary>
internal sealed unsafe class ShopTint : IDisposable
{
    private const ushort FirstComponent = 1000; // NodeType
    private const int Deepest = 8;

    private const string Fitting = "FittingShop";

    /// <summary>R-2020: these name duties, and no item.</summary>
    private static readonly string[] Finders = ["ContentsFinder", "RaidFinder"];

    /// <summary>Where something is bought, exchanged, won (R-1980) or crafted (R-2050). A name the game does not have is never met.</summary>
    private static readonly string[] Shops =
    [
        "Shop", "ShopExchangeItem", "ShopExchangeCurrency", "ShopExchangeCoin", "InclusionShop", "GrandCompanyExchange", "FreeCompanyExchange",
        "FreeCompanyCreditShop", "FreeShop", "MerchantShop", Fitting,
        "TripleTriadCoinExchange", "SkyIslandExchange2", "CollectablesShop", "XBMShop", "XBMContentsItemShop",
        "ItemSearch", "ItemSearchResult",
        "NeedGreed", "JournalDetail", "JournalResult", "FateReward", "GoldSaucerReward", "WKSReward", "PVPMKSReward",
        "RecipeNote",
        .. Finders,
    ];

    private readonly IAddonLifecycle windows;
    private readonly IPluginLog log;
    private readonly Func<bool> wanted;
    private readonly Func<NameMark, NameMark> shown;
    private readonly Func<int> version;
    private readonly Func<uint, bool?> has;
    private readonly Func<IReadOnlyList<uint>, bool?> complete;
    private readonly Func<uint, bool?> holds;
    private readonly Func<uint, bool> wishes;
    private readonly Func<uint, bool> wished;
    private readonly Func<uint, NameMark> ofDuty;
    private readonly Lazy<Task<ShopNames>> names;
    private readonly Lazy<Task<ShopNames>> duties;
    private readonly Lazy<Task<FittingSets>> sets;
    private readonly HashSet<nint> open = [];
    private readonly Dictionary<nint, Rewritten> rewritten = [];
    private readonly Dictionary<(int Text, bool Fitting, bool Finder), NameMark> known = [];
    private FittingSets? fitting; // in the window being read
    private bool finder; // likewise
    private int read;
    private bool failed;

    /// <param name="wanted">One of the settings.</param>
    /// <param name="shown">R-2030: what is left of a mark with the settings.</param>
    /// <param name="version">Changes with what the character has and wishes.</param>
    /// <param name="items">Their names in the language of the game; read once, at the first shop.</param>
    /// <param name="complete">R-1970: whether the character has all these pieces, null when that is not known.</param>
    /// <param name="sets">Read once, at the first dreamfitting.</param>
    /// <param name="holds">R-2420: for the dreamfitting, whatever the settings.</param>
    /// <param name="wishes">Likewise.</param>
    /// <param name="wished">R-2010.</param>
    /// <param name="duties">Their names in the language of the game; read once, at the first duty finder.</param>
    /// <param name="ofDuty">R-2020.</param>
    public ShopTint(IAddonLifecycle windows, IPluginLog log, Func<bool> wanted, Func<NameMark, NameMark> shown, Func<int> version, Func<uint, bool?> has, Func<IEnumerable<(uint Id, string Name)>> items,
        Func<IReadOnlyList<uint>, bool?> complete, Func<IEnumerable<FittingSet>> sets, Func<uint, bool?> holds, Func<uint, bool> wishes, Func<uint, bool> wished,
        Func<IEnumerable<(uint Id, string Name)>> duties, Func<uint, NameMark> ofDuty)
    {
        (this.windows, this.log, this.wanted, this.shown, this.version, this.has, this.complete, this.wished, this.ofDuty) = (windows, log, wanted, shown, version, has, complete, wished, ofDuty);
        (this.holds, this.wishes) = (holds, wishes);
        names = new(() => Task.Run(() => new ShopNames(items())));
        this.duties = new(() => Task.Run(() => new ShopNames(duties())));
        this.sets = new(() => Task.Run(() => new FittingSets(sets())));
        windows.RegisterListener(AddonEvent.PreDraw, Shops, OnDraw);
        windows.RegisterListener(AddonEvent.PreFinalize, Shops, OnClose);
    }

    /// <summary>A name that has a symbol.</summary>
    private sealed class Rewritten(NameMark mark, byte[] original, byte[] mine, byte[] full)
    {
        public NameMark Mark { get; } = mark;

        public byte[] Original { get; } = original;

        public byte[] Mine { get; } = mine;

        /// <summary>Before the game cut it.</summary>
        public byte[] Full { get; } = full;
    }

    /// <summary>On the game's thread: the shops that are open have their names back.</summary>
    public void Dispose()
    {
        windows.UnregisterListener(OnDraw);
        windows.UnregisterListener(OnClose);
        foreach (var window in open)
        {
            Walk(&((AtkUnitBase*)window)->UldManager, null, 0);
        }

        open.Clear();
        rewritten.Clear();
    }

    private void OnClose(AddonEvent type, AddonArgs args)
    {
        open.Remove(args.Addon.Address);
        if (open.Count == 0)
        {
            rewritten.Clear(); // the nodes are gone with their window
        }
    }

    private void OnDraw(AddonEvent type, AddonArgs args)
    {
        var window = args.Addon.Address;
        var on = args.AddonName == Fitting || wanted(); // R-2420
        if (window == 0 || failed || (!on && rewritten.Count == 0))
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

            finder = Finders.Contains(args.AddonName);
            var all = finder ? duties : names;
            var ready = on && all.Value.IsCompletedSuccessfully ? all.Value.Result : null;
            fitting = null;
            if (ready is not null && args.AddonName == Fitting)
            {
                fitting = sets.Value.IsCompletedSuccessfully ? sets.Value.Result : null;
                ready = fitting is null ? null : ready; // both or none: a set may have the name of an item
            }

            Walk(&((AtkUnitBase*)window)->UldManager, ready, 0);
        }
        catch (Exception e)
        {
            failed = true; // not at every frame
            log.Error(e, "The names of the shops are no longer marked.");
        }
    }

    /// <param name="all">Null to give the names back.</param>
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
        var text = node->NodeText.AsSpan();
        var before = rewritten.GetValueOrDefault((nint)node);
        var full = before?.Full;
        if (before is not null && !text.SequenceEqual(before.Mine))
        {
            var left = NameMarks.Bare(text);
            full = left.Length != text.Length && NameMarks.IsCut(left, before.Full) ? before.Full : null;
            rewritten.Remove((nint)node); // the game wrote another one
            before = null;
        }

        var name = before is null ? NameMarks.Bare(text) : before.Original;
        var mark = all is null ? NameMark.None : Read(full ?? name, all);
        if (before is null ? mark == NameMark.None && name.Length == text.Length : mark == before.Mark)
        {
            return;
        }

        rewritten.Remove((nint)node);
        var original = name.ToArray(); // the text of the node is about to change
        var mine = mark == NameMark.None ? null : NameMarks.Of(original, mark); // R-1990
        if (!text.SequenceEqual(mine ?? original))
        {
            node->SetText([.. mine ?? original, 0]); // the game reads up to the zero
        }

        if (mine is not null)
        {
            rewritten[(nint)node] = new Rewritten(mark, original, mine, full ?? original);
        }
    }

    private NameMark Read(ReadOnlySpan<byte> text, ShopNames all)
    {
        if (text.IsEmpty)
        {
            return NameMark.None;
        }

        var key = (ShopNames.KeyOf(text), fitting is not null, finder);
        if (!known.TryGetValue(key, out var seen))
        {
            known[key] = seen = MarkOf(new ReadOnlySeStringSpan(text).ExtractText(), all);
        }

        return fitting is null ? shown(seen) : seen; // R-2420
    }

    private NameMark MarkOf(string text, ShopNames all)
        => finder ? all.Mark(text, ofDuty)
            : fitting?.Names(text) == true ? ShopStates.Mark(fitting.Complete(text, complete), fitting.Wished(text, wishes)) // R-1970
            : fitting is not null ? ShopStates.Mark(all.Has(text, holds), all.Wished(text, wishes)) // R-2420
            : ShopStates.Mark(all.Has(text, has), all.Wished(text, wished));
}

using Zenith.Core.Collectibles;
using Zenith.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Services;

/// <summary>Spec F67: the character in front of a recipe or a fish; null answers without character. Framework thread only.</summary>
internal sealed class CraftState(IPlayerState player, IUnlockState unlocks, IDataManager data)
{
    private const long Interval = 1000;

    private long next;
    private Stock? stock;
    private readonly Dictionary<(uint Item, bool Used), int?> watched = []; // R-1600, R-1601: what was asked for

    /// <summary>R-711: read again after a second, only while something asks for it.</summary>
    public Stock? Stock
    {
        get
        {
            Refresh();
            return stock;
        }
    }

    /// <summary>Changes with the inventory.</summary>
    public int Version
    {
        get
        {
            Refresh();
            return field;
        }

        private set;
    }

    /// <summary>F175.</summary>
    public required SideLevelTracker SideLevels { get; init; }

    public bool HasLoaded => player.IsLoaded;

    /// <summary>R-834: GrandCompany row, 0 for none.</summary>
    public uint Company => player.IsLoaded ? player.GrandCompany.RowId : 0;

    /// <summary>R-1771: the rank in a Grand Company, 0 in the others.</summary>
    public int CompanyRank(uint company) => company != 0 && company == Company && data.GetExcelSheet<GrandCompany>().GetRowOrDefault(company) is { } own ? player.GetGrandCompanyRank(own) : 0;

    public bool? HasDone(uint quest) => data.GetExcelSheet<Quest>().GetRowOrDefault(quest) is { } row ? Done(row) : null;

    public bool? HasLevel(ClassJob job, int level) => player.IsLoaded ? player.GetClassJobLevel(job) >= level : null;

    public bool? Knows(SecretRecipeBook book) => player.IsLoaded ? unlocks.IsSecretRecipeBookUnlocked(book) : null;

    /// <summary>R-731: a folklore book that was read.</summary>
    public bool? HasRead(Item book) => player.IsLoaded ? unlocks.IsItemUnlocked(book) : null;

    /// <summary>R-1600: how many of an item, a currency included.</summary>
    public int? Held(uint item) => Watch((item, false));

    /// <summary>R-1601: whether an item that is used once was.</summary>
    public bool? HasUsed(uint item) => Watch((item, true)) is { } used ? used != 0 : null;

    private int? Watch((uint Item, bool Used) key)
    {
        Refresh();
        return watched.TryGetValue(key, out var known) ? known : watched[key] = Read(key);
    }

    private int? Read((uint Item, bool Used) key)
        => !player.IsLoaded ? null
            : !key.Used ? GameStateReader.CountOf(key.Item) is >= 0 and var count ? count : null
            : data.GetExcelSheet<Item>().GetRowOrDefault(key.Item) is { } item ? unlocks.IsItemUnlocked(item) ? 1 : 0 : null;

    public bool? Done(Quest quest) => player.IsLoaded ? unlocks.IsQuestCompleted(quest) : null;

    private void Refresh()
    {
        if (Environment.TickCount64 < next)
        {
            return;
        }

        next = Environment.TickCount64 + Interval;
        var now = player.IsLoaded ? GameStateReader.ReadStock() : null;
        if (!Same(now?.Bags, stock?.Bags) || !Same(now?.Gear, stock?.Gear))
        {
            stock = now;
            Version++;
        }

        var changed = watched.Select(w => (w.Key, Old: w.Value, Now: Read(w.Key))).Where(w => w.Old != w.Now).ToList();
        foreach (var (key, _, value) in changed)
        {
            watched[key] = value;
        }

        if (changed.Count > 0)
        {
            Version++;
        }
    }

    private static bool Same(IReadOnlyDictionary<uint, int>? a, IReadOnlyDictionary<uint, int>? b)
        => a is null || b is null ? a is null && b is null : a.Count == b.Count && a.All(i => b.TryGetValue(i.Key, out var count) && count == i.Value);
}

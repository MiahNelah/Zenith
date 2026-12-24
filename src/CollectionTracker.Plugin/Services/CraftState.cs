using CollectionTracker.Core.Collectibles;
using CollectionTracker.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Services;

/// <summary>Spec F67: the character in front of a recipe or a fish; null answers without character. Framework thread only.</summary>
internal sealed class CraftState(IPlayerState player, IUnlockState unlocks)
{
    private const long Interval = 1000;

    private long next;
    private Stock? stock;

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

    /// <summary>R-834: GrandCompany row, 0 for none.</summary>
    public uint Company => player.IsLoaded ? player.GrandCompany.RowId : 0;

    public bool? HasLevel(ClassJob job, int level) => player.IsLoaded ? player.GetClassJobLevel(job) >= level : null;

    public bool? Knows(SecretRecipeBook book) => player.IsLoaded ? unlocks.IsSecretRecipeBookUnlocked(book) : null;

    /// <summary>R-731: a folklore book that was read.</summary>
    public bool? HasRead(Item book) => player.IsLoaded ? unlocks.IsItemUnlocked(book) : null;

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
    }

    private static bool Same(IReadOnlyDictionary<uint, int>? a, IReadOnlyDictionary<uint, int>? b)
        => a is null || b is null ? a is null && b is null : a.Count == b.Count && a.All(i => b.TryGetValue(i.Key, out var count) && count == i.Value);
}

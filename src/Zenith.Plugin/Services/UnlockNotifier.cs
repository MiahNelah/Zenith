using Zenith.Core.Localization;
using Zenith.Core.Notifications;
using Zenith.Ui;
using Dalamud.Plugin.Services;

namespace Zenith.Services;

/// <summary>Spec R-424: a notification when a collectible of a tab is newly obtained.</summary>
internal sealed class UnlockNotifier : IDisposable
{
    private readonly IFramework framework;
    private readonly IReadOnlyList<CollectibleTab> tabs;
    private readonly Notifier notifier;
    private readonly IPlayerState player;
    private readonly Func<ulong, bool> ready;
    private readonly Func<uint, bool> arrived;
    private long next;
    private int at; // R-1912: the tab to look at
    private readonly Dictionary<string, UnlockWatcher> watchers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (object View, bool? Loaded, ulong Character)> observed = new(StringComparer.Ordinal);

    /// <param name="ready">R-2382: the views of this character are made.</param>
    /// <param name="arrived">R-2410: the character has received this item.</param>
    public UnlockNotifier(IFramework framework, IReadOnlyList<CollectibleTab> tabs, Notifier notifier, IPlayerState player, Func<ulong, bool> ready, Func<uint, bool> arrived)
    {
        this.framework = framework;
        this.tabs = [.. tabs.Where(t => Core.Collectibles.Fates.HasState(t.Kind) && !Core.Collectibles.Duties.Repeats(t.Kind))]; // R-1571, R-421: nothing to obtain in the others
        this.notifier = notifier;
        this.player = player;
        this.ready = ready;
        this.arrived = arrived;
        framework.Update += OnUpdate;
    }

    public void Dispose() => framework.Update -= OnUpdate;

    private void OnUpdate(IFramework _)
    {
        const long Pause = 500; // ms: reading every view at each frame is for nothing
        var now = Environment.TickCount64;
        if (now < next)
        {
            return;
        }

        const double Most = 3; // ms in one update
        var since = System.Diagnostics.Stopwatch.GetTimestamp();
        var character = player.IsLoaded ? player.ContentId : 0;
        if (character != 0 && !ready(character))
        {
            return; // R-2382: made here, they would stop the game
        }

        while (at < tabs.Count)
        {
            if (System.Diagnostics.Stopwatch.GetElapsedTime(since).TotalMilliseconds > Most)
            {
                return; // R-1912: the others at the next update
            }

            var tab = tabs[at++];
            if (!tab.Watches) // R-2403
            {
                watchers.Remove(tab.Section); // R-922: the first reading after this is no news
                observed.Remove(tab.Section);
                continue;
            }

            var view = tab.Held;
            var state = ((object)view, tab.ListLoaded, character);
            if (observed.TryGetValue(tab.Section, out var before) && ReferenceEquals(before.View, view) && before.Loaded == state.ListLoaded && before.Character == character)
            {
                continue; // nothing changed since the last observation
            }

            observed[tab.Section] = state;
            if (!watchers.TryGetValue(tab.Section, out var watcher))
            {
                watchers[tab.Section] = watcher = new UnlockWatcher();
            }

            // R-424: observed even when the notification is off, so that turning it on does not notify in bursts.
            var owned = view.Entries.Where(e => e.Owned).Select(e => e.Item.Id).ToHashSet();
            var read = tab.Kind is not (Core.Collectibles.CollectibleKind.Armour or Core.Collectibles.CollectibleKind.Craft) || owned.Count > 0; // R-645, R-656: the first reading is no news
            foreach (var id in watcher.Observe(character, view.Known && tab.ListLoaded != false && read, owned))
            {
                if (tab.Kind is Core.Collectibles.CollectibleKind.Weapon or Core.Collectibles.CollectibleKind.Tool or Core.Collectibles.CollectibleKind.Armour && !arrived(id))
                {
                    continue; // R-2410: only found in a storage
                }

                var entry = view.Entries.First(e => e.Item.Id == id);
                if (!entry.Followed || entry.Excluded)
                {
                    continue; // R-1121
                }

                notifier.Send(tab.Section, Announcement.Unlocked(tab.Title, tab.NameOf(entry.Item), entry.Item.Icon, L.Language, tab.ItemOf(entry.Item.Id)));
            }
        }

        at = 0;
        next = now + Pause;
    }
}

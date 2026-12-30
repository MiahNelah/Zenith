using Zenith.Core.Localization;
using Zenith.Core.Outfits;
using Zenith.Game;
using Zenith.Ui;
using Dalamud.Plugin.Services;

namespace Zenith.Services;

/// <summary>
/// Spec F27: a notification when an outfit set becomes complete, shown as the player chose (F40).
/// </summary>
internal sealed class CompletionNotifier : IDisposable
{
    private readonly IFramework framework;
    private readonly OwnershipTracker tracker;
    private readonly GameDataCatalog catalog;
    private readonly Configuration config;
    private readonly Notifier notifier;
    private readonly IPlayerState player;
    private readonly CompletionWatcher watcher = new();

    /// <summary>R-1121: a set that is followed.</summary>
    public Func<uint, bool> Counts { get; set; } = _ => true;

    private int observedVersion = -1;
    private ProgressOptions? observedOptions;

    public CompletionNotifier(IFramework framework, OwnershipTracker tracker, GameDataCatalog catalog, Configuration config, Notifier notifier, IPlayerState player)
    {
        this.framework = framework;
        this.tracker = tracker;
        this.catalog = catalog;
        this.config = config;
        this.notifier = notifier;
        this.player = player;
        framework.Update += OnUpdate;
    }

    public void Dispose() => framework.Update -= OnUpdate;

    private void OnUpdate(IFramework _)
    {
        var options = new ProgressOptions(config.Armoire, config.OppositeGender, tracker.Character);
        if (tracker.Version == observedVersion && options == observedOptions)
        {
            return; // nothing changed since the last observation
        }

        observedVersion = tracker.Version;
        observedOptions = options;
        var snapshot = tracker.Snapshot;
        var complete = catalog.Sets
            .Where(s => SetProgressCalculator.Compute(s, catalog.Resolver, snapshot, options).Completion == CompletionState.Complete)
            .Select(s => s.SetId)
            .ToHashSet();

        // R-263: observed even when the option is off, so that turning it on does not notify in bursts.
        var character = player.IsLoaded && tracker.Character is not null ? player.ContentId : 0;
        var notified = watcher.Observe(new CompletionObservation(character, options, CompletionWatcher.IsReadable(snapshot, config.Armoire), complete));
        foreach (var setId in notified.Where(id => Counts(id) && Core.Overview.Tracking.Follows(Core.Overview.Sections.Outfit, false, config.UntrackedTabs))) // R-922, R-2403
        {
            var set = catalog.Sets.FirstOrDefault(s => s.SetId == setId);
            if (set is null || !(tracker.Arrivals.All.Contains(setId) || set.Pieces.Any(p => tracker.Arrivals.Latest.Contains(p.ItemId))))
            {
                continue; // R-2410: only found in a storage
            }

            var icon = set.Pieces.Select(p => catalog.Icons.GetValueOrDefault(p.ItemId)).FirstOrDefault(i => i != 0);
            notifier.Send(Core.Overview.Sections.Outfit, Core.Notifications.Announcement.Completed(set.Name, icon, L.Language, setId)); // R-264, R-424
        }
    }
}

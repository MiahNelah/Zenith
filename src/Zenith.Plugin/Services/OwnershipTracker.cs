using Zenith.Core.Outfits;
using Zenith.Core.Ownership;
using Zenith.Game;
using Dalamud.Game.Player;
using Dalamud.Plugin.Services;

namespace Zenith.Services;

/// <summary>
/// Polls the game state (framework thread), merges it with the per-character cache (spec F9)
/// and persists the cache when its content changes. Exposes an immutable snapshot for the UI.
/// </summary>
internal sealed class OwnershipTracker : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    private readonly IFramework framework;
    private readonly IPlayerState player;
    private readonly GameDataCatalog catalog;
    private readonly CharacterFile file;
    private DateTime nextPoll = DateTime.MinValue;
    private ulong contentId;
    private OwnershipCache? cache;

    public OwnershipTracker(IFramework framework, IPlayerState player, IPluginLog log, GameDataCatalog catalog, DirectoryInfo directory)
    {
        this.framework = framework;
        this.player = player;
        this.catalog = catalog;
        file = new CharacterFile(log, directory, "ownership", "owned items");
        framework.Update += OnUpdate;
    }

    public OwnershipSnapshot Snapshot { get; private set; } = OwnershipSnapshot.Empty;

    public Gender? Character { get; private set; }

    /// <summary>R-504: the character <see cref="Snapshot"/> belongs to, 0 for none.</summary>
    public ulong ContentId => contentId;

    /// <summary>Incremented whenever <see cref="Snapshot"/> or <see cref="Character"/> changes.</summary>
    public int Version { get; private set; }

    public void Dispose() => framework.Update -= OnUpdate;

    private void OnUpdate(IFramework _)
    {
        var now = DateTime.UtcNow;
        if (now < nextPoll)
        {
            return;
        }

        nextPoll = now + PollInterval;
        if (!player.IsLoaded || player.ContentId == 0)
        {
            if (contentId != 0)
            {
                contentId = 0;
                cache = null;
                Publish(OwnershipSnapshot.Empty, null);
            }

            return;
        }

        var switched = player.ContentId != contentId;
        if (switched)
        {
            contentId = player.ContentId;
            cache = file.Load(contentId, OwnershipCacheSerializer.TryDeserialize);
        }

        var live = GameStateReader.Read(catalog.SetIds, catalog.Cabinet);
        var merged = OwnershipCacheMerger.Merge(cache, contentId, live, DateTimeOffset.UtcNow);
        var character = player.Sex == Sex.Female ? Gender.Female : Gender.Male;
        var changed = !OwnershipCacheMerger.SameContent(merged, cache);

        if (changed)
        {
            cache = merged;
            file.Save(merged.ContentId, OwnershipCacheSerializer.Serialize(merged));
        }

        if (changed || switched || character != Character)
        {
            Publish(OwnershipCacheMerger.ToSnapshot(merged), character);
        }
    }

    private void Publish(OwnershipSnapshot snapshot, Gender? character)
    {
        Snapshot = snapshot;
        Character = character;
        Version++;
    }
}

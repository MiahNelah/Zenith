using CollectionTracker.Core.Collectibles;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace CollectionTracker.Ui.Native;

/// <summary>
/// Spec R-1437: the game's own sample of an orchestrion roll, after a click. The only class allowed to start it, and nothing else:
/// PlayTrack may write to the server.
/// </summary>
internal static class RollPlayer
{
    public static RollSample Make() => new(OrchestrionManager.PlaySample, OrchestrionManager.StopSample);
}

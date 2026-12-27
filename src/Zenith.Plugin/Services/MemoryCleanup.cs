using Dalamud.Plugin.Services;

namespace Zenith.Services;

/// <summary>Spec R-1516: asks .NET to give back what was let go, without holding the game. The memory told is that of all the plugins.</summary>
/// <param name="data">Lumina remembers the last reader of a file, with all its sheets: this one, once it has read one.</param>
internal sealed class MemoryCleanup(IDataManager data, IPluginLog log) : IDisposable
{
    private static readonly TimeSpan Before = TimeSpan.FromSeconds(1); // the windows are closed, and several requests make one
    private static readonly TimeSpan After = TimeSpan.FromSeconds(3); // it works in the background
    private const string SmallFile = "exd/root.exl";
    private readonly CancellationTokenSource closing = new();
    private int asked;

    public void Ask(string reason)
    {
        if (Interlocked.Exchange(ref asked, 1) == 0)
        {
            _ = CleanAsync(reason, closing.Token);
        }
    }

    private async Task CleanAsync(string reason, CancellationToken token)
    {
        try
        {
            await Task.Delay(Before, token).ConfigureAwait(false);
            Volatile.Write(ref asked, 0); // what is let go from now on needs another one
            _ = data.GetFile(SmallFile);
            var before = GC.GetTotalMemory(false);
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false);
            await Task.Delay(After, token).ConfigureAwait(false);
            log.Information("Memory of .NET after {Reason}: {Before} MB, then {After} MB.", reason, before >> 20, GC.GetTotalMemory(false) >> 20);
        }
        catch (OperationCanceledException)
        {
            // The plugin is closing.
        }
        catch (Exception e)
        {
            log.Warning(e, "The memory could not be given back.");
        }
    }

    public void Dispose()
    {
        closing.Cancel();
        closing.Dispose();
    }
}

using Zenith.Core.Search;
using Zenith.Game;
using Dalamud.Plugin.Services;

namespace Zenith.Services;

/// <summary>R-2313: what each item comes from, for the search in everything; read at the first search, on a thread of its own.</summary>
internal sealed class OriginSearch(GameDataCatalog catalog, IDataManager data, IPluginLog log, CancellationToken closing)
{
    private volatile OriginIndex? index;
    private bool started; // from the game's thread

    /// <summary>null while it is being read.</summary>
    public OriginIndex? Current => index;

    public void Start()
    {
        if (started)
        {
            return;
        }

        started = true;
        new Thread(Read) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Zenith origins" }.Start();
    }

    private void Read()
    {
        try
        {
            var since = System.Diagnostics.Stopwatch.StartNew();
            var origins = catalog.Origins.In(data); // its own: what it remembers of the sellers is not made for two threads
            var made = OriginIndex.Build(origins.Items, origins.Of, closing);
            index = made;
            log.Information("The origins are ready for the search: {Count} names, {Elapsed} ms.", made.Count, since.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
            // The plugin is closing.
        }
        catch (Exception e)
        {
            log.Warning(e, "The origins could not be read for the search.");
        }
    }
}

using Zenith.Core.Localization;
using Zenith.Core.Search;
using Zenith.Game;
using Dalamud.Plugin.Services;

namespace Zenith.Services;

/// <summary>Specs R-1441, R-1482, R-1512: the names in the other languages for the searches, read when something is searched.</summary>
internal sealed class SearchNames(GameDataCatalog catalog, IPluginLog log)
{
    private static readonly OtherNames Nothing = new(_ => []);
    private readonly Lock changing = new();
    private volatile OtherNames known = Nothing;
    private bool asked; // from the game's thread, as what follows
    private bool reading;

    /// <summary>None for an empty search: a list that is not searched is not made again.</summary>
    public OtherNames For(string? search)
    {
        if (TextSearch.Clean(search).Length == 0)
        {
            return OtherNames.None;
        }

        asked = true;
        return known;
    }

    /// <summary>R-1512: whether the names have to be read now; true once.</summary>
    public bool TakeAsked()
    {
        var first = asked && !reading;
        (asked, reading) = (false, reading || first);
        return first;
    }

    /// <summary>R-1492.</summary>
    public void Clear()
    {
        (asked, reading) = (false, false);
        lock (changing)
        {
            known = Nothing;
        }
    }

    public void Read(Task<NameTable> table, CancellationToken token) => _ = ReadAsync(table, token);

    private async Task ReadAsync(Task<NameTable> table, CancellationToken token)
    {
        try
        {
            var names = await table.ConfigureAwait(false);
            var lines = new LineNames(names, catalog.Collectibles); // R-1513
            Language[] others = [.. Enum.GetValues<Language>().Where(l => l != names.Client)];
            var all = others.Aggregate(
                new OtherNames(item => others.Select(l => names.Of(new NameKey(NameKeys.Item, item), l)).OfType<string>()),
                (made, language) => made.With((kind, id) => lines.Of(kind, id, language)));
            lock (changing)
            {
                if (!token.IsCancellationRequested) // no longer wanted
                {
                    known = all;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The setting is off, or the plugin is closing.
        }
        catch (Exception e)
        {
            log.Warning(e, "The names in the other languages could not be read for the search.");
        }
    }
}

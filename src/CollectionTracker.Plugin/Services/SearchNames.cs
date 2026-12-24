using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Search;
using CollectionTracker.Game;
using Dalamud.Plugin.Services;

namespace CollectionTracker.Services;

/// <summary>Specs R-1441, R-1482: the names in the other languages for the searches, once the table of the names is made.</summary>
internal sealed class SearchNames(GameDataCatalog catalog, IPluginLog log)
{
    private static readonly OtherNames Nothing = new(_ => []);
    private readonly Lock changing = new();
    private volatile OtherNames known = Nothing;

    /// <summary>None for an empty search: a list that is not searched is not made again.</summary>
    public OtherNames For(string? search) => TextSearch.Clean(search).Length == 0 ? OtherNames.None : known;

    /// <summary>R-1492.</summary>
    public void Clear()
    {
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
            Language[] others = [.. Enum.GetValues<Language>().Where(l => l != names.Client)];
            var all = others.Aggregate(
                new OtherNames(item => others.Select(l => names.Of(new NameKey(NameKeys.Item, item), l)).OfType<string>()),
                (made, language) => made.With(OtherNames.Differing(catalog.Collectibles, (kind, line) => names.Line(kind, line.Id, line.Name, language))));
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

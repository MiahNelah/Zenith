using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Search;
using CollectionTracker.Game;
using Dalamud.Plugin.Services;

namespace CollectionTracker.Services;

/// <summary>Specs R-1441, R-1482: the names in the other languages for the searches, once the table of the names is made.</summary>
internal sealed class SearchNames
{
    private volatile OtherNames known = new(_ => []);

    public SearchNames(Task<NameTable> table, GameDataCatalog catalog, IPluginLog log) => _ = ReadAsync(table, catalog, log);

    /// <summary>None for an empty search: a list that is not searched is not made again.</summary>
    public OtherNames For(string? search) => TextSearch.Clean(search).Length == 0 ? OtherNames.None : known;

    private async Task ReadAsync(Task<NameTable> table, GameDataCatalog catalog, IPluginLog log)
    {
        try
        {
            var names = await table.ConfigureAwait(false);
            Language[] others = [.. Enum.GetValues<Language>().Where(l => l != names.Client)];
            known = others.Aggregate(
                new OtherNames(item => others.Select(l => names.Of(new NameKey(NameKeys.Item, item), l)).OfType<string>()),
                (all, language) => all.With(OtherNames.Differing(catalog.Collectibles, (kind, line) => names.Line(kind, line.Id, line.Name, language))));
        }
        catch (OperationCanceledException)
        {
            // The plugin is closing.
        }
        catch (Exception e)
        {
            log.Warning(e, "The names in the other languages could not be read for the search.");
        }
    }
}

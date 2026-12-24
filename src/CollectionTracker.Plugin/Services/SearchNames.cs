using CollectionTracker.Core.Search;
using CollectionTracker.Game;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Services;

/// <summary>Spec R-1441: the names in the other languages, read in the background from the first search on.</summary>
internal sealed class SearchNames : IDisposable
{
    private static readonly ClientLanguage[] All = [ClientLanguage.English, ClientLanguage.French, ClientLanguage.German, ClientLanguage.Japanese];

    private readonly IDataManager data;
    private readonly GameDataCatalog catalog;
    private readonly IPluginLog log;
    private readonly ClientLanguage[] others;
    private readonly CancellationTokenSource closing = new();
    private volatile OtherNames known;
    private int started;

    public SearchNames(IDataManager data, GameDataCatalog catalog, IPluginLog log)
    {
        (this.data, this.catalog, this.log) = (data, catalog, log);
        others = [.. All.Where(l => l != data.Language)];
        var items = new Lazy<ExcelSheet<Item>[]>(() => [.. others.Select(l => data.GetExcelSheet<Item>(l))]);
        known = new OtherNames(id => items.Value.Select(s => s.GetRowOrDefault(id)?.Name.ExtractText() ?? string.Empty));
    }

    /// <summary>None for an empty search: a list that is not searched is not made again.</summary>
    public OtherNames For(string? search)
    {
        if (TextSearch.Clean(search).Length == 0)
        {
            return OtherNames.None;
        }

        if (Interlocked.Exchange(ref started, 1) == 0)
        {
            var token = closing.Token;
            _ = Task.Run(() => Read(token), token);
        }

        return known;
    }

    private void Read(CancellationToken token)
    {
        foreach (var language in others.TakeWhile(_ => !token.IsCancellationRequested))
        {
            try
            {
                known = known.With(OtherNames.Differing(catalog.Collectibles, GameDataCatalog.Load(new LanguageData(data, language)).Collectibles));
            }
            catch (Exception e)
            {
                log.Warning(e, "The names in {Language} could not be read for the search.", language);
            }
        }
    }

    public void Dispose()
    {
        closing.Cancel();
        closing.Dispose();
    }
}

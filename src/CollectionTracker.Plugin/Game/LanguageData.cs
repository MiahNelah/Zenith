using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina;
using Lumina.Data;
using Lumina.Excel;

namespace CollectionTracker.Game;

/// <summary>Spec F153: the game's sheets with another language in the place of the client's, wherever none is asked for.</summary>
internal sealed class LanguageData(IDataManager data, ClientLanguage language) : IDataManager
{
    public ClientLanguage Language => language;

    public GameData GameData => data.GameData;

    public ExcelModule Excel => data.Excel;

    public bool HasModifiedGameDataFiles => data.HasModifiedGameDataFiles;

    public ExcelSheet<T> GetExcelSheet<T>(ClientLanguage? asked = null, string? name = null)
        where T : struct, IExcelRow<T> => data.GetExcelSheet<T>(asked ?? language, name);

    public SubrowExcelSheet<T> GetSubrowExcelSheet<T>(ClientLanguage? asked = null, string? name = null)
        where T : struct, IExcelSubrow<T> => data.GetSubrowExcelSheet<T>(asked ?? language, name);

    public FileResource? GetFile(string path) => data.GetFile(path);

    public T? GetFile<T>(string path)
        where T : FileResource => data.GetFile<T>(path);

    public Task<T> GetFileAsync<T>(string path, CancellationToken cancellationToken)
        where T : FileResource => data.GetFileAsync<T>(path, cancellationToken);

    public bool FileExists(string path) => data.FileExists(path);
}

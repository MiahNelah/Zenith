using Dalamud.Game;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using Lumina;
using Lumina.Data;
using Lumina.Excel;

namespace CollectionTracker.Game;

/// <summary>
/// Specs F153, F154: the game's sheets with another language in the place of the client's, wherever none is asked for.
/// The game files are opened once more: a sheet without language, such as the territories, leads to the default one of what opened it.
/// </summary>
internal sealed class LanguageData(IDataManager data, ClientLanguage language) : IDataManager
{
    private readonly GameData game = new(data.GameData.DataPath.FullName, new LuminaOptions
    {
        DefaultExcelLanguage = language.ToLumina(),
        PanicOnSheetChecksumMismatch = data.GameData.Options.PanicOnSheetChecksumMismatch,
        RsvResolver = data.GameData.Options.RsvResolver,
    });

    public ClientLanguage Language => language;

    public GameData GameData => game;

    public ExcelModule Excel => game.Excel;

    public bool HasModifiedGameDataFiles => data.HasModifiedGameDataFiles;

    public ExcelSheet<T> GetExcelSheet<T>(ClientLanguage? asked = null, string? name = null)
        where T : struct, IExcelRow<T> => Excel.GetSheet<T>((asked ?? language).ToLumina(), name);

    public SubrowExcelSheet<T> GetSubrowExcelSheet<T>(ClientLanguage? asked = null, string? name = null)
        where T : struct, IExcelSubrow<T> => Excel.GetSubrowSheet<T>((asked ?? language).ToLumina(), name);

    public FileResource? GetFile(string path) => data.GetFile(path);

    public T? GetFile<T>(string path)
        where T : FileResource => data.GetFile<T>(path);

    public Task<T> GetFileAsync<T>(string path, CancellationToken cancellationToken)
        where T : FileResource => data.GetFileAsync<T>(path, cancellationToken);

    public bool FileExists(string path) => data.FileExists(path);
}

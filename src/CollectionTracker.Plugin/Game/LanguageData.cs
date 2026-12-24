using System.Reflection;
using System.Runtime.CompilerServices;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using Lumina;
using Lumina.Data;
using Lumina.Excel;

namespace CollectionTracker.Game;

/// <summary>
/// Specs F153, F154: the game's sheets with another language in the place of the client's, wherever none is asked for.
/// A sheet without language, such as the territories, leads to the default one of what opened it: hence another <see cref="GameData"/>.
/// </summary>
internal sealed class LanguageData(IDataManager data, ClientLanguage language) : IDataManager
{
    private readonly GameData game = Open(data.GameData, new LuminaOptions
    {
        DefaultExcelLanguage = language.ToLumina(),
        PanicOnSheetChecksumMismatch = data.GameData.Options.PanicOnSheetChecksumMismatch,
        RsvResolver = data.GameData.Options.RsvResolver,
    });

    /// <summary>
    /// R-1470: the same opened files, only read, with sheets of their own. Opening them again takes 350 MB, which the game feels.
    /// Lumina has no way to ask for it: when it is no longer made so, they are opened again.
    /// </summary>
    private static GameData Open(GameData opened, LuminaOptions options)
    {
        try
        {
            var shared = (GameData)RuntimeHelpers.GetUninitializedObject(typeof(GameData));
            GC.SuppressFinalize(shared); // the files belong to Dalamud
            foreach (var field in typeof(GameData).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            {
                field.SetValue(shared, field.GetValue(opened));
            }

            Set(nameof(GameData.Options), options);
            Set(nameof(GameData.Excel), new ExcelModule(shared));
            return shared;

            void Set(string property, object value)
                => (typeof(GameData).GetProperty(property)?.GetSetMethod(true) ?? throw new MissingMethodException(nameof(GameData), property)).Invoke(shared, [value]);
        }
        catch (Exception e) when (e is MemberAccessException or TargetException or TargetInvocationException or ArgumentException or NotSupportedException)
        {
            return new GameData(opened.DataPath.FullName, options);
        }
    }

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

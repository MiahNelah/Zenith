using Dalamud.Plugin.Services;

namespace Zenith.Services;

/// <summary>A small file for each character, in the folder of the plugin.</summary>
/// <param name="what">For the log.</param>
internal sealed class CharacterFile(IPluginLog log, DirectoryInfo directory, string prefix, string what)
{
    private string PathOf(ulong character) => Path.Combine(directory.FullName, $"{prefix}-{character:X16}.json");

    /// <param name="parse">Null for a text it cannot read.</param>
    /// <returns>Null without a file that can be read.</returns>
    public T? Load<T>(ulong character, Func<string, T?> parse)
        where T : class
    {
        try
        {
            if (!File.Exists(PathOf(character)))
            {
                return null;
            }

            if (parse(File.ReadAllText(PathOf(character))) is { } seen)
            {
                return seen;
            }

            log.Warning("Ignoring unreadable {What}.", what);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Warning(e, "Could not read the {What}.", what);
        }

        return null;
    }

    public void Save(ulong character, string text)
    {
        try
        {
            directory.Create();
            var file = PathOf(character);
            File.WriteAllText(file + ".tmp", text);
            File.Move(file + ".tmp", file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Warning(e, "Could not write the {What}.", what);
        }
    }
}

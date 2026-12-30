using Dalamud.Plugin.Services;
using Zenith.Core.Overview;

namespace Zenith.Services;

/// <summary>A small file for each character, in the folder of the plugin.</summary>
/// <param name="what">For the log.</param>
internal sealed class CharacterFile(IPluginLog log, DirectoryInfo directory, string prefix, string what)
{
    private readonly KeptFiles files = new();

    private string PathOf(ulong character) => Path.Combine(directory.FullName, $"{prefix}-{character:X16}.json");

    /// <param name="parse">Null for a text it cannot read.</param>
    /// <returns>Null without a file that can be read.</returns>
    public T? Load<T>(ulong character, Func<string, T?> parse)
        where T : class
    {
        try
        {
            var read = files.Load(PathOf(character), parse);
            if (files.Unread(PathOf(character)))
            {
                log.Warning("Ignoring unreadable {What}.", what);
            }

            return read;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Warning(e, "Could not read the {What}.", what);
            return null;
        }
    }

    public void Save(ulong character, string text)
    {
        try
        {
            if (files.Save(PathOf(character), text) is { } aside)
            {
                log.Warning("The unreadable {What} were set aside: {File}", what, Path.GetFileName(aside)); // R-2380
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Warning(e, "Could not write the {What}.", what);
        }
    }
}

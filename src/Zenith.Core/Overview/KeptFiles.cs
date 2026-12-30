namespace Zenith.Core.Overview;

/// <summary>R-2380: small files that are written over only once they were read. One that could not be read is set aside first.</summary>
public sealed class KeptFiles
{
    private readonly HashSet<string> unread = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="parse">Null for a text it cannot read.</param>
    /// <returns>Null without a file that can be read.</returns>
    public T? Load<T>(string path, Func<string, T?> parse)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(parse);
        unread.Remove(path);
        if (!File.Exists(path))
        {
            return null;
        }

        unread.Add(path); // also when reading it throws
        if (parse(File.ReadAllText(path)) is not { } read)
        {
            return null;
        }

        unread.Remove(path);
        return read;
    }

    /// <summary>The last reading of this file failed.</summary>
    public bool Unread(string path) => unread.Contains(path);

    /// <summary>R-163: atomic write.</summary>
    /// <returns>Where the former file was set aside, null when it was not.</returns>
    public string? Save(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", text);
        string? aside = null;
        if (unread.Contains(path) && File.Exists(path))
        {
            aside = $"{path}.{DateTime.UtcNow:yyyyMMddHHmmssfff}.unreadable";
            File.Move(path, aside);
        }

        File.Move(path + ".tmp", path, overwrite: true);
        unread.Remove(path);
        return aside;
    }
}

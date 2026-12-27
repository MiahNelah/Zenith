using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CollectionTracker.Core.Renaming;

/// <summary>What was taken over from the plugin's former name (F160).</summary>
/// <param name="Copied">Names of the files written.</param>
/// <param name="Failed">Files left aside, with the reason.</param>
public sealed record TakeOver(IReadOnlyList<string> Copied, IReadOnlyList<(string File, Exception Reason)> Failed);

/// <summary>F160: takes over the settings saved under the plugin's former name.</summary>
public static partial class FormerData
{
    // In two parts: it must survive any rename of the code.
    private const string FormerName = "Collection" + "Tracker";
    private const string Name = "Zenith";
    private const string WindowsFile = "addonconfig.json"; // written by KamiToolKit

    private static readonly JsonSerializerOptions Written = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [GeneratedRegex(@"(?<![\w.])" + FormerName + @"(?![\w])")]
    private static partial Regex OwnName();

    /// <summary>R-1502: the settings, with the types under the new name.</summary>
    public static string Settings(string json)
    {
        var settings = Read(json);
        RenameTypes(settings);
        return settings.ToJsonString(Written);
    }

    /// <summary>R-1502: the places of the windows, under their new names.</summary>
    public static string Windows(string json)
    {
        var root = Read(json);
        if (root["AddonConfigs"] is JsonObject windows)
        {
            var all = windows.ToList();
            windows.Clear();
            foreach (var (window, place) in all)
            {
                windows[window.StartsWith(FormerName, StringComparison.Ordinal) ? Name + window[FormerName.Length..] : window] = place;
            }
        }

        return root.ToJsonString(Written);
    }

    /// <summary>R-1500 to R-1503: copies what the former name saved in Dalamud's configuration folder.</summary>
    public static TakeOver Import(string root)
    {
        List<string> copied = [];
        List<(string, Exception)> failed = [];
        var settings = Path.Combine(root, Name + ".json");
        if (File.Exists(settings))
        {
            return new TakeOver(copied, failed);
        }

        var from = new DirectoryInfo(Path.Combine(root, FormerName));
        if (from.Exists)
        {
            var to = Directory.CreateDirectory(Path.Combine(root, Name)).FullName;
            foreach (var file in from.GetFiles("*.json").Where(f => f.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase)))
            {
                Copy(file.FullName, Path.Combine(to, file.Name), file.Name.Equals(WindowsFile, StringComparison.OrdinalIgnoreCase) ? Windows : null);
            }
        }

        Copy(Path.Combine(root, FormerName + ".json"), settings, Settings); // last: it says that all is done
        return new TakeOver(copied, failed);

        void Copy(string source, string target, Func<string, string>? convert)
        {
            if (!File.Exists(source) || File.Exists(target))
            {
                return;
            }

            try
            {
                var temp = target + ".tmp";
                if (convert is null)
                {
                    File.Copy(source, temp, overwrite: true);
                }
                else
                {
                    File.WriteAllText(temp, convert(File.ReadAllText(source)));
                }

                File.Move(temp, target);
                copied.Add(Path.GetFileName(target));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException)
            {
                failed.Add((Path.GetFileName(source), e));
            }
        }
    }

    private static JsonObject Read(string json) => JsonNode.Parse(json) as JsonObject ?? throw new JsonException("Not an object.");

    private static void RenameTypes(JsonNode? node)
    {
        if (node is JsonArray array)
        {
            foreach (var item in array)
            {
                RenameTypes(item);
            }
        }
        else if (node is JsonObject fields)
        {
            foreach (var (field, value) in fields.ToList())
            {
                if (field == "$type" && value is JsonValue text && text.TryGetValue(out string? type))
                {
                    fields[field] = OwnName().Replace(type, Name);
                }
                else
                {
                    RenameTypes(value);
                }
            }
        }
    }
}

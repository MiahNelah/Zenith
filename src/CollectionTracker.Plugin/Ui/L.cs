using CollectionTracker.Core.Localization;
using Dalamud.Game;

namespace CollectionTracker.Ui;

/// <summary>Current UI language (the game client's, spec R-180) and translated texts.</summary>
internal static class L
{
    private static IReadOnlyDictionary<string, string> categoryNames = new Dictionary<string, string>();

    public static Language Language { get; private set; } = Language.English;

    /// <summary>Resource suffix of the current language ("" for English).</summary>
    public static string Suffix => Language switch
    {
        Language.French => "fr",
        Language.German => "de",
        Language.Japanese => "ja",
        _ => string.Empty,
    };

    public static void Initialize(ClientLanguage client, Func<string, IReadOnlyDictionary<string, string>> loadCategoryNames)
    {
        Language = client switch
        {
            ClientLanguage.French => Language.French,
            ClientLanguage.German => Language.German,
            ClientLanguage.Japanese => Language.Japanese,
            _ => Language.English,
        };
        categoryNames = Suffix.Length == 0 ? new Dictionary<string, string>() : loadCategoryNames(Suffix);
    }

    /// <summary>R-251: names taken from the game (achievement kinds); FFXIV Collect names are kept.</summary>
    public static void AddCategoryNames(IReadOnlyDictionary<string, string> names)
    {
        var merged = new Dictionary<string, string>(categoryNames, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, name) in names)
        {
            merged.TryAdd(key, name);
        }

        categoryNames = merged;
    }

    public static string T(Text key) => Loc.Get(Language, key);

    public static string F(Text key, params object?[] args) => Loc.Format(Language, key, args);

    public static string Category(string category) => CategoryLabels.Name(Language, category, categoryNames);
}

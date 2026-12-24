using CollectionTracker.Core.Localization;
using Dalamud.Game;

namespace CollectionTracker.Ui;

/// <summary>Current UI language (the game client's, spec R-180) and translated texts; another one while a sheet is made in it (F154).</summary>
internal static class L
{
    /// <summary>A language and what the categories are called in it.</summary>
    internal sealed class Texts(Language language, IReadOnlyDictionary<string, string> names)
    {
        public Language Language { get; } = language;

        public IReadOnlyDictionary<string, string> Names { get; set; } = names;
    }

    /// <summary>Gives the former language back.</summary>
    internal readonly struct Scope(Texts? former, bool entered) : IDisposable
    {
        public void Dispose()
        {
            if (entered)
            {
                Scoped.Value = former;
            }
        }
    }

    private static readonly AsyncLocal<Texts?> Scoped = new(); // the background tasks started for a sheet have its language too

    private static Texts client = new(Language.English, new Dictionary<string, string>());

    private static Texts Now => Scoped.Value ?? client;

    public static Language Language => Now.Language;

    /// <summary>Resource suffix of the current language ("" for English).</summary>
    public static string Suffix => SuffixOf(Language);

    private static string SuffixOf(Language language) => language switch
    {
        Language.French => "fr",
        Language.German => "de",
        Language.Japanese => "ja",
        _ => string.Empty,
    };

    public static Language Of(ClientLanguage client) => client switch
    {
        ClientLanguage.French => Language.French,
        ClientLanguage.German => Language.German,
        ClientLanguage.Japanese => Language.Japanese,
        _ => Language.English,
    };

    public static ClientLanguage Of(Language language) => language switch
    {
        Language.French => ClientLanguage.French,
        Language.German => ClientLanguage.German,
        Language.Japanese => ClientLanguage.Japanese,
        _ => ClientLanguage.English,
    };

    public static void Initialize(ClientLanguage client, Func<string, IReadOnlyDictionary<string, string>> loadCategoryNames) => L.client = Make(Of(client), loadCategoryNames);

    public static Texts Make(Language language, Func<string, IReadOnlyDictionary<string, string>> loadCategoryNames)
        => new(language, SuffixOf(language) is { Length: > 0 } suffix ? loadCategoryNames(suffix) : new Dictionary<string, string>());

    /// <summary>F154: everything is told in this language until the scope is disposed of; null for the client's.</summary>
    public static Scope Enter(Texts? texts)
    {
        var former = Scoped.Value;
        if (ReferenceEquals(former, texts))
        {
            return default;
        }

        Scoped.Value = texts;
        return new Scope(former, true);
    }

    /// <summary>R-251: names taken from the game (achievement kinds); FFXIV Collect names are kept.</summary>
    public static void AddCategoryNames(IReadOnlyDictionary<string, string> names)
    {
        var merged = new Dictionary<string, string>(Now.Names, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, name) in names)
        {
            merged.TryAdd(key, name);
        }

        Now.Names = merged;
    }

    public static string T(Text key) => Loc.Get(Language, key);

    public static string F(Text key, params object?[] args) => Loc.Format(Language, key, args);

    public static string Category(string category) => CategoryLabels.Name(Language, category, Now.Names);
}

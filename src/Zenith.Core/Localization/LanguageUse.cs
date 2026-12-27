namespace Zenith.Core.Localization;

/// <summary>Spec F162: what the other languages take in memory.</summary>
/// <param name="Sheets">The languages kept for the sheets.</param>
/// <param name="Reading">The one that is being read.</param>
/// <param name="Search">The names kept for the search, 0 for none.</param>
public sealed record LanguageUse(IReadOnlyList<(Language Language, long Bytes)> Sheets, Language? Reading, long Search)
{
    private const long Mega = 1024 * 1024;

    /// <summary>R-1521: the sheets of a language without its names, measured outside the game on 2026-12-27.</summary>
    public const long SheetBytes = 37 * Mega;

    /// <param name="names">The table that the sheets use.</param>
    /// <param name="search">That of the search, counted with it.</param>
    public static long Of(NameTable? names, NameTable? search) => SheetBytes + (names is null || ReferenceEquals(names, search) ? 0 : names.Size);

    /// <summary>R-1520: the one that takes more.</summary>
    public static LanguageUse Most(LanguageUse one, LanguageUse other) => other.Total > one.Total ? other : one;

    private long Total => Search + Sheets.Sum(s => s.Bytes);

    public string Tell(Language language) => Told(language) is { } told ? Loc.Format(language, Text.LanguageMemory, told) : Loc.Get(language, Text.LanguageMemoryNone);

    /// <summary>Empty when nothing was read.</summary>
    public string TellMost(Language language) => Total > 0 ? Loc.Format(language, Text.LanguageMemoryMost, Told(language)!) : string.Empty;

    private string? Told(Language language)
    {
        static string NameOf(Language told) => SheetLanguages.Buttons.First(b => b.Language == told).Name;
        List<(string Name, long Megas)> kept = [.. Sheets.Select(s => (NameOf(s.Language), Rounded(s.Bytes)))];
        if (Search > 0)
        {
            kept.Add((Loc.Get(language, Text.LanguageMemorySearch), Rounded(Search)));
        }

        var parts = kept.Select(k => Loc.Format(language, Text.LanguageMemoryPart, k.Name, k.Megas)).ToList();
        if (Reading is { } reading)
        {
            parts.Add(Loc.Format(language, Text.LanguageMemoryReading, NameOf(reading)));
        }

        var told = string.Join(", ", parts);
        return parts.Count == 0 ? null : kept.Count == 0 ? told : Loc.Format(language, Text.LanguageMemoryTotal, told, kept.Sum(k => k.Megas));
    }

    private static long Rounded(long bytes) => Math.Max(1, (bytes + (Mega / 2)) / Mega);
}

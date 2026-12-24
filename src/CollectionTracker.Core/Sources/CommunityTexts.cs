using System.Globalization;
using System.Text.RegularExpressions;

namespace CollectionTracker.Core.Sources;

/// <summary>R-1321: what a community text says, in English: "Lv 12 Ruffled Dodo - FATE: "Don't Drink the Water" - Lower La Noscea".</summary>
public sealed record CommunityText
{
    /// <summary>0 when not told.</summary>
    public int Level { get; init; }

    /// <summary>The name of a FATE, null for none.</summary>
    public string? Fate { get; init; }

    /// <summary>What comes before and after each dash, the longest end first; the first one is the whole text.</summary>
    public IReadOnlyList<(string Before, string After)> Cuts { get; init; } = [];

    /// <summary>Something given to someone, null for none.</summary>
    public (string Seller, int Count, string Goods)? Sale { get; init; }

    /// <summary>R-1336: a price without anybody, null for none.</summary>
    public string? Goods { get; init; }

    /// <summary>R-1336: the text says more than the price: a rank, another currency.</summary>
    public bool Noted { get; init; }

    /// <summary>R-1336: the name of a quest, null for none.</summary>
    public string? Quest { get; init; }
}

/// <summary>Spec F129.</summary>
public static partial class CommunityTexts
{
    private const string Separator = " - ";

    public static CommunityText Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var told = Spaces().Replace(PlaceTexts.Split(text.Trim()).Text, " ").Trim();
        told = Thousands().Replace(told, string.Empty);
        var level = 0;
        if (Levels().Match(told) is { Success: true } at)
        {
            level = int.Parse(at.Groups[1].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture);
            told = told[at.Length..];
        }

        if (Sales().Match(told) is { Success: true } sale)
        {
            return SaleOf(sale, told, level, false);
        }

        string? fate = null;
        if (FateNames().Match(told) is { Success: true } named)
        {
            fate = named.Groups[1].Value.Trim();
            told = told[..named.Index] + told[(named.Index + named.Length)..];
        }

        var bare = WithoutNote(told);
        if (fate is null && bare.Length < told.Length && Sales().Match(bare) is { Success: true } noted)
        {
            return SaleOf(noted, told, level, true);
        }

        return new CommunityText
        {
            Level = level, Fate = fate, Cuts = CutsOf(Ranks().Replace(told, string.Empty)),
            Goods = Prices().Match(bare) is { Success: true } price ? price.Groups[1].Value : null,
            Noted = bare.Length < told.Length,
            Quest = QuestNames().Match(told) is { Success: true } quest ? quest.Groups[1].Value.Trim() : null,
        };
    }

    private static CommunityText SaleOf(Match sale, string told, int level, bool noted) => new()
    {
        Level = level,
        Cuts = CutsOf(told),
        Sale = (sale.Groups[1].Value, int.Parse(sale.Groups[2].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture), sale.Groups[3].Value),
        Noted = noted || Another().IsMatch(told[..sale.Groups[2].Index]),
    };

    /// <summary>R-1336: the names of a text that has several: "Maisenta (Gridania) / Roarich (Ul'dah)".</summary>
    public static IReadOnlyList<string> Several(string names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return [.. Listed().Split(names).Select(n => WithoutNote(n.Trim())).Where(n => n.Length > 0)];
    }

    /// <summary>R-1336: "Timeworn Gliderskin/Zonureskin Map" → "Timeworn Gliderskin Map".</summary>
    public static string FirstOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Halves().Replace(name, "$1").Trim();
    }

    /// <summary>R-1336: "Subaquatic Voyages - Sea of Ash (E/I), Sirensong Sea (H)": each sea and its sectors.</summary>
    public static IReadOnlyList<(string Sea, string Sector)> Sectors(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. Seas().Matches(text[(text.LastIndexOf(Separator, StringComparison.Ordinal) is >= 0 and var at ? at + Separator.Length : 0)..]).SelectMany(m => m.Groups[2].Value.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(s => (m.Groups[1].Value.Trim(), s)))];
    }

    /// <summary>A name to compare: whatever its case, its article and the way a turn is written.</summary>
    public static string Key(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Turns().Replace(PlaceTexts.Key(name), " - TURN $1");
    }

    /// <summary>Without the advice in brackets at its end.</summary>
    public static string WithoutNote(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Notes().Replace(name, string.Empty);
    }

    private static List<(string Before, string After)> CutsOf(string text)
    {
        var cuts = new List<(string Before, string After)> { (string.Empty, text.Trim()) };
        for (var at = text.IndexOf(Separator, StringComparison.Ordinal); at >= 0; at = text.IndexOf(Separator, at + 1, StringComparison.Ordinal))
        {
            cuts.Add((text[..at].Trim(), text[(at + Separator.Length)..].Trim()));
        }

        return cuts;
    }

    [GeneratedRegex(@" ?\([^()]*\)$", RegexOptions.CultureInvariant)]
    private static partial Regex Notes();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^Lv\.? ?([0-9]{1,3}) (?:- )?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Levels();

    [GeneratedRegex(@"^(.+?) - .*?(?<![0-9])([0-9]{1,9}) ([^0-9]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Sales();

    [GeneratedRegex(@"(?<= - |^)FATE:? ?[""“](.+)[""”](?: - |$)", RegexOptions.CultureInvariant)]
    private static partial Regex FateNames();

    [GeneratedRegex(@"(?<=[0-9]),(?=[0-9]{3}(?![0-9]))", RegexOptions.CultureInvariant)]
    private static partial Regex Thousands();

    [GeneratedRegex(@"^[0-9]{1,9} ([^0-9]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Prices();

    [GeneratedRegex(@" - [0-9]+ .* and $", RegexOptions.CultureInvariant)]
    private static partial Regex Another();

    [GeneratedRegex(@"([^\s/]+)/[^\s/]+", RegexOptions.CultureInvariant)]
    private static partial Regex Halves();

    [GeneratedRegex(@"^Quest:? ?[""“](.+?)[""”]", RegexOptions.CultureInvariant)]
    private static partial Regex QuestNames();

    [GeneratedRegex(@" / |, | or (?=[A-Z])", RegexOptions.CultureInvariant)]
    private static partial Regex Listed();

    [GeneratedRegex(@"(?:^|, )([^,()]+?) ?\(([A-Z]{1,2}(?:/[A-Z]{1,2})*)\)", RegexOptions.CultureInvariant)]
    private static partial Regex Seas();

    [GeneratedRegex(@" - [SAB][- ]Rank Hunt| \([SAB] Rank\)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Ranks();

    [GeneratedRegex(@"(?: -)? (?:TURN |T)([0-9]{1,2})$", RegexOptions.CultureInvariant)]
    private static partial Regex Turns();
}

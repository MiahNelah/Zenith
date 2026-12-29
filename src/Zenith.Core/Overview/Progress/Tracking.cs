using System.Text.RegularExpressions;

namespace Zenith.Core.Overview;

/// <summary>Spec F91: what the player wants to follow.</summary>
public static partial class Tracking
{
    /// <summary>R-920.</summary>
    public static bool Follows(string? section, bool off, IReadOnlySet<string>? untracked)
    {
        bool Chosen(string one) => untracked?.Contains(one) != true;
        return !off && section is not null && !Sections.IsInformation(section)
               && (section == Sections.OutfitPiece ? Chosen(Sections.Outfit) || Chosen(nameof(Collectibles.CollectibleKind.Armour)) : Chosen(section));
    }

    public static void Set(ISet<string> untracked, string section, bool on)
    {
        ArgumentNullException.ThrowIfNull(untracked);
        _ = on ? untracked.Remove(section) : untracked.Add(section);
    }

    /// <summary>R-2190: not a page, the choice of the one last shown.</summary>
    public const string LastVisited = "Last";

    /// <summary>R-2190: the page last shown when that is the choice; R-923 for the rest.</summary>
    public static string StartPage(string? saved, string? last, IReadOnlyList<string> pages, string usual)
        => StartPage(saved == LastVisited ? last : saved, pages, usual);

    /// <summary>R-923: the page chosen, else the usual one, else the first of those left.</summary>
    public static string StartPage(string? saved, IReadOnlyList<string> pages, string usual)
    {
        ArgumentNullException.ThrowIfNull(pages);
        return saved is not null && pages.Contains(saved, StringComparer.Ordinal) ? saved
            : pages.Count == 0 || pages.Contains(usual, StringComparer.Ordinal) ? usual : pages[0];
    }

    /// <summary>R-921: titles without "obtained / total", which is not known: only the total is left; no dots either.</summary>
    public static IReadOnlyList<ItemRow> WithoutCounts(IReadOnlyList<ItemRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return [.. rows.Select(r => r.IsHeader ? r with { Name = UnknownCount().Replace(r.Name, "($1)") } : r with { Steps = [.. r.Steps.Select(_ => false)] })];
    }

    [GeneratedRegex(@"\(\? / ([^()]+)\)$")]
    private static partial Regex UnknownCount();
}

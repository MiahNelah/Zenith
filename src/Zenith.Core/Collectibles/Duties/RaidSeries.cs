using System.Text.RegularExpressions;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>R-1723: the difficulties the cards show.</summary>
public enum RaidMode
{
    All,
    Normal,
    Savage,
}

/// <summary>A floor of a series: its normal version, and the savage one when there is one.</summary>
public sealed record RaidFloor(string Name, DutyRow Normal, DutyRow? Savage)
{
    /// <summary>R-1723: the versions a mode shows, the normal one first.</summary>
    public IReadOnlyList<DutyRow> Versions(RaidMode mode) => mode switch
    {
        RaidMode.Normal => [Normal],
        RaidMode.Savage => Savage is null ? [] : [Savage],
        _ => Savage is null ? [Normal] : [Normal, Savage],
    };
}

public sealed record RaidTier(string Name, IReadOnlyList<RaidFloor> Floors);

/// <summary>R-1720: the raids of an expansion for eight players, or for an alliance.</summary>
public sealed record RaidSeries(int Expansion, bool Alliance, IReadOnlyList<RaidTier> Tiers)
{
    public IEnumerable<RaidFloor> Floors => Tiers.SelectMany(t => t.Floors);

    /// <summary>JournalGenre row that has its name, 0 for a series newer than the plugin.</summary>
    public uint Genre => RaidCards.GenreOf(Expansion, Alliance);
}

/// <summary>What a version of a floor shows. <see cref="State"/>: null when it is not followed.</summary>
public sealed record RaidVersion(DutyRow Duty, QuestState? State, bool Masked)
{
    public bool Done => State?.Status == RowStatus.Owned;

    public bool Locked => State?.Status == RowStatus.Missing;

    public uint Image => Masked ? 0 : Duty.Image;
}

/// <summary>A picture of a card.</summary>
/// <param name="Tier">Its tier, from 0.</param>
public sealed record RaidTile(string Name, int Tier, IReadOnlyList<RaidVersion> Versions)
{
    public bool Masked => Versions.All(v => v.Masked);

    public uint Image => Versions.FirstOrDefault(v => v.Image != 0)?.Image ?? 0;

    public bool Done => Versions.All(v => v.Done);

    public bool Locked => Versions.All(v => v.Locked);
}

/// <summary>R-1720.</summary>
/// <param name="Counts">The floors by difficulty, then the loot.</param>
/// <param name="Known">False when the raids are not followed.</param>
/// <param name="Tiers">Their names, empty for one that the mode leaves out.</param>
public sealed record RaidCard(RaidSeries Series, string Title, bool Known, IReadOnlyList<SideCount> Counts, IReadOnlyList<string> Tiers, IReadOnlyList<RaidTile> Tiles, RaidTile Shown)
{
    public bool Done => Known && Counts.Count > 0 && Counts.All(c => c.Done);

    public int Level { get; init; }
}

/// <summary>Spec F182: the raids by series.</summary>
public static partial class RaidCards
{
    public const int MostTiers = 4;
    public const int MostFloors = 5; // in a tier
    public const int MostCounts = 3;

    private const string SavageMark = " (Savage)";

    /// <summary>JournalGenre rows: eight players, then alliance.</summary>
    private static readonly (uint Eight, uint Alliance)[] Genres = [(17, 18), (19, 21), (22, 24), (26, 27), (29, 31), (32, 33)];

    public static uint GenreOf(int expansion, bool alliance)
        => expansion < 0 || expansion >= Genres.Length ? 0 : alliance ? Genres[expansion].Alliance : Genres[expansion].Eight;

    /// <summary>R-1720: by expansion, eight players then alliance; each normal floor is in one series.</summary>
    public static IReadOnlyList<RaidSeries> Build(IEnumerable<DutyRow> duties)
    {
        ArgumentNullException.ThrowIfNull(duties);
        const uint Raid = 5;
        var raids = duties.Where(d => d.ContentType == Raid && !d.Public && d.Expansion is >= 0).DistinctBy(d => d.Id)
            .OrderBy(d => d.SortKey).ThenBy(d => d.Id).ToLookup(d => Duties.Category(d.ContentType, d.UiCategory, d.EnglishName));
        var savage = raids[Duties.SavageRaid].Where(d => !string.IsNullOrEmpty(d.EnglishName)).GroupBy(d => (d.Expansion, Plain(d.EnglishName)))
            .ToDictionary(g => g.Key, g => g.First());
        IEnumerable<RaidSeries> Series(string category, bool alliance) => raids[category].GroupBy(d => d.Expansion!.Value).Select(g => new RaidSeries(g.Key, alliance, alliance ? Alliance([.. g]) : Eight([.. g])));
        return [.. Series(Duties.NormalRaid, false).Concat(Series(Duties.AllianceRaid, true)).OrderBy(s => s.Expansion).ThenBy(s => s.Alliance)];

        IReadOnlyList<RaidTier> Alliance(List<DutyRow> rows)
        {
            var names = rows.ConvertAll(r => r.Name ?? string.Empty);
            var same = rows.Count > 1 && names.Select(HeadOf).Distinct(StringComparer.Ordinal).Count() == 1 && HeadOf(names[0]).Length > 0;
            return [new RaidTier(string.Empty, [.. rows.Select((r, i) => new RaidFloor(Tidy(same ? names[i][HeadOf(names[i]).Length..] : names[i]), r, null))])];
        }

        IReadOnlyList<RaidTier> Eight(List<DutyRow> rows)
        {
            var groups = rows.GroupBy(r => Duties.TierOf(r.EnglishName), StringComparer.Ordinal).Select(g => g.ToList()).ToList();
            if (groups.Count > MostTiers || groups.Exists(g => g.Count > MostFloors)) // names of another form
            {
                groups = [.. rows.Chunk(MostFloors).Select(c => c.ToList())];
            }

            var tiers = NamesOf([.. groups.Select(g => (IReadOnlyList<string>)[.. g.Select(r => r.Name ?? string.Empty)])]);
            return [.. groups.Select((g, i) => new RaidTier(tiers[i].Tier, [.. g.Select((r, n) => new RaidFloor(tiers[i].Floors[n], r, savage.GetValueOrDefault((r.Expansion, Plain(r.EnglishName)))))]))];
        }
    }

    private static string Plain(string? english) => (english ?? string.Empty).Replace(SavageMark, string.Empty, StringComparison.OrdinalIgnoreCase);

    /// <summary>"Tower - ", "Garden：": what comes before a part of its own, with the sign.</summary>
    private static string HeadOf(string name) => HeadPattern().Match(name).Value;

    [GeneratedRegex(@"^.+?(?: - |: |：)", RegexOptions.CultureInvariant)]
    private static partial Regex HeadPattern();

    private static string Tidy(string name) => Names.Capitalize(name.Trim(' ', '-', ':', '：')) ?? string.Empty;

    /// <summary>R-1721: the names of the tiers and of their floors, from the full names in any language.</summary>
    public static IReadOnlyList<(string Tier, IReadOnlyList<string> Floors)> NamesOf(IReadOnlyList<IReadOnlyList<string>> tiers)
    {
        ArgumentNullException.ThrowIfNull(tiers);
        var spaced = tiers.SelectMany(t => t).All(n => !n.Contains('：', StringComparison.Ordinal));
        if (!spaced)
        {
            return [.. tiers.Select(t =>
            {
                var parts = t.Select(n => n[(n.IndexOf('：', StringComparison.Ordinal) + 1)..]).ToList();
                var same = parts.Count < 2 ? 0 : Enumerable.Range(0, parts.Min(p => p.Length)).TakeWhile(i => parts.TrueForAll(p => p[i] == parts[0][i])).Count();
                return (Tidy(parts.Count == 0 ? string.Empty : parts[0][..same]), (IReadOnlyList<string>)[.. parts.Select(p => Named(p[same..], p))]);
            })];
        }

        static string[] Words(string name) => name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var heads = tiers.Select(t =>
        {
            var words = t.Select(Words).ToList();
            var same = words.Count == 0 ? 0 : Enumerable.Range(0, words.Min(w => w.Length)).TakeWhile(i => words.TrueForAll(w => w[i] == words[0][i])).Count();
            var head = same == 0 ? string.Empty : string.Join(' ', words[0][..same]) + " ";
            return HeadOf(head) is { Length: > 0 } cut ? cut : head;
        }).ToList();
        if (tiers.Count < 2 || heads.Distinct(StringComparer.Ordinal).Count() == tiers.Count)
        {
            return [.. tiers.Select((t, i) => (Tidy(heads[i]), (IReadOnlyList<string>)[.. t.Select(n => Named(n[Math.Min(heads[i].Length, n.Length)..], n))]))];
        }

        // The same words begin every tier: its name is what its floors have and the others do not.
        const int Shortest = 3;
        var everywhere = tiers.SelectMany(t => t).Select(n => Words(n).AsEnumerable()).Aggregate((a, b) => a.Intersect(b, StringComparer.Ordinal)).ToHashSet(StringComparer.Ordinal);
        return [.. tiers.Select(t =>
        {
            var own = t.Select(n => Words(n).AsEnumerable()).Aggregate((a, b) => a.Intersect(b, StringComparer.Ordinal)).Where(w => w.Length >= Shortest && !everywhere.Contains(w)).ToList();
            return (Tidy(string.Join(' ', own)), (IReadOnlyList<string>)[.. t.Select(n => Named(n[HeadOf(n).Length..], n))]);
        })];

        static string Named(string part, string whole) => Tidy(part) is { Length: > 0 } name ? name : Tidy(whole);
    }

    /// <summary>R-1722: whether an item counts in the loot of a card.</summary>
    public static bool IsCounted(LootItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return !item.Equipment && item.State is { Status: not RowStatus.Unknown };
    }

    /// <summary>R-1725: what is collected first, then the coffers and the materials, then the gear.</summary>
    public static IReadOnlyList<LootItem> Sorted(IEnumerable<LootItem> loot)
    {
        ArgumentNullException.ThrowIfNull(loot);
        return [.. loot.DistinctBy(i => i.Id).OrderBy(i => IsCounted(i) ? 0 : i.Equipment ? 2 : 1)];
    }

    /// <summary>R-1720 to R-1723; null when the mode shows nothing of the series.</summary>
    /// <param name="loot">The loot of a version; only what is counted matters.</param>
    public static RaidCard? Card(
        RaidSeries series, string title, bool known, RaidMode mode, Func<DutyRow, QuestState?> state, Func<DutyRow, bool> hides, Func<DutyRow, IEnumerable<LootItem>> loot, Language language)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(hides);
        ArgumentNullException.ThrowIfNull(loot);
        var tiles = series.Tiers.SelectMany((t, i) => t.Floors.Select(f => (Floor: f, Tier: i)))
            .Select(f => (f.Floor, f.Tier, Versions: (IReadOnlyList<RaidVersion>)[.. f.Floor.Versions(mode).Select(d => new RaidVersion(d, state(d), hides(d)))]))
            .Where(f => f.Versions.Count > 0)
            .Select(f => new RaidTile(f.Versions.All(v => v.Masked) ? Spoilers.Mask : f.Floor.Name, f.Tier, f.Versions)).ToList();
        if (tiles.Count == 0)
        {
            return null;
        }

        var all = tiles.SelectMany(t => t.Versions).ToList();
        var savages = series.Floors.Select(f => f.Savage?.Id ?? 0).Where(i => i != 0).ToHashSet();
        SideCount? Floors(Text label, bool savage)
        {
            var some = all.Where(v => savages.Contains(v.Duty.Id) == savage).ToList();
            return some.Count == 0 ? null : new SideCount(Loc.Get(language, label), some.Count(v => v.Done), some.Count);
        }

        var items = all.SelectMany(v => loot(v.Duty)).Where(IsCounted).DistinctBy(i => i.Id).ToList();
        return new RaidCard(
            series,
            tiles.TrueForAll(t => t.Masked) ? Spoilers.Mask : title,
            known,
            [.. new[]
            {
                Floors(series.Alliance ? Text.RaidAlliance : Text.RaidModeNormal, false),
                Floors(Text.RaidModeSavage, true),
                items.Count == 0 ? null : new SideCount(Loc.Get(language, Text.LootTitle), items.Count(i => i.State!.Status == RowStatus.Owned), items.Count),
            }.OfType<SideCount>()],
            [.. series.Tiers.Select((t, i) => tiles.Where(f => f.Tier == i).ToList() is { Count: > 0 } own ? own.TrueForAll(f => f.Masked) ? Spoilers.Mask : t.Name : string.Empty)],
            tiles,
            tiles.LastOrDefault(t => !t.Masked && t.Versions.Any(v => v.Done)) ?? tiles.Find(t => !t.Masked) ?? tiles[0])
        {
            Level = all.Max(v => v.Duty.Level),
        };
    }

    /// <summary>R-1724: the tier to open: the first one that is not done, else the last one.</summary>
    public static int TierToShow(RaidCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return (card.Tiles.FirstOrDefault(t => !t.Masked && !t.Done) ?? card.Tiles.LastOrDefault(t => !t.Masked) ?? card.Tiles[0]).Tier;
    }

    /// <summary>R-1726: where a raid is among the series, null when it is in none.</summary>
    public static (RaidSeries Series, int Tier)? Find(IReadOnlyList<RaidSeries> all, uint duty)
    {
        ArgumentNullException.ThrowIfNull(all);
        foreach (var series in all)
        {
            for (var i = 0; i < series.Tiers.Count; i++)
            {
                if (duty != 0 && series.Tiers[i].Floors.Any(f => f.Normal.Id == duty || f.Savage?.Id == duty))
                {
                    return (series, i);
                }
            }
        }

        return null;
    }

    /// <summary>The size of the pictures of a card, all the same, in whole pixels.</summary>
    /// <param name="above">What each row has above its pictures.</param>
    public static (float Width, float Height) Tile(int rows, int columns, float width, float height, float gap, float above)
    {
        var (r, c) = (Math.Max(1, rows), Math.Max(1, columns));
        var byWidth = MathF.Floor((width - ((c - 1) * gap)) / c / SideContents.PictureRatio);
        var byHeight = MathF.Floor((height - ((r - 1) * gap)) / r) - above;
        var side = Math.Max(1f, Math.Min(byWidth, byHeight));
        return (MathF.Floor(side * SideContents.PictureRatio), side);
    }
}

using System.Globalization;
using System.Text;

namespace Zenith.Core.Collectibles;

/// <summary>R-2455: the coffers of the duties, by their Treasure row: the duty and the part of its loot, a fight or <see cref="Loot.Coffers"/>.</summary>
public sealed class Coffers
{
    private readonly ILookup<uint, (uint Duty, int Part)> all;

    private Coffers(IEnumerable<uint[]> rows) => all = rows.ToLookup(r => r[0], r => (r[1], (int)r[2]));

    public int Count => all.Count;

    /// <summary>The files of LuminaSupplemental, made into one.</summary>
    public static string FromSupplemental(string bosses, string chests)
    {
        var fights = SupplementalCsv.Read(bosses, "RowId", "ContentFinderConditionId", "FightNo").ToDictionary(f => f[0], f => (Duty: f[1], Fight: f[2]));
        var text = new StringBuilder("Treasure,Duty,Part\n");
        foreach (var line in SupplementalCsv.Read(chests, "TreasureId", "ContentFinderConditionId", "DungeonBossId").Where(c => c[0] != 0 && c[1] != 0)
            .Select(c => string.Create(CultureInfo.InvariantCulture, $"{c[0]},{c[1]},{(fights.TryGetValue(c[2], out var f) && f.Duty == c[1] ? f.Fight : Loot.Coffers)}")).Distinct(StringComparer.Ordinal))
        {
            text.Append(line).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>Never throws: what is not understood gives nothing.</summary>
    public static Coffers Parse(string? csv)
    {
        try
        {
            return new Coffers(string.IsNullOrWhiteSpace(csv) ? [] : SupplementalCsv.Read(csv, "Treasure", "Duty", "Part"));
        }
        catch (FormatException)
        {
            return new Coffers([]);
        }
    }

    /// <summary>The part of the loot of this duty, null when the coffer is not known there.</summary>
    public int? PartOf(uint treasure, uint duty) => all[treasure].Where(c => c.Duty == duty).Select(c => (int?)c.Part).FirstOrDefault();
}

using Zenith.Core.Localization;

namespace Zenith.Core.Collectibles;

/// <summary>R-1621: what a portrait item unlocks, in the order of its page.</summary>
public enum PortraitPart
{
    Frame,
    Background,
    Accent,

    /// <summary>Any part of the adventurer plate.</summary>
    Plate,
}

/// <summary>Something a portrait item unlocks. <see cref="Id"/>: its row, for a frame.</summary>
public sealed record PortraitGift(PortraitPart Part, uint Id, string Name, uint Icon = 0, uint Image = 0);

/// <summary>The condition of a part: its type, then its first number.</summary>
public readonly record struct PortraitCondition(byte Type, uint Number);

/// <summary>Spec F172: the items that unlock portraits.</summary>
public static class PortraitKits
{
    /// <summary>ItemAction.Action of these items.</summary>
    public const uint Action = 29459;

    /// <summary>BannerCondition.UnlockType1: the number is that of the kit.</summary>
    public const byte ByKit = 9;

    /// <summary>A rank of a season; the number is its place among them, not that of a kit.</summary>
    public const byte ByRank = 11;

    /// <summary>R-1620: the item of each condition.</summary>
    /// <param name="items">Each item with the number of its kit (0 is a kit too) and its English name.</param>
    /// <param name="conditions">Each condition with the English name of what it opens.</param>
    public static IReadOnlyDictionary<PortraitCondition, uint> Link(IEnumerable<(uint Item, uint Kit, string Name)> items, IEnumerable<(PortraitCondition Condition, string Name)> conditions)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(conditions);
        var kits = items.Where(i => i.Item != 0).GroupBy(i => i.Kit).ToDictionary(g => g.Key, g => g.MinBy(i => i.Item));
        var asked = conditions.DistinctBy(c => c.Condition).ToList();
        var links = asked.Where(c => c.Condition.Type == ByKit && kits.ContainsKey(c.Condition.Number)).ToDictionary(c => c.Condition, c => kits[c.Condition.Number].Item);
        var named = links.Keys.Select(c => c.Number).ToHashSet();
        var left = kits.Values.Where(k => !named.Contains(k.Kit)).ToLookup(k => GradeOf(k.Name), StringComparer.Ordinal);
        foreach (var grade in asked.Where(c => c.Condition.Type == ByRank).GroupBy(c => GradeOf(c.Name), StringComparer.Ordinal))
        {
            var seasons = left[grade.Key].OrderBy(k => k.Kit).ToList();
            if (grade.Key.Length == 0 || seasons.Count != grade.Count())
            {
                continue; // the seasons would not be sure
            }

            foreach (var (rank, kit) in grade.OrderBy(c => c.Condition.Number).Zip(seasons))
            {
                links[rank.Condition] = kit.Item;
            }
        }

        return links;
    }

    private static readonly string[] AfterGrade = [" Conflict", " Framer"];

    /// <summary>"Season Two Endless Conflict Framer's Kit" and "Endless Conflict 2" → "Endless".</summary>
    private static string GradeOf(string name)
    {
        var ends = AfterGrade.Select(w => name.IndexOf(w, StringComparison.Ordinal)).Where(i => i > 0).ToList();
        return ends.Count == 0 ? string.Empty : name[..ends.Min()].Split(' ')[^1];
    }

    /// <summary>R-1621: the way to each frame, or that there is none.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(IEnumerable<PortraitGift> gifts, Language language)
    {
        ArgumentNullException.ThrowIfNull(gifts);
        var all = gifts.ToList();
        if (all.Count == 0)
        {
            return [];
        }

        var label = Loc.Get(language, Text.PortraitFrameLabel);
        var frames = all.Where(g => g.Part == PortraitPart.Frame && !string.IsNullOrWhiteSpace(g.Name)).DistinctBy(g => g.Id).ToList();
        return frames.Count == 0
            ? [new QuestInfoRow(label, Loc.Get(language, all.Any(g => g.Part is PortraitPart.Background or PortraitPart.Accent) ? Text.PortraitNoFrame : Text.PortraitPlateOnly))]
            : [.. frames.Select((g, i) => new QuestInfoRow(i == 0 ? label : " ", g.Name.Trim()) { Icon = g.Icon, Inside = new InfoTarget(InfoKind.Sources, g.Id, CollectibleKind.PortraitFrame) })];
    }

    /// <summary>R-1622: the images to put one over the other, from the back to the front.</summary>
    public static IReadOnlyList<uint> Layers(IEnumerable<PortraitGift> gifts)
    {
        ArgumentNullException.ThrowIfNull(gifts);
        var all = gifts.Where(g => g.Image != 0).ToList();
        return [.. new[] { PortraitPart.Background, PortraitPart.Frame, PortraitPart.Accent }.Select(p => all.Find(g => g.Part == p)).OfType<PortraitGift>().Select(g => g.Image)];
    }
}

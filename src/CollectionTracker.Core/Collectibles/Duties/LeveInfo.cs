using System.Globalization;
using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Overview;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-700: an item of a levequest, to deliver or to win.</summary>
public sealed record LeveItem(LootItem Item, int Count, bool HighQuality = false);

/// <summary>R-700: items given together or one of them, the sheets do not say; <see cref="Chance"/>: percent, 0 when unknown.</summary>
public sealed record LeveLot(int Chance, IReadOnlyList<LeveItem> Items);

/// <summary>R-700: what the sheets say about one levequest, read when it is shown.</summary>
public sealed record LeveFacts(string Name, int Level, string? Job)
{
    public QuestPlace? Giver { get; init; }

    public QuestPlace? Start { get; init; }

    public long Experience { get; init; }

    public long Gil { get; init; }

    public IReadOnlyList<LeveItem> Wanted { get; init; } = [];

    public IReadOnlyList<LeveLot> Lots { get; init; } = [];
}

/// <summary>R-790.</summary>
public enum LevePage
{
    Rewards,
    Delivery,
}

/// <summary>Spec F66, F77.</summary>
public static class LeveInfo
{
    private const char HighQuality = '\uE03C'; // the game's symbol

    /// <summary>R-790: what stays above the buttons.</summary>
    public static IReadOnlyList<QuestInfoRow> Fixed(LeveFacts leve, Language language)
    {
        ArgumentNullException.ThrowIfNull(leve);
        var rows = new List<QuestInfoRow>();
        rows.AddRange(QuestInfo.Pair(
            leve.Level > 0 ? new QuestInfoRow(Loc.Get(language, Text.InfoLevel), leve.Level.ToString(CultureInfo.InvariantCulture)) : null,
            string.IsNullOrWhiteSpace(leve.Job) ? null : new QuestInfoRow(Loc.Get(language, Text.InfoJob), leve.Job.Trim()))); // R-872
        rows.AddRange(QuestInfo.Start(leve.Giver, language));
        if (leve.Start is { Map: not 0 } start && !string.IsNullOrWhiteSpace(start.Zone))
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.LeveStart), start.Zone.Trim()) { Place = start });
        }

        return [.. rows.Select(r => r with { Compact = true })]; // R-832
    }

    /// <summary>R-790: one category, under the name.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(LeveFacts leve, LevePage page, Language language)
    {
        ArgumentNullException.ThrowIfNull(leve);
        return [new QuestInfoRow(Names.Capitalize(leve.Name.Trim()) ?? string.Empty) { IsHeader = true }, .. page == LevePage.Delivery ? Delivery(leve, language) : Rewards(leve, language)];
    }

    /// <summary>R-701, R-791: each leads to its page and does not say whether it is owned.</summary>
    private static IEnumerable<QuestInfoRow> Delivery(LeveFacts leve, Language language)
        => QuestInfo.Counted([.. leve.Wanted.Select(w => (Line(w), w.Count))], language)
            .Zip(leve.Wanted, (row, w) => row with { Inside = new InfoTarget(InfoKind.Item, w.Item.Id), State = null, Status = null, StatusText = null });

    private static List<QuestInfoRow> Rewards(LeveFacts leve, Language language)
    {
        var rows = QuestInfo.Pair(
            leve.Experience > 0 ? QuestInfo.Gained(QuestInfo.Number(leve.Experience, language)) : null,
            leve.Gil > 0 ? QuestInfo.Gils(leve.Gil, language) : null).ToList(); // R-820
        foreach (var lot in leve.Lots.Where(l => l.Items.Count > 0))
        {
            rows.Add(new QuestInfoRow(lot.Chance > 0 ? Loc.Format(language, Text.LeveLotChance, lot.Chance) : Loc.Get(language, Text.LeveLot)) { IsHeader = true });
            rows.AddRange(QuestInfo.Counted([.. lot.Items.Select(i => (Line(i), i.Count))], language));
        }

        return rows;
    }

    private static QuestInfoRow Line(LeveItem item)
        => Loot.Line(item.Item) with { Value = item.Item.Name + (item.HighQuality ? $" {HighQuality}" : string.Empty) };
}

using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-741: an item that gives another one. <see cref="JobId"/>: 0 for aetherial reduction, as <see cref="Level"/>.</summary>
public sealed record SalvageSource(LootItem Item, SalvageResult Result, uint JobId = 0, string? Job = null, int Level = 0);

/// <summary>R-740: what the desynthesis or the reduction of an item gives, and what gives it.</summary>
public sealed record SalvageFacts(string Name)
{
    /// <summary>The game allows it.</summary>
    public bool Allowed { get; init; }

    public string? Job { get; init; }

    public int Level { get; init; }

    public IReadOnlyList<(LootItem Item, SalvageResult Result)> Results { get; init; } = [];

    public IReadOnlyList<SalvageSource> From { get; init; } = [];
}

/// <summary>Spec F72.</summary>
public static class SalvageInfo
{
    public static IReadOnlyList<QuestInfoRow> Rows(SalvageFacts facts, Language language)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var rows = new List<QuestInfoRow> { new(facts.Name) { IsHeader = true } };
        if (facts.Allowed && facts.Results.Count > 0)
        {
            rows.AddRange(Section(Heading(Text.SalvageResults, facts.Job, facts.Level, language), [.. facts.Results.Select(r => (Line(r.Item) with { Quantity = r.Result.Quantity }, r.Result))], language));
        }

        foreach (var section in facts.From.GroupBy(f => (f.JobId, f.Level)).OrderBy(g => g.Key))
        {
            rows.AddRange(Section(Heading(Text.SalvageFrom, section.First().Job, section.Key.Level, language), [.. section.OrderByDescending(f => f.Result.Chance).ThenBy(f => f.Item.Id).Select(f => (Line(f.Item), f.Result))], language));
        }

        return rows;
    }

    /// <summary>"Obtained from : job, item level".</summary>
    private static string Heading(Text title, string? job, int level, Language language)
    {
        var from = string.Join(", ", new[] { job, level > 0 ? Loc.Format(language, Text.SalvageLevel, level) : null }.Where(t => !string.IsNullOrWhiteSpace(t)));
        return from.Length == 0 ? Loc.Get(language, title) : $"{Loc.Get(language, title)} : {from}";
    }

    /// <summary>R-851.</summary>
    private static IReadOnlyList<QuestInfoRow> Section(string title, IReadOnlyList<(QuestInfoRow Row, SalvageResult Result)> lines, Language language)
        => InfoTable.Section(
            title,
            [new(Text.ColumnQuantity, 0f, true), new(Text.InfoItem, 0.14f, true), new(Text.ColumnChance, 0.68f)],
            [.. lines.Select(l => (l.Row, (IReadOnlyList<InfoCell>)[new InfoCell(l.Row.Quantity ?? string.Empty), new InfoCell(l.Row.Value, l.Row.Icon), new InfoCell(l.Result.Percent(language) ?? string.Empty)]))],
            language);

    private static QuestInfoRow Line(LootItem item) => Loot.Line(item) with { Inside = new InfoTarget(InfoKind.Item, item.Id) };
}
